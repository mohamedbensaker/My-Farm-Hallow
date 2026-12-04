using System.Collections.Generic;
using UnityEngine;

/// <summary>Owns the animal pen: buying, spawning, saving.</summary>
public class AnimalManager : MonoBehaviour
{
    public static AnimalManager I { get; private set; }

    public const int MaxChickens = 4;
    public const int MaxCows = 2;
    public const float PenRadius = 1.8f;

    public Vector3 home;
    public bool hasHome;

    readonly List<Animal> animals = new List<Animal>();

    void Awake() { I = this; }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    public static int Price(AnimalKind k) { return k == AnimalKind.Chicken ? 250 : 800; }
    public static int Max(AnimalKind k) { return k == AnimalKind.Chicken ? MaxChickens : MaxCows; }

    public int Count(AnimalKind k)
    {
        int n = 0;
        foreach (var a in animals) if (a != null && a.kind == k) n++;
        return n;
    }

    public bool Buy(AnimalKind k)
    {
        var inv = Inventory.I;
        if (!hasHome) { GameUI.Toast("There's no room for animals here."); return false; }
        if (Count(k) >= Max(k)) { GameUI.Toast("Your pen is full."); return false; }
        if (inv.money < Price(k)) { GameUI.Toast("Not enough gold."); return false; }

        inv.money -= Price(k);
        Spawn(k, false, false);
        SoundManager.Play("coin");
        GameUI.Toast("You bought a " + (k == AnimalKind.Chicken ? "chicken" : "cow") + "!");
        return true;
    }

    public Animal Spawn(AnimalKind k, bool fed, bool ready)
    {
        Vector2 c = Random.insideUnitCircle * PenRadius;
        Vector3 pos = new Vector3(home.x + c.x, home.y, home.z + c.y);
        var a = Animal.Create(k, pos, home, PenRadius);
        a.fed = fed;
        a.ready = ready;
        animals.Add(a);
        return a;
    }

    public List<AnimalSave> Capture()
    {
        var list = new List<AnimalSave>();
        foreach (var a in animals) if (a != null) list.Add(a.Capture());
        return list;
    }

    public void Restore(List<AnimalSave> saved)
    {
        foreach (var a in animals) if (a != null) Destroy(a.gameObject);
        animals.Clear();
        if (saved == null || !hasHome) return;
        foreach (var s in saved) Spawn((AnimalKind)s.kind, s.fed, s.ready);
    }
}
