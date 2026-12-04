using UnityEngine;

public enum AnimalKind { Chicken, Cow }

[System.Serializable]
public class AnimalSave
{
    public int kind;
    public bool fed;
    public bool ready;
}

/// <summary>A farm animal. Feed it each day; the next morning it has a product (egg / milk) to collect.</summary>
public class Animal : MonoBehaviour, IInteractable
{
    public AnimalKind kind;
    public bool fed;
    public bool ready;
    public Vector3 home;
    public float radius = 2f;

    /// <summary>Flip by 180 if the models walk backwards.</summary>
    public const float ModelYaw = 0f;
    public const float ModelScale = 0.6f;

    GameObject marker;
    Vector3 target;
    float waitTimer = 1f;

    string Product { get { return kind == AnimalKind.Chicken ? "egg" : "milk"; } }
    string Label { get { return kind == AnimalKind.Chicken ? "Chicken" : "Cow"; } }

    public string Prompt
    {
        get
        {
            if (ready) return "E: Collect " + Product;
            if (!fed) return "E: Feed " + Label + " (Animal Feed)";
            return Label + " is happy";
        }
    }

    void Start()
    {
        target = transform.position;
        GameClock.OnNewDay += NewDay;
        UpdateMarker();
    }

    void OnDestroy()
    {
        GameClock.OnNewDay -= NewDay;
    }

    void NewDay()
    {
        if (fed)
        {
            ready = true;
            fed = false;
        }
        UpdateMarker();
    }

    public void Interact(PlayerController player)
    {
        var inv = Inventory.I;
        if (ready)
        {
            if (inv.Add(Product, 1) > 0)
            {
                GameUI.Toast("Inventory full!");
                return;
            }
            ready = false;
            UpdateMarker();
            SoundManager.Play("pickup");
            GameUI.Toast("Collected 1 " + ItemDB.Get(Product).displayName);
            return;
        }
        if (!fed)
        {
            if (inv.Remove("feed", 1))
            {
                fed = true;
                GameUI.Toast(Label + " ate happily.");
            }
            else
            {
                GameUI.Toast("You need Animal Feed. The shop sells it.");
            }
        }
    }

    void Update()
    {
        if (GameUI.Blocking) return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.magnitude < 0.1f)
        {
            // Pick a new spot to wander to
            Vector2 c = Random.insideUnitCircle * radius;
            target = new Vector3(home.x + c.x, transform.position.y, home.z + c.y);
            waitTimer = Random.Range(1f, 4f);
            return;
        }

        float speed = kind == AnimalKind.Chicken ? 1.2f : 0.8f;
        Vector3 dir = to.normalized;
        transform.position += dir * speed * Time.deltaTime;
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), 8f * Time.deltaTime);
    }

    void UpdateMarker()
    {
        if (marker == null) return;
        marker.SetActive(ready);
    }

    /// <summary>Builds a placeholder animal out of primitives. Replace with your own prefab later.</summary>
    public static Animal Create(AnimalKind kind, Vector3 pos, Vector3 homePos, float wanderRadius)
    {
        var go = new GameObject(kind == AnimalKind.Chicken ? "Chicken" : "Cow");
        go.transform.position = pos;
        var t = go.transform;
        float markerY;

        var prefab = Resources.Load<GameObject>("FarmAnimals/" + (kind == AnimalKind.Chicken ? "hen" : "cow"));
        if (prefab != null)
        {
            // Model from the Low Poly Farm Animals pack (Assets/Resources/FarmAnimals), scaled to sit with the rest of the world
            var model = (GameObject)Instantiate(prefab, t);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.Euler(0f, ModelYaw, 0f);
            model.transform.localScale = Vector3.one * ModelScale;
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            Bounds b = new Bounds(t.position, Vector3.zero);
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            var box = go.AddComponent<BoxCollider>();   // so the player's interaction check can find the animal
            if (any)
            {
                box.center = go.transform.InverseTransformPoint(b.center);
                box.size = new Vector3(Mathf.Max(0.6f, b.size.x), b.size.y, Mathf.Max(0.6f, b.size.z));
                markerY = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.max.y, b.center.z)).y + 0.35f;
            }
            else markerY = 1.2f;
        }
        else if (kind == AnimalKind.Chicken)
        {
            WorldBuilder.Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.3f, 0f), new Vector3(0.4f, 0.35f, 0.5f), Color.white);
            WorldBuilder.Part(t, PrimitiveType.Sphere, new Vector3(0f, 0.5f, 0.25f), new Vector3(0.2f, 0.2f, 0.2f), Color.white);
            WorldBuilder.Part(t, PrimitiveType.Cube, new Vector3(0f, 0.48f, 0.38f), new Vector3(0.08f, 0.05f, 0.12f), new Color(1f, 0.6f, 0.1f));
            markerY = 0.95f;
        }
        else
        {
            WorldBuilder.Part(t, PrimitiveType.Cube, new Vector3(0f, 0.8f, 0f), new Vector3(0.8f, 0.7f, 1.4f), new Color(0.9f, 0.88f, 0.85f));
            WorldBuilder.Part(t, PrimitiveType.Cube, new Vector3(0.2f, 0.9f, -0.2f), new Vector3(0.45f, 0.4f, 0.5f), new Color(0.35f, 0.25f, 0.2f));
            WorldBuilder.Part(t, PrimitiveType.Cube, new Vector3(0f, 1.0f, 0.85f), new Vector3(0.5f, 0.45f, 0.5f), new Color(0.9f, 0.88f, 0.85f));
            foreach (float x in new[] { -0.25f, 0.25f })
            {
                foreach (float z in new[] { -0.5f, 0.5f })
                {
                    WorldBuilder.Part(t, PrimitiveType.Cube, new Vector3(x, 0.25f, z), new Vector3(0.15f, 0.5f, 0.15f), new Color(0.35f, 0.25f, 0.2f));
                }
            }
            markerY = 1.9f;
        }

        var a = go.AddComponent<Animal>();
        a.kind = kind;
        a.home = homePos;
        a.radius = wanderRadius;

        // Floating yellow ball while a product is ready
        a.marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(a.marker.GetComponent<Collider>());
        a.marker.transform.SetParent(t, false);
        a.marker.transform.localPosition = new Vector3(0f, markerY, 0f);
        a.marker.transform.localScale = Vector3.one * 0.25f;
        Util.Tint(a.marker, new Color(1f, 0.9f, 0.2f));
        a.marker.SetActive(false);

        return a;
    }

    public AnimalSave Capture()
    {
        return new AnimalSave { kind = (int)kind, fed = fed, ready = ready };
    }
}
