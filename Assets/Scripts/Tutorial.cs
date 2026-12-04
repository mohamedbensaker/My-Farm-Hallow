using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Step-by-step tutorial for the first day. Each step shows a goal in a panel at the top right,
/// a bouncing arrow over the thing to use (or over the hotbar slot to pick), and completes
/// on its own as soon as the player has done it. Progress is saved; Esc > Skip tutorial ends it.
/// To add or change steps, edit BuildSteps().
/// </summary>
public class Tutorial : MonoBehaviour
{
    public static Tutorial I { get; private set; }

    class Step
    {
        public string title;
        public Func<string> hint;
        public Func<bool> done;
        public Func<Vector3?> target;   // world point to point at (null = none)
        public Func<string> slotItem;   // hotbar item to point at (null = none)
        public Action enter;
    }

    readonly List<Step> steps = new List<Step>();

    /// <summary>Index of the current step. Equal to the step count when finished.</summary>
    public int step;
    public bool active;

    public bool Finished { get { return step >= steps.Count; } }
    public int StepCount { get { return steps.Count; } }

    // Per-step baselines
    Vector3 startPos;
    int startDay;
    bool shopSeen;

    // "Step complete" flash
    string flashTitle;
    float flashUntil;

    PlayerController player;
    Land[] lands = new Land[0];

    void Awake()
    {
        I = this;
        BuildSteps();
    }

