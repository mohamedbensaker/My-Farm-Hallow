using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class SaveData
{
    // 2 = adds introDone / tutorialStep. Older saves skip the intro and tutorial.
    // 3 = adds the starter kit (Grandma's chest, Old Tom's seeds). Older saves already have their tools.
    public int version = 3;
    public bool starterChest;
    public bool starterSeeds;
    public bool introDone;
    public int tutorialStep;
    public int day = 1;
    public float minutes;
    public bool raining;
    public int money;
    public int energy;
    public int maxEnergy = 100;
    public int selected;
    public int binPending;
    public List<ItemStack> items = new List<ItemStack>();
    public List<LandSave> lands = new List<LandSave>();
    public List<AnimalSave> animals = new List<AnimalSave>();
    public List<QuestSave> quests = new List<QuestSave>();
    public List<NpcSave> npcs = new List<NpcSave>();
}

/// <summary>JSON save file in Application.persistentDataPath.</summary>
public class SaveSystem : MonoBehaviour
{
    public static SaveSystem I { get; private set; }

    string SavePath { get { return Path.Combine(Application.persistentDataPath, "farm_save.json"); } }

    void Awake() { I = this; }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    IEnumerator Start()
    {
        // Wait one frame so every Land has finished its own Start()
        yield return null;
        Load();
    }

    public void Save()
    {
        var clock = GameClock.I;
        var inv = Inventory.I;
        if (clock == null || inv == null) return;

        var d = new SaveData();
        d.day = clock.day;
        d.minutes = clock.minutes;
        d.raining = clock.raining;
        d.money = inv.money;
        d.energy = inv.energy;
        d.maxEnergy = inv.maxEnergy;
        d.selected = inv.selected;
        d.binPending = ShipBin.I != null ? ShipBin.I.pending : 0;
        d.introDone = IntroStory.I == null || IntroStory.I.done;
        d.tutorialStep = Tutorial.I != null ? Tutorial.I.step : 0;
        d.starterChest = StarterKit.I == null || StarterKit.I.chestOpened;
        d.starterSeeds = StarterKit.I == null || StarterKit.I.seedsGiven;

        foreach (var s in inv.slots) d.items.Add(new ItemStack { id = s.id, count = s.count });
        foreach (var l in FindObjectsByType<Land>(FindObjectsSortMode.None)) d.lands.Add(l.Capture());
        foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None)) d.npcs.Add(n.Capture());
        if (AnimalManager.I != null) d.animals = AnimalManager.I.Capture();
        if (QuestManager.I != null) d.quests = QuestManager.I.Capture();

        try
        {
            File.WriteAllText(SavePath, JsonUtility.ToJson(d, true));
            GameUI.Toast("Game saved");
        }
        catch (Exception e)
        {
            Debug.LogError("Save failed: " + e.Message);
        }
    }

    public void Load()
    {
        if (!File.Exists(SavePath)) return;

        SaveData d;
        try
        {
            d = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
        }
        catch (Exception e)
        {
            Debug.LogError("Load failed: " + e.Message);
            return;
        }
        if (d == null) return;

        var clock = GameClock.I;
        var inv = Inventory.I;

        clock.day = d.day;
        clock.minutes = d.minutes;
        clock.raining = d.raining;

        inv.money = d.money;
        inv.maxEnergy = d.maxEnergy > 0 ? d.maxEnergy : 100;
        inv.energy = d.energy;
        inv.selected = Mathf.Clamp(d.selected, 0, Inventory.SlotCount - 1);
        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            if (i < d.items.Count)
            {
                inv.slots[i].id = d.items[i].id ?? "";
                inv.slots[i].count = d.items[i].count;
            }
            else
            {
                inv.slots[i].id = "";
                inv.slots[i].count = 0;
            }
        }

        var map = new Dictionary<string, LandSave>();
        foreach (var s in d.lands) map[s.key] = s;
        foreach (var l in FindObjectsByType<Land>(FindObjectsSortMode.None))
        {
            LandSave ls;
            if (map.TryGetValue(l.Key, out ls)) l.Restore(ls);
        }

        if (ShipBin.I != null) ShipBin.I.pending = d.binPending;

        if (AnimalManager.I != null) AnimalManager.I.Restore(d.animals);
        if (QuestManager.I != null) QuestManager.I.Restore(d.quests);

        var npcMap = new Dictionary<string, NpcSave>();
        foreach (var s in d.npcs) npcMap[s.id] = s;
        foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None))
        {
            NpcSave ns;
            if (npcMap.TryGetValue(n.npcId, out ns)) n.Restore(ns);
        }

        // Story and tutorial progress (saves made before version 2 count as finished)
        bool oldSave = d.version < 2;
        if (IntroStory.I != null) IntroStory.I.done = oldSave || d.introDone;
        if (Tutorial.I != null) Tutorial.I.Restore(oldSave ? Tutorial.I.StepCount : d.tutorialStep);
        if (StarterKit.I != null)
        {
            bool before3 = d.version < 3;
            StarterKit.I.Restore(before3 || d.starterChest, before3 || d.starterSeeds);
        }

        // Forage depends on the season, which may have changed with the loaded day
        if (ForageManager.I != null) ForageManager.I.Respawn();

        GameUI.Toast("Welcome back! Day " + clock.day);
    }

    public bool HasSave { get { return File.Exists(SavePath); } }

    string BackupPath { get { return Path.Combine(Application.persistentDataPath, "farm_save_backup.json"); } }

    /// <summary>Starts over. The old save is kept as farm_save_backup.json so it can be restored.</summary>
    public void DeleteSave()
    {
        if (!File.Exists(SavePath)) return;
        File.Copy(SavePath, BackupPath, true);
        File.Delete(SavePath);
        Debug.Log("[Farm] Save erased. Backup kept at " + BackupPath);
    }

    public bool HasBackup { get { return File.Exists(BackupPath); } }

    /// <summary>Puts the last erased save back.</summary>
    public void RestoreBackup()
    {
        if (!File.Exists(BackupPath)) return;
        File.Copy(BackupPath, SavePath, true);
        Debug.Log("[Farm] Save restored from backup.");
    }
}
