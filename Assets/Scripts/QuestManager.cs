using System.Collections.Generic;
using UnityEngine;

public enum QuestState { NotStarted, Active, Done }

public class QuestDef
{
    public string id, npc, title, item, prereq, offerLine, doneLine;
    public int count, reward;
}

[System.Serializable]
public class QuestSave
{
    public string id;
    public int state;
}

/// <summary>Delivery quests handed out by villagers.</summary>
public class QuestManager : MonoBehaviour
{
    public static QuestManager I { get; private set; }

    public readonly List<QuestDef> defs = new List<QuestDef>();
    readonly Dictionary<string, QuestState> states = new Dictionary<string, QuestState>();

    void Awake()
    {
        I = this;

        Add("mira_turnips", "mira", "Mira's Stew", "turnip", 3, 120, null,
            "Could you spare 3 turnips? I'm making a stew for the neighbors.",
            "Delicious! Here, take this for your trouble.");
        Add("tom_potatoes", "tom", "Tom's Potatoes", "potato", 4, 250, null,
            "Haven't had a decent potato in years. Bring me 4 and I'll make it worth your while.",
            "Ha! Now THAT is a potato. Here you go, young one.");
        Add("mira_eggs", "mira", "Festival Baking", "egg", 6, 300, "mira_turnips",
            "I'm baking for the harvest festival. Six fresh eggs would be perfect!",
            "Wonderful! The festival cakes will be the talk of the town.");
        Add("tom_tomatoes", "tom", "Summer Salad", "tomato", 5, 320, "tom_potatoes",
            "Nothing beats a ripe tomato in summer. Five of them, if you can.",
            "Juicy! You've got a gift for this.");
        Add("mira_milk", "mira", "Fresh Milk", "milk", 4, 400, "mira_eggs",
            "I'd love some fresh milk for my cheese. Could you bring 4 bottles?",
            "Creamy and fresh. You're a lifesaver!");
        Add("mira_carp", "mira", "Fish Pie", "carp", 3, 350, "mira_milk",
            "I'm dreaming of fish pie. Could you catch me 3 carp from the pond?",
            "Perfect! This pie is going to be amazing.");
        Add("tom_mushrooms", "tom", "Autumn Mushrooms", "mushroom", 5, 500, "tom_tomatoes",
            "Autumn brings the best mushrooms. Forage me 5 and I'll pay well.",
            "Earthy and fresh. You've got sharp eyes!");
        Add("tom_pumpkin", "tom", "The Big Pumpkins", "pumpkin", 2, 900, "tom_tomatoes",
            "In my day I grew pumpkins the size of wagons. Bring me 2 good ones.",
            "Magnificent! You're a better farmer than I ever was.");
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Add(string id, string npc, string title, string item, int count, int reward, string prereq, string offer, string done)
    {
        defs.Add(new QuestDef
        {
            id = id, npc = npc, title = title, item = item, count = count, reward = reward,
            prereq = prereq, offerLine = offer, doneLine = done
        });
    }

    public QuestState State(string id)
    {
        QuestState s;
        return states.TryGetValue(id, out s) ? s : QuestState.NotStarted;
    }

    public void SetState(string id, QuestState s)
    {
        states[id] = s;
    }

    public bool IsAvailable(QuestDef q)
    {
        return State(q.id) == QuestState.NotStarted && (q.prereq == null || State(q.prereq) == QuestState.Done);
    }

    public List<QuestSave> Capture()
    {
        var list = new List<QuestSave>();
        foreach (var kv in states) list.Add(new QuestSave { id = kv.Key, state = (int)kv.Value });
        return list;
    }

    public void Restore(List<QuestSave> saved)
    {
        states.Clear();
        if (saved == null) return;
        foreach (var s in saved) states[s.id] = (QuestState)s.state;
    }
}
