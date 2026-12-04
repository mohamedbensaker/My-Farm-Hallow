using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pond. Press E to cast, wait for "Bite!", then press E again before the fish gets away.
/// Esc cancels. Which fish you can catch depends on season and weather.
/// </summary>
public class FishingSpot : MonoBehaviour, IInteractable
{
    public enum State { Idle, Waiting, Bite }

    public static State Current = State.Idle;
    public static bool Busy { get { return Current != State.Idle; } }

    /// <summary>The pond the player is fishing at (for the rod and bobber in HeldItem).</summary>
    public static FishingSpot Active;

    /// <summary>Height of the water surface, or fallback when the pond has no visible mesh.</summary>
    public float WaterHeight(float fallback)
    {
        // The water is the lowest surface (reeds and rocks stick out above it)
        float best = float.PositiveInfinity;
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r.bounds.max.y < best && r.bounds.max.y > fallback - 1f) best = r.bounds.max.y;
        return float.IsPositiveInfinity(best) ? fallback - 0.1f : best;
    }

    float timer;
    int startFrame;

    public string Prompt { get { return Busy ? "" : "E: Fish (costs 2 energy)"; } }

    void OnDestroy() { Current = State.Idle; }

    // Solid edge so the player stands at the bank instead of walking into the water
    void Start()
    {
        var col = GetComponent<Collider>();
        if (col == null || transform.Find("PondBlocker") != null) return;
        Bounds b = col.bounds;
        float r = Mathf.Min(b.extents.x, b.extents.z) * 0.8f;
        if (r < 0.3f) return;
        var go = new GameObject("PondBlocker");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
        go.transform.rotation = Quaternion.identity;
        go.layer = gameObject.layer;
        var cap = go.AddComponent<CapsuleCollider>();
        Vector3 ls = go.transform.lossyScale;
        float sx = Mathf.Max(0.0001f, Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)));
        float sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));
        cap.radius = r / sx;
        cap.height = Mathf.Max(4f, 2f * r) / sy;
        cap.center = new Vector3(0f, cap.height * 0.5f - 0.5f / sy, 0f);
    }

    public static void Cancel()
    {
        if (Current != State.Idle)
        {
            Current = State.Idle;
            GameUI.Toast("You reel in your line.");
        }
    }

    public void Interact(PlayerController player)
    {
        if (Busy) return;
        if (!Inventory.I.UseEnergy(2)) return;

        Current = State.Waiting;
        Active = this;
        timer = Random.Range(1.5f, 4f);
        if (player != null)
        {
            var col = GetComponent<Collider>();
            player.Face(col != null ? col.bounds.center : transform.position);
            player.PlayAction("FishCast", 30f);   // the cast flows into the fishing idle loop until the fish is caught or lost
        }
        startFrame = Time.frameCount;
        SoundManager.Play("splash");
        GameUI.Toast("You cast your line... (E when it bites)");
    }

    void Update()
    {
        if (Current == State.Idle) return;
        if (GameUI.PauseOpen || GameUI.MenuOpen || GameUI.ShopOpen) return;

        timer -= Time.deltaTime;
        bool pressed = Input.GetKeyDown(KeyCode.E) && Time.frameCount != startFrame;

        if (Current == State.Waiting)
        {
            if (pressed)
            {
                Current = State.Idle;
                GameUI.Toast("Too early! The fish got away.");
            }
            else if (timer <= 0f)
            {
                Current = State.Bite;
                timer = 1.0f;
                SoundManager.Play("bite");
                GameUI.Toast("Something's biting! Press E!");
            }
        }
        else if (Current == State.Bite)
        {
            if (pressed)
            {
                Current = State.Idle;
                Catch();
            }
            else if (timer <= 0f)
            {
                Current = State.Idle;
                GameUI.Toast("It got away...");
            }
        }
    }

    void Catch()
    {
        var clock = GameClock.I;
        var pool = new List<KeyValuePair<string, int>>();
        pool.Add(new KeyValuePair<string, int>("carp", 40));
        pool.Add(new KeyValuePair<string, int>("bass", 30));
        if (clock.Season != 1) pool.Add(new KeyValuePair<string, int>("trout", 20));
        if (clock.Season == 1) pool.Add(new KeyValuePair<string, int>("sunfish", 30));
        if (clock.raining) pool.Add(new KeyValuePair<string, int>("catfish", 25));

        int total = 0;
        foreach (var kv in pool) total += kv.Value;
        int roll = Random.Range(0, total);
        string id = pool[0].Key;
        foreach (var kv in pool)
        {
            if (roll < kv.Value) { id = kv.Key; break; }
            roll -= kv.Value;
        }

        var def = ItemDB.Get(id);
        if (Inventory.I.Add(id, 1) > 0)
        {
            GameUI.Toast("Inventory full! The " + def.displayName + " swam off.");
            return;
        }
        SoundManager.Play("pickup");
        GameUI.Toast("You caught a " + def.displayName + "!");
    }
}
