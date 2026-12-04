using UnityEngine;

/// <summary>Drop a stack of items in; the money arrives the next morning.</summary>
public class ShipBin : MonoBehaviour, IInteractable
{
    public static ShipBin I { get; private set; }

    public int pending;

    public string Prompt { get { return "E: Ship selected item stack"; } }

    void Awake() { I = this; }

    void Start()
    {
        GameClock.OnNewDay += Pay;
    }

    void OnDestroy()
    {
        GameClock.OnNewDay -= Pay;
        if (I == this) I = null;
    }

    public void Interact(PlayerController player)
    {
        var inv = Inventory.I;
        var def = inv.SelectedDef;
        if (def == null || def.sellPrice <= 0)
        {
            GameUI.Toast("Select something sellable (crops) first.");
            return;
        }

        int n = inv.slots[inv.selected].count;
        int value = n * def.sellPrice;
        pending += value;
        inv.RemoveFromSlot(inv.selected, n);
        if (player != null)
        {
            player.Face(transform.position);
            player.PlayAction("Carry", 1.1f);
        }
        SoundManager.Play("pickup");
        GameUI.Toast("Shipped " + n + " " + def.displayName + " (+" + value + "g tomorrow)");
    }

    void Pay()
    {
        if (pending <= 0) return;
        Inventory.I.money += pending;
        GameUI.Toast("Shipping bin: +" + pending + "g");
        SoundManager.Play("coin");
        pending = 0;
    }
}