    void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
        lands = FindObjectsByType<Land>(FindObjectsSortMode.None);
        GameClock.OnNewDay += OnNewDay;
    }

    void OnDestroy()
    {
        GameClock.OnNewDay -= OnNewDay;
        if (I == this) I = null;
    }

    // ------------------------------------------------------------------ control

    /// <summary>Starts the tutorial from the first step (called when the intro ends).</summary>
    public void Begin()
    {
        step = 0;
        active = true;
        EnterStep();
    }

    /// <summary>Restores progress from a save.</summary>
    public void Restore(int savedStep)
    {
        step = Mathf.Clamp(savedStep, 0, steps.Count);
        active = !Finished;
        if (active) EnterStep();
    }

    public void Skip()
    {
        step = steps.Count;
        active = false;
        if (StarterKit.I != null) StarterKit.I.GiveAllMissing();
        GameUI.Toast("Tutorial skipped. Press H for the controls.");
    }

    void EnterStep()
    {
        if (player == null) player = FindFirstObjectByType<PlayerController>();
        startPos = player != null ? player.transform.position : Vector3.zero;
        startDay = GameClock.I != null ? GameClock.I.day : 1;
        shopSeen = false;
        if (!Finished && steps[step].enter != null) steps[step].enter();
    }

    void Complete()
    {
        flashTitle = steps[step].title;
        flashUntil = Time.unscaledTime + 1.6f;
        SoundManager.Play("pickup");
        step++;
        if (Finished)
        {
            active = false;
            Inventory.I.money += 100;
            Inventory.I.Add("seed_turnip", 5);
            SoundManager.Play("coin");
            GameUI.Toast("Tutorial complete! Old Tom left you 100g and 5 Turnip Seeds.");
            Dialogue.Say("Old Tom", -1,
                "Not bad for your first day. Your grandmother would be smiling.",
                "Water your crops every morning, ship what you grow, and help out the folks in town. The rest you'll learn by doing.");
        }
        else EnterStep();
    }

    void OnNewDay()
    {
        // The day changes right before the game saves, so finish the "sleep" step now to save it as done
        if (active && !Finished) Check();
    }

    void Update()
    {
        if (!active || Finished) return;
        if (IntroStory.Playing || GameUI.MenuOpen) return;
        if (GameUI.ShopOpen) shopSeen = true;
        Check();
    }

    void Check()
    {
        if (steps[step].done()) Complete();
    }

    // ------------------------------------------------------------------ steps

    void BuildSteps()
    {
        steps.Add(new Step
        {
            title = "Stretch your legs",
            hint = () => "Move around with W A S D. Hold Shift to run.",
            done = () => player != null && Flat(player.transform.position - startPos) > 3f,
        });
        steps.Add(new Step
        {
            title = "Grandma's chest",
            hint = () => "Grandma left you something. Walk to the glowing chest by the farmhouse porch and press E to open it.",
            done = () => Kit(k => k.chestOpened),
            target = () => Pos<GrandmaChest>(),
        });
        steps.Add(new Step
        {
            title = "Grab your hoe",
            hint = () => "Press " + KeyFor("hoe") + " or scroll the mouse wheel to pick the Hoe from your toolbar.",
            done = () => Selected("hoe"),
            slotItem = () => "hoe",
        });
        steps.Add(new Step
        {
            title = "Till the soil",
            hint = () => "Stand on a patch of soil (it lights up) and left-click to till it." + (Selected("hoe") ? "" : "\nYou need the Hoe selected."),
            done = () => AnyLand(l => l.landStatus != Land.LandStatus.Soil || l.crop != null),
            target = () => NearestLand(l => l.landStatus == Land.LandStatus.Soil && l.crop == null),
            slotItem = () => Selected("hoe") ? null : "hoe",
        });
        steps.Add(new Step
        {
            title = "Pick some flowers",
            hint = () => "Old Tom has Grandma's seeds, but he wants something in return. Pick " + StarterKit.ForageNeeded + " " +
                         StarterKit.WantedName + " growing around the farm: walk up to one and press E.  (" +
                         Mathf.Min(StarterKit.ForageNeeded, Inventory.I.Count(StarterKit.WantedForage)) + " / " + StarterKit.ForageNeeded + ")",
            done = () => Kit(k => k.seedsGiven || Inventory.I.Count(StarterKit.WantedForage) >= StarterKit.ForageNeeded),
            target = () => NearestForage(StarterKit.WantedForage),
        });
        steps.Add(new Step
        {
            title = "Trade with Old Tom",
            hint = () => Inventory.I.Count(StarterKit.WantedForage) >= StarterKit.ForageNeeded || Kit(k => k.seedsGiven)
                ? "Bring the " + StarterKit.WantedName.ToLower() + " to Old Tom and press E to trade them for seeds."
                : "You need " + StarterKit.ForageNeeded + " " + StarterKit.WantedName.ToLower() + " for Old Tom. Go pick some more.",
            done = () => Kit(k => k.seedsGiven),
            target = () => Inventory.I.Count(StarterKit.WantedForage) >= StarterKit.ForageNeeded ? NpcPos("tom") : NearestForage(StarterKit.WantedForage),
        });
        steps.Add(new Step
        {
            title = "Plant some seeds",
            hint = () => "Pick the Turnip Seeds (" + KeyFor("seed_turnip") + "), stand on the tilled soil and left-click to plant. Turnips grow in Spring.",
            done = () => AnyLand(l => l.crop != null),
            target = () => NearestLand(l => l.landStatus != Land.LandStatus.Soil && l.crop == null),
            slotItem = () => IsSeedSelected() ? null : "seed_turnip",
        });
        steps.Add(new Step
        {
            title = "Water your crop",
            hint = () => "Pick the Watering Can (" + KeyFor("can") + ") and left-click the planted soil. Crops only grow on days they are watered.",
            done = () => AnyLand(l => l.crop != null && l.landStatus == Land.LandStatus.Watered),
            target = () => NearestLand(l => l.crop != null && l.landStatus != Land.LandStatus.Watered),
            slotItem = () => Selected("can") ? null : "can",
        });
        steps.Add(new Step
        {
            title = "Say hello to Mira",
            hint = () => "Walk up to Mira and press E to talk. Villagers give you quests and love gifts.",
            done = () => TalkedTo("mira"),
            target = () => NpcPos("mira"),
        });
        steps.Add(new Step
        {
            title = "Visit the shop",
            hint = () => "Press E at the produce stand to buy seeds, animal feed and animals. Esc closes the shop.",
            done = () => shopSeen && !GameUI.ShopOpen,
            target = () => Pos<ShopStall>(),
        });
        steps.Add(new Step
        {
            title = "The shipping bin",
            hint = () => "Walk over to the shipping bin. Select crops and press E here to sell them; the gold arrives the next morning.",
            done = () => Near(Pos<ShipBin>(), 2.6f),
            target = () => Pos<ShipBin>(),
        });
        steps.Add(new Step
        {
            title = "Rest for tomorrow",
            hint = () => "Crops grow overnight. Go to the farmhouse door and press E to sleep. Sleeping also saves your game.",
            done = () => GameClock.I != null && GameClock.I.day > startDay,
            target = () => Pos<Bed>(),
        });
    }

    // ------------------------------------------------------------------ helpers

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    static bool Kit(Func<StarterKit, bool> f) { return StarterKit.I == null || f(StarterKit.I); }

    Vector3? NearestForage(string id)
    {
        if (player == null) return null;
        ForageItem best = null;
        float bd = float.MaxValue;
        foreach (var f in FindObjectsByType<ForageItem>(FindObjectsSortMode.None))
        {
            if (f.itemId != id) continue;
            float d = (f.transform.position - player.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = f; }
        }
        return best != null ? best.transform.position + Vector3.up * 0.3f : (Vector3?)null;
    }

    static bool Selected(string id)
    {
        var d = Inventory.I != null ? Inventory.I.SelectedDef : null;
        return d != null && d.id == id;
    }

    static bool IsSeedSelected()
    {
        var d = Inventory.I != null ? Inventory.I.SelectedDef : null;
        return d != null && d.type == ItemType.Seed;
    }

    /// <summary>Hotbar key label for the slot holding this item ("1".."9", "0", "-", "=").</summary>
    static string KeyFor(string id)
    {
        var inv = Inventory.I;
        if (inv == null) return "its key";
        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            if (!inv.slots[i].IsEmpty && inv.slots[i].id == id)
                return "key " + (i < 9 ? (i + 1).ToString() : (i == 9 ? "0" : (i == 10 ? "-" : "=")));
        }
        return "its key";
    }

    static int SlotOf(string id)
    {
        var inv = Inventory.I;
        if (inv == null || id == null) return -1;
        for (int i = 0; i < Inventory.SlotCount; i++)
            if (!inv.slots[i].IsEmpty && inv.slots[i].id == id) return i;
        return -1;
    }

    bool AnyLand(Func<Land, bool> f)
    {
        foreach (var l in lands) if (l != null && f(l)) return true;
        return false;
    }

    Vector3? NearestLand(Func<Land, bool> f)
    {
        if (player == null) return null;
        Land best = null;
        float bd = float.MaxValue;
        foreach (var l in lands)
        {
            if (l == null || !f(l)) continue;
            float d = (l.transform.position - player.transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = l; }
        }
        if (best == null) return null;
        var col = best.GetComponent<Collider>();
        return col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z) : best.transform.position;
    }

    static Vector3? Pos<T>() where T : Component
    {
        var c = FindFirstObjectByType<T>();
        if (c == null) return null;
        var col = c.GetComponentInChildren<Collider>();
        return col != null ? col.bounds.center : c.transform.position;
    }

    static Vector3? NpcPos(string id)
    {
        foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None))
            if (n.npcId == id) return n.transform.position + Vector3.up * 1.4f;
        return null;
    }

    static bool TalkedTo(string id)
    {
        foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None))
            if (n.npcId == id && (n.talkedToday || n.friendship > 0)) return true;
        return false;
    }

    bool Near(Vector3? p, float r)
    {
        if (player == null || !p.HasValue) return false;
        return Flat(player.transform.position - p.Value) < r;
    }

    // ------------------------------------------------------------------ drawing

    GUIStyle titleSt, hintSt, headSt, smallSt;

    void Styles()
    {
        if (titleSt != null) return;
        headSt = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        headSt.normal.textColor = Color.white;
        titleSt = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
        titleSt.normal.textColor = new Color(1f, 0.85f, 0.4f);
        hintSt = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
        hintSt.normal.textColor = new Color(0.95f, 0.95f, 0.95f);
        smallSt = new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleRight };
        smallSt.normal.textColor = new Color(1f, 1f, 1f, 0.5f);
    }

    void OnGUI()
    {
        bool flash = Time.unscaledTime < flashUntil;
        if ((!active || Finished) && !flash) return;
        if (IntroStory.Playing || GameUI.MenuOpen || GameUI.PauseOpen || GameUI.ShopOpen) return;
        if (Inventory.I == null) return;

        Styles();
        GUI.depth = 1;
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;

        Rect panel = new Rect(W - 350, 44, 340, 118);
        Rect tab = new Rect(panel.x + 12, 12, 170, 34);

        UIKit.Draw(tab, UIKit.TabBlue, new Color(0.3f, 0.4f, 0.8f, 0.95f));
        UIKit.Draw(panel, UIKit.PanelDark, new Color(0.15f, 0.13f, 0.2f, 0.92f));

        if (flash)
        {
            GUI.Label(new Rect(tab.x + 14, tab.y + 2, tab.width - 20, tab.height - 4), "STEP COMPLETE", headSt);
            float pop = 1f + 0.25f * Mathf.Clamp01((flashUntil - Time.unscaledTime - 1.3f) / 0.3f);
            float sz = 44f * pop;
            if (!UIKit.Icon(new Rect(panel.x + 20 + (44 - sz) / 2f, panel.y + 36 + (44 - sz) / 2f, sz, sz), "check"))
                GUI.Label(new Rect(panel.x + 20, panel.y + 36, 44, 44), "OK", titleSt);
            GUI.Label(new Rect(panel.x + 76, panel.y + 44, panel.width - 92, 50), flashTitle, titleSt);
            return;
        }

        var st = steps[step];
        GUI.Label(new Rect(tab.x + 14, tab.y + 2, tab.width - 20, tab.height - 4), "TUTORIAL  " + (step + 1) + " / " + steps.Count, headSt);
        GUI.Label(new Rect(panel.x + 18, panel.y + 12, panel.width - 36, 26), st.title, titleSt);
        GUI.Label(new Rect(panel.x + 18, panel.y + 38, panel.width - 36, 70), st.hint(), hintSt);
        GUI.Label(new Rect(panel.x, panel.yMax + 2, panel.width - 8, 18), "Esc > Skip tutorial", smallSt);

        if (GameUI.Blocking) return;   // no arrows over dialogue, fishing etc.

        // Arrow over a hotbar slot (same layout as GameUI.DrawHotbar)
        string slotItem = st.slotItem != null ? st.slotItem() : null;
        int slot = SlotOf(slotItem);
        if (slot >= 0)
        {
            const float size = 56f, gap = 6f;
            float total = Inventory.SlotCount * (size + gap) - gap;
            float x = (W - total) / 2f + slot * (size + gap) + size / 2f;
            float y = H - size - 14f - 34f;
            DrawArrow(new Vector2(x, y - 60f), 0f);
        }
        else
        {
            var target = st.target != null ? st.target() : null;
            if (target.HasValue) DrawWorldArrow(target.Value + Vector3.up * 0.6f, s, W, H);
        }
    }

    void DrawWorldArrow(Vector3 world, float s, float W, float H)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(world);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }
        Vector2 p = new Vector2(sp.x / s, (Screen.height - sp.y) / s);

        const float margin = 50f;
        bool onScreen = !behind && p.x > margin && p.x < W - margin && p.y > margin + 60f && p.y < H - 140f;
        if (onScreen)
        {
            DrawArrow(new Vector2(p.x, p.y - 70f), 0f);
            return;
        }

        // Off screen: pin the arrow to the edge and point it toward the target
        Vector2 c = new Vector2(W / 2f, H / 2f);
        Vector2 d = p - c;
        if (d.sqrMagnitude < 1f) d = Vector2.down;
        float kx = (W / 2f - margin) / Mathf.Max(0.001f, Mathf.Abs(d.x));
        float ky = (H / 2f - margin - 70f) / Mathf.Max(0.001f, Mathf.Abs(d.y));
        Vector2 edge = c + d * Mathf.Min(kx, ky);
        float angle = Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;  // 0 = pointing down
        DrawArrow(edge, -angle, false);
    }

    void DrawArrow(Vector2 at, float angle, bool bob = true)
    {
        float b = bob ? Mathf.Sin(Time.unscaledTime * 5f) * 7f : 0f;
        Rect r = new Rect(at.x - 20f, at.y - 22f + b, 40f, 44f);
        Matrix4x4 m = GUI.matrix;
        // The pivot is applied in screen pixels, so convert it through the UI scale matrix
        if (angle != 0f) GUIUtility.RotateAroundPivot(angle, m.MultiplyPoint3x4(at));
        if (!UIKit.Icon(r, "arrow_down"))
        {
            Color old = GUI.color;
            GUI.color = new Color(1f, 0.85f, 0.2f);
            GUI.DrawTexture(new Rect(at.x - 8, at.y - 20 + b, 16, 28), Texture2D.whiteTexture);
            GUI.color = old;
        }
        GUI.matrix = m;
    }
}
