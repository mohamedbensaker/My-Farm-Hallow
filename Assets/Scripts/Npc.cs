using UnityEngine;

[System.Serializable]
public class NpcSave
{
    public string id;
    public int friendship;
    public bool talked;
    public bool gifted;
}

/// <summary>A villager: chats, receives gifts, hands out and collects delivery quests.</summary>
public class Npc : MonoBehaviour, IInteractable
{
    public string npcId = "mira";
    public string npcName = "Mira";
    public int friendship;
    public bool talkedToday;
    public bool giftedToday;

    public string[] strangerLines = { "Hello there!" };
    public string[] friendLines = { "Good to see you!" };
    public string[] closeLines = { "My favorite farmer!" };
    public string[] lovedItems = new string[0];

    public int Hearts { get { return Mathf.Min(10, friendship / 30); } }

    void Start()
    {
        GameClock.OnNewDay += NewDay;
        if (GetComponent<NpcAnimator>() == null) gameObject.AddComponent<NpcAnimator>();
        if (GetComponent<NpcIdle>() == null) gameObject.AddComponent<NpcIdle>();
    }

    void OnDestroy() { GameClock.OnNewDay -= NewDay; }

    void NewDay()
    {
        talkedToday = false;
        giftedToday = false;
    }

    public string Prompt
    {
        get
        {
            if (npcId == "tom" && StarterKit.I != null && StarterKit.I.CanTrade)
                return "E: Give " + StarterKit.ForageNeeded + " " + StarterKit.WantedName + " to " + npcName;
            if (FindTurnIn() != null) return "E: Deliver quest items to " + npcName;
            var sel = Inventory.I.SelectedDef;
            if (CanGift(sel)) return "E: Give " + sel.displayName + " to " + npcName;
            return "E: Talk to " + npcName;
        }
    }

    bool CanGift(ItemDef item)
    {
        if (item == null || giftedToday) return false;
        return item.type == ItemType.Crop || (item.type == ItemType.Misc && item.sellPrice > 0);
    }

    QuestDef FindTurnIn()
    {
        var qm = QuestManager.I;
        foreach (var q in qm.defs)
        {
            if (q.npc == npcId && qm.State(q.id) == QuestState.Active && Inventory.I.Count(q.item) >= q.count) return q;
        }
        return null;
    }

    QuestDef FindOffer()
    {
        var qm = QuestManager.I;
        foreach (var q in qm.defs)
        {
            if (q.npc == npcId && qm.IsAvailable(q)) return q;
        }
        return null;
    }

    QuestDef FindActive()
    {
        var qm = QuestManager.I;
        foreach (var q in qm.defs)
        {
            if (q.npc == npcId && qm.State(q.id) == QuestState.Active) return q;
        }
        return null;
    }

    string RandomLine()
    {
        string[] pool = friendship < 60 ? strangerLines : (friendship < 180 ? friendLines : closeLines);
        return pool[UnityEngine.Random.Range(0, pool.Length)];
    }

    public void Interact(PlayerController player)
    {
        var inv = Inventory.I;
        var qm = QuestManager.I;

        // 0. Old Tom's starter seeds (until the player has traded for them)
        if (npcId == "tom" && StarterKit.I != null && !StarterKit.I.seedsGiven)
        {
            if (!talkedToday) { talkedToday = true; friendship += 10; }
            if (StarterKit.I.TalkToTom(npcName, Hearts)) return;
        }

        // 1. Hand in a finished quest
        var turnIn = FindTurnIn();
        if (turnIn != null)
        {
            inv.Remove(turnIn.item, turnIn.count);
            inv.money += turnIn.reward;
            friendship += 30;
            qm.SetState(turnIn.id, QuestState.Done);
            SoundManager.Play("coin");
            GameUI.Toast("Quest complete: " + turnIn.title + " (+" + turnIn.reward + "g)");
            Dialogue.Say(npcName, Hearts, turnIn.doneLine, "(+" + turnIn.reward + " gold)");
            return;
        }

        // 2. Give a gift
        var sel = inv.SelectedDef;
        if (CanGift(sel))
        {
            inv.RemoveFromSlot(inv.selected, 1);
            giftedToday = true;
            bool loved = System.Array.IndexOf(lovedItems, sel.id) >= 0;
            friendship += loved ? 50 : 20;
            SoundManager.Play("pickup");
            Dialogue.Say(npcName, Hearts, loved
                ? "Oh! " + sel.displayName + "? That's my favorite! Thank you so much!"
                : "A " + sel.displayName + "? How thoughtful, thank you.");
            return;
        }

        // 3. Offer a new quest
        var offer = FindOffer();
        if (offer != null)
        {
            qm.SetState(offer.id, QuestState.Active);
            GameUI.Toast("New quest: " + offer.title);
            Dialogue.Say(npcName, Hearts, offer.offerLine,
                "(Quest: bring " + offer.count + " " + ItemDB.Get(offer.item).displayName + ")");
            return;
        }

        // 4. Chat (with a reminder if a quest is open)
        if (!talkedToday)
        {
            talkedToday = true;
            friendship += 10;
        }

        var active = FindActive();
        if (active != null)
        {
            Dialogue.Say(npcName, Hearts, RandomLine(),
                "I'm still waiting on " + active.count + " " + ItemDB.Get(active.item).displayName + ". No rush!");
        }
        else
        {
            Dialogue.Say(npcName, Hearts, RandomLine());
        }
    }

    public NpcSave Capture()
    {
        return new NpcSave { id = npcId, friendship = friendship, talked = talkedToday, gifted = giftedToday };
    }

    public void Restore(NpcSave s)
    {
        friendship = s.friendship;
        talkedToday = s.talked;
        giftedToday = s.gifted;
    }
}
