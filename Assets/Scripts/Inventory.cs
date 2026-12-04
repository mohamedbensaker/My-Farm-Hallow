using System;
using UnityEngine;

[Serializable]
public class ItemStack
{
    public string id = "";
    public int count;

    public bool IsEmpty { get { return string.IsNullOrEmpty(id) || count <= 0; } }
}

/// <summary>Player inventory (hotbar), money and energy.</summary>
public class Inventory : MonoBehaviour
{
    public static Inventory I { get; private set; }

    public const int SlotCount = 12;

    public ItemStack[] slots = new ItemStack[SlotCount];
    public int selected;
    public int money = 500;
    public int energy = 100;
    public int maxEnergy = 100;

    void Awake()
    {
        I = this;
        for (int i = 0; i < SlotCount; i++) slots[i] = new ItemStack();

        // Empty-handed on purpose: tools come from Grandma's chest and seeds from Old Tom (see StarterKit)
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    public ItemDef SelectedDef
    {
        get
        {
            var s = slots[selected];
            return s.IsEmpty ? null : ItemDB.Get(s.id);
        }
    }

    public void Cycle(int dir)
    {
        selected = ((selected + dir) % SlotCount + SlotCount) % SlotCount;
    }

    /// <summary>How many more of this item fit in the inventory.</summary>
    public int Room(string id)
    {
        var def = ItemDB.Get(id);
        if (def == null) return 0;
        int room = 0;
        foreach (var s in slots)
        {
            if (s.IsEmpty) room += def.maxStack;
            else if (s.id == id) room += def.maxStack - s.count;
        }
        return room;
    }

    /// <summary>Adds items. Returns how many did NOT fit.</summary>
    public int Add(string id, int count)
    {
        var def = ItemDB.Get(id);
        if (def == null || count <= 0) return count;

        foreach (var s in slots)
        {
            if (s.IsEmpty || s.id != id || s.count >= def.maxStack) continue;
            int n = Mathf.Min(def.maxStack - s.count, count);
            s.count += n;
            count -= n;
            if (count == 0) return 0;
        }
        foreach (var s in slots)
        {
            if (!s.IsEmpty) continue;
            int n = Mathf.Min(def.maxStack, count);
            s.id = id;
            s.count = n;
            count -= n;
            if (count == 0) return 0;
        }
        return count;
    }

    public int Count(string id)
    {
        int c = 0;
        foreach (var s in slots) if (!s.IsEmpty && s.id == id) c += s.count;
        return c;
    }

    public bool Remove(string id, int count)
    {
        if (Count(id) < count) return false;
        foreach (var s in slots)
        {
            if (s.IsEmpty || s.id != id) continue;
            int n = Mathf.Min(s.count, count);
            s.count -= n;
            count -= n;
            if (s.count <= 0) { s.id = ""; s.count = 0; }
            if (count == 0) break;
        }
        return true;
    }

    public void RemoveFromSlot(int index, int count)
    {
        var s = slots[index];
        s.count -= count;
        if (s.count <= 0) { s.id = ""; s.count = 0; }
    }

    public bool UseEnergy(int amount)
    {
        if (energy < amount)
        {
            GameUI.Toast("You're too tired. Go to bed!");
            return false;
        }
        energy -= amount;
        return true;
    }

    public void RestoreEnergy(float fractionOfMax)
    {
        energy = Mathf.Min(maxEnergy, energy + Mathf.RoundToInt(maxEnergy * fractionOfMax));
        if (fractionOfMax >= 1f) energy = maxEnergy;
    }
}
