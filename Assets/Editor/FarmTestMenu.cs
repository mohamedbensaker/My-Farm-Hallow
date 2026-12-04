#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Farm > Test ... (Play mode only): runs game actions directly so they can be checked without keyboard/mouse.</summary>
public static class FarmTestMenu
{
    static bool Ready()
    {
        if (!Application.isPlaying || Inventory.I == null || GameClock.I == null)
        {
            Debug.LogWarning("[Farm] Enter Play mode (and press Play/Continue in the menu) first.");
            return false;
        }
        return true;
    }

    static PlayerController Player() { return Object.FindFirstObjectByType<PlayerController>(); }

    static void Teleport(Component target)
    {
        var p = Player();
        if (p == null || target == null) return;
        var cc = p.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 pos = target.transform.position + new Vector3(0f, 0.1f, -1.0f);
        p.transform.position = pos;
        if (cc != null) cc.enabled = true;
    }

    static void Use<T>(string label) where T : Component
    {
        if (!Ready()) return;
        var t = Object.FindFirstObjectByType<T>();
        if (t == null) { Debug.LogWarning("[Farm] No " + label + " found in the scene."); return; }
        Teleport(t);
        ((IInteractable)t).Interact(Player());
        Debug.Log("[Farm] Used " + label + " (prompt: " + ((IInteractable)t).Prompt + ")");
    }

    [MenuItem("Farm/Spawn Test Animals")]
    static void Spawn()
    {
        if (!Application.isPlaying || AnimalManager.I == null || !AnimalManager.I.hasHome)
        {
            Debug.LogWarning("[Farm] Enter Play mode (and start the game) first.");
            return;
        }
        AnimalManager.I.Spawn(AnimalKind.Chicken, false, true);
        AnimalManager.I.Spawn(AnimalKind.Cow, false, true);
        Debug.Log("[Farm] Spawned a test hen and cow.");
    }

    [MenuItem("Farm/Test/Open Shop")]
    static void Shop() { Use<ShopStall>("shop"); }

    [MenuItem("Farm/Test/Go To Bed Door (no interact)")]
    static void GoBed()
    {
        if (!Ready()) return;
        var t = Object.FindFirstObjectByType<Bed>();
        if (t == null) { Debug.LogWarning("[Farm] No Bed found."); return; }
        Teleport(t);
        var col = t.GetComponent<Collider>();
        Debug.Log("[Farm] Bed object '" + t.name + "' at " + t.transform.position + ", collider=" + (col != null ? col.GetType().Name + " trigger=" + col.isTrigger + " active=" + col.enabled : "NONE") + ", player at " + Player().transform.position);
    }

    [MenuItem("Farm/Test/Sleep In Bed")]
    static void Sleep()
    {
        if (!Ready()) return;
        int d = GameClock.I.day;
        Use<Bed>("bed");
        Debug.Log("[Farm] Day " + d + " -> " + GameClock.I.day + ", energy " + Inventory.I.energy + ", time " + GameClock.I.TimeString());
    }

    [MenuItem("Farm/Test/Ship Items (then sleep)")]
    static void Ship()
    {
        if (!Ready()) return;
        var inv = Inventory.I;
        string crop = ItemDB.Get("turnip") != null ? "turnip" : null;
        if (crop == null) { Debug.LogWarning("[Farm] No 'turnip' item id."); return; }
        inv.Add(crop, 5);
        for (int i = 0; i < inv.slots.Length; i++)
            if (!inv.slots[i].IsEmpty && inv.slots[i].id == crop) { inv.selected = i; break; }
        int money0 = inv.money;
        Use<ShipBin>("shipping bin");
        var bin = Object.FindFirstObjectByType<ShipBin>();
        Debug.Log("[Farm] Bin pending = " + (bin != null ? bin.pending : -1) + ", money " + money0);
        GameClock.I.Sleep();
        Debug.Log("[Farm] After sleeping: money " + inv.money + " (expected +" + (bin != null ? "pending paid" : "?") + ")");
    }

    [MenuItem("Farm/Test/Talk To All Villagers")]
    static void Talk()
    {
        if (!Ready()) return;
        foreach (var n in Object.FindObjectsByType<Npc>(FindObjectsSortMode.None))
        {
            Teleport(n);
            n.Interact(Player());
            Debug.Log("[Farm] Talked to " + n.npcName + " (friendship " + n.friendship + ", prompt: " + n.Prompt + ")");
        }
    }

    [MenuItem("Farm/Test/Catch A Fish")]
    static void Fish()
    {
        if (!Ready()) return;
        var f = Object.FindFirstObjectByType<FishingSpot>();
        if (f == null) { Debug.LogWarning("[Farm] No fishing spot found."); return; }
        Teleport(f);
        var m = typeof(FishingSpot).GetMethod("Catch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (m != null) m.Invoke(f, null);
        Debug.Log("[Farm] Fish test done.");
    }

    [MenuItem("Farm/Test/Give 1000 Gold")]
    static void Gold()
    {
        if (!Ready()) return;
        Inventory.I.money += 1000;
        Debug.Log("[Farm] Money now " + Inventory.I.money);
    }

    [MenuItem("Farm/Test/Log State")]
    static void LogState()
    {
        if (!Ready()) return;
        var c = GameClock.I;
        Debug.Log("[Farm] Day " + c.day + " " + GameClock.SeasonNames[c.Season] + " " + c.DayOfSeason + ", " + c.TimeString() + ", gold " + Inventory.I.money + ", energy " + Inventory.I.energy);
    }
}
#endif
