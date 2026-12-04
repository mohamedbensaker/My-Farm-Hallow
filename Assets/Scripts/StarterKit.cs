using UnityEngine;

/// <summary>
/// The player starts empty-handed and earns the starter kit:
///  1. Grandma's chest by the farmhouse porch holds the Hoe, the Watering Can and a note from her.
///  2. Old Tom trades the first seeds for 3 of the season's forage (daffodils in spring).
/// Progress is saved (SaveData v3). Skipping the tutorial hands over whatever is still missing.
/// </summary>
public class StarterKit : MonoBehaviour
{
    public static StarterKit I { get; private set; }

    public bool chestOpened;
    public bool seedsGiven;

    public const int ForageNeeded = 3;
    public const int TurnipSeeds = 8;
    public const int PotatoSeeds = 5;

    GrandmaChest chest;

    void Awake() { I = this; }

    void OnDestroy() { if (I == this) I = null; }

    void Start()
    {
        PlaceChest();
    }

    /// <summary>Item Tom asks for: the forage of the current season (daffodil in spring).</summary>
    public static string WantedForage
    {
        get { return ForageManager.SeasonItem(GameClock.I != null ? GameClock.I.Season : 0); }
    }

    public static string WantedName
    {
        get
        {
            var d = ItemDB.Get(WantedForage);
            string n = d != null ? d.displayName : "flowers";
            return n.EndsWith("s") ? n : n + "s";
        }
    }

    // ------------------------------------------------------------------ chest

    void PlaceChest()
    {
        var bed = FindFirstObjectByType<Bed>();
        if (bed == null) return;
        Vector3 door = bed.transform.position;
        float groundY = door.y - 0.8f;
        var player = PlayerController.Local;
        if (player != null && Mathf.Abs(player.transform.position.y - groundY) > 0.5f) groundY = player.transform.position.y;

        // Beside the porch steps, facing the yard (the house faces -Z)
        Vector3 pos = new Vector3(door.x + 1.9f, groundY, door.z - 0.9f);
        var go = new GameObject("Grandma's Chest");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.identity;   // front (-Z) faces the yard
        chest = go.AddComponent<GrandmaChest>();
        chest.Build(chestOpened);
    }

    /// <summary>Called by the chest. Gives the tools and shows Grandma's note.</summary>
    public void OpenChest()
    {
        if (chestOpened) return;
        chestOpened = true;
        GiveTools();
        SoundManager.Play("pickup");
        GameUI.Toast("Got the Hoe and the Watering Can!");
        Dialogue.Say("Grandma's note", -1,
            "My dear, if you're reading this, the farm is yours now. These old tools served me for fifty years.",
            "The hoe breaks the soil, the can keeps it alive. Old Tom has my seed sack, and he'll want something pretty for it. He always did.",
            "Love, Grandma");
    }

    void GiveTools()
    {
        var inv = Inventory.I;
        if (inv.Count("hoe") == 0) inv.Add("hoe", 1);
        if (inv.Count("can") == 0) inv.Add("can", 1);
    }

    // ------------------------------------------------------------------ Old Tom's trade

    public bool CanTrade { get { return !seedsGiven && Inventory.I != null && Inventory.I.Count(WantedForage) >= ForageNeeded; } }

    /// <summary>Old Tom's side of the trade. Returns true if this handled the conversation.</summary>
    public bool TalkToTom(string npcName, int hearts)
    {
        if (seedsGiven) return false;
        var inv = Inventory.I;
        int have = inv.Count(WantedForage);
        if (have >= ForageNeeded)
        {
            inv.Remove(WantedForage, ForageNeeded);
            GiveSeeds();
            SoundManager.Play("coin");
            GameUI.Toast("Got " + TurnipSeeds + " Turnip Seeds and " + PotatoSeeds + " Potato Seeds!");
            Dialogue.Say(npcName, hearts,
                "Well now, " + WantedName.ToLower() + "! She used to bring me a bunch every spring. Fair's fair.",
                "Here's her seed sack. Turnips are quick, potatoes pay better. Plant them in the tilled soil and water them every day.");
            return true;
        }

        if (!chestOpened)
        {
            Dialogue.Say(npcName, hearts,
                "Morning. Before anything else, open your grandmother's chest by the porch. She left something for you.");
            return true;
        }

        string need = have > 0 ? (ForageNeeded - have) + " more " : ForageNeeded + " ";
        Dialogue.Say(npcName, hearts,
            "Seeds? I've got your grandmother's seed sack right here.",
            "But nothing's free in Hallow. Bring me " + need + WantedName.ToLower() + ". They grow wild around the farm, just walk up and press E.");
        return true;
    }

