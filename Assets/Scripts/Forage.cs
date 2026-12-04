using System.Collections.Generic;
using UnityEngine;

/// <summary>Something lying on the ground to pick up with E.</summary>
public class ForageItem : MonoBehaviour, IInteractable
{
    public string itemId;

    public string Prompt
    {
        get
        {
            var d = ItemDB.Get(itemId);
            return "E: Pick up " + (d != null ? d.displayName : "item");
        }
    }

    public void Interact(PlayerController player)
    {
        var def = ItemDB.Get(itemId);
        if (def == null) return;
        if (Inventory.I.Add(itemId, 1) > 0)
        {
            GameUI.Toast("Inventory full!");
            return;
        }
        GameUI.Toast("Foraged " + def.displayName);
        SoundManager.Play("pickup");
        Destroy(gameObject);
    }
}

/// <summary>Spawns a handful of seasonal forageables around the farm every morning.</summary>
public class ForageManager : MonoBehaviour
{
    public static ForageManager I { get; private set; }

    static readonly string[] seasonal = { "daffodil", "berries", "mushroom", "snowroot" };
    static readonly Color[] colors =
    {
        new Color(1f, 0.9f, 0.2f), new Color(0.35f, 0.2f, 0.7f), new Color(0.6f, 0.4f, 0.25f), new Color(0.9f, 0.95f, 1f)
    };

    public static string SeasonItem(int season) { return seasonal[((season % 4) + 4) % 4]; }

    readonly List<GameObject> spawned = new List<GameObject>();
    Vector3 center;
    bool ready;

    void Awake() { I = this; }

    void Start() { GameClock.OnNewDay += Respawn; }

    void OnDestroy()
    {
        GameClock.OnNewDay -= Respawn;
        if (I == this) I = null;
    }

    public void Setup(Vector3 farmCenter)
    {
        center = farmCenter;
        ready = true;
        Respawn();
    }

    public void Respawn()
    {
        if (!ready || GameClock.I == null) return;

        foreach (var g in spawned) if (g != null) Destroy(g);
        spawned.Clear();

        int season = GameClock.I.Season;
        string id = seasonal[season];
        Color c = colors[season];

        int made = 0;
        for (int tries = 0; tries < 80 && made < 6; tries++)
        {
            Vector3 p = new Vector3(center.x + Random.Range(-7f, 7f), 50f, center.z + Random.Range(-6f, 7f));
            RaycastHit hit;
            if (!Physics.Raycast(p, Vector3.down, out hit, 100f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (hit.collider.GetComponentInParent<Land>() != null) continue;
            if (hit.collider.GetComponentInParent<IInteractable>() != null) continue;
            if (hit.point.y > center.y + 1.2f) continue; // not on roofs
            if (Physics.CheckSphere(hit.point + Vector3.up * 0.6f, 0.5f, ~0, QueryTriggerInteraction.Ignore)) continue;

            spawned.Add(Make(id, c, hit.point));
            made++;
        }
    }

    static GameObject Make(string id, Color c, Vector3 pos)
    {
        var go = new GameObject("Forage_" + id);
        go.transform.position = pos;
        if (id == "mushroom")
        {
            WorldBuilder.Part(go.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0f), new Vector3(0.1f, 0.12f, 0.1f), new Color(0.9f, 0.85f, 0.75f));
            WorldBuilder.Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.26f, 0f), new Vector3(0.3f, 0.2f, 0.3f), c);
        }
        else
        {
            WorldBuilder.Part(go.transform, PrimitiveType.Sphere, new Vector3(0f, 0.15f, 0f), new Vector3(0.25f, 0.25f, 0.25f), c);
        }
        go.AddComponent<ForageItem>().itemId = id;
        return go;
    }
}