    void GiveSeeds()
    {
        seedsGiven = true;
        Inventory.I.Add("seed_turnip", TurnipSeeds);
        Inventory.I.Add("seed_potato", PotatoSeeds);
    }

    /// <summary>Tutorial skipped: hand over whatever the player hasn't earned yet.</summary>
    public void GiveAllMissing()
    {
        if (!chestOpened)
        {
            chestOpened = true;
            GiveTools();
            if (chest != null) chest.SetOpen(true, false);
        }
        if (!seedsGiven) GiveSeeds();
    }

    /// <summary>From a save.</summary>
    public void Restore(bool opened, bool seeds)
    {
        chestOpened = opened;
        seedsGiven = seeds;
        if (chest != null) chest.SetOpen(opened, false);
    }
}

/// <summary>Grandma's wooden chest. E opens it once; the lid swings up.</summary>
public class GrandmaChest : MonoBehaviour, IInteractable
{
    Transform lid;
    float lidTarget, lidAngle;
    GameObject glow;

    public string Prompt
    {
        get { return StarterKit.I != null && !StarterKit.I.chestOpened ? "E: Open Grandma's chest" : "Grandma's chest (empty)"; }
    }

    public void Build(bool open)
    {
        Color wood = new Color(0.47f, 0.3f, 0.16f);
        Color dark = new Color(0.3f, 0.18f, 0.09f);
        Color metal = new Color(0.75f, 0.6f, 0.25f);

        // Body (its collider blocks the player and is what the interaction finds)
        WorldBuilder.Part(transform, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.5f, 0.55f), wood);
        WorldBuilder.Part(transform, PrimitiveType.Cube, new Vector3(0f, 0.03f, 0f), new Vector3(0.96f, 0.06f, 0.6f), dark);
        foreach (float x in new[] { -0.3f, 0.3f })
            NoCollider(WorldBuilder.Part(transform, PrimitiveType.Cube, new Vector3(x, 0.25f, 0f), new Vector3(0.06f, 0.52f, 0.57f), dark));

        // Lid on a hinge at the back edge
        lid = new GameObject("Lid").transform;
        lid.SetParent(transform, false);
        lid.localPosition = new Vector3(0f, 0.5f, 0.275f);
        NoCollider(WorldBuilder.Part(lid, PrimitiveType.Cube, new Vector3(0f, 0.07f, -0.275f), new Vector3(0.94f, 0.14f, 0.57f), wood));
        foreach (float x in new[] { -0.3f, 0.3f })
            NoCollider(WorldBuilder.Part(lid, PrimitiveType.Cube, new Vector3(x, 0.07f, -0.275f), new Vector3(0.06f, 0.16f, 0.59f), dark));
        NoCollider(WorldBuilder.Part(lid, PrimitiveType.Cube, new Vector3(0f, 0.02f, -0.565f), new Vector3(0.12f, 0.14f, 0.03f), metal));

        // A soft golden glow while it's still closed, so it stands out
        glow = WorldBuilder.Part(transform, PrimitiveType.Sphere, new Vector3(0f, 0.9f, 0f), new Vector3(0.16f, 0.16f, 0.16f), new Color(1f, 0.85f, 0.3f));
        NoCollider(glow);

        SetOpen(open, false);
    }

    static void NoCollider(GameObject go)
    {
        var c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
    }

    public void SetOpen(bool open, bool animate)
    {
        lidTarget = open ? 105f : 0f;   // + about X lifts the front edge
        if (!animate) { lidAngle = lidTarget; Apply(); }
        if (glow != null) glow.SetActive(!open);
    }

    void Apply()
    {
        if (lid != null) lid.localRotation = Quaternion.Euler(lidAngle, 0f, 0f);
    }

    void Update()
    {
        if (glow != null && glow.activeSelf)
            glow.transform.localPosition = new Vector3(0f, 0.9f + Mathf.Sin(Time.time * 3f) * 0.08f, 0f);
        if (Mathf.Abs(lidAngle - lidTarget) < 0.1f) return;
        lidAngle = Mathf.MoveTowards(lidAngle, lidTarget, 220f * Time.deltaTime);
        Apply();
    }

    public void Interact(PlayerController player)
    {
        var kit = StarterKit.I;
        if (kit == null) return;
        if (kit.chestOpened)
        {
            GameUI.Toast("The chest is empty now.");
            return;
        }
        if (player != null)
        {
            player.Face(transform.position);
            player.PlayAction("Plant", 1.2f);   // kneel down to open it
        }
        SetOpen(true, true);
        kit.OpenChest();
    }
}
