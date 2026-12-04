using System.Collections.Generic;
using UnityEngine;

public enum ItemType { Tool, Seed, Crop, Misc }

/// <summary>
/// Static definition of an item. To give an item an icon, import a sprite and put it at
/// Assets/Resources/Icons/&lt;item id&gt;.png (Texture Type = Sprite). Example: Icons/hoe, Icons/seed_turnip, Icons/turnip
/// </summary>
public class ItemDef
{
    public string id;
    public string displayName;
    public ItemType type;
    public int buyPrice;    // 0 = not sold in the shop
    public int sellPrice;   // 0 = cannot be shipped
    public string cropId;   // seeds only
    public Color color = Color.white;
    public int maxStack = 99;

    Sprite icon;
    bool iconLoaded, iconFound;

    public Sprite Icon
    {
        get
        {
            if (!iconLoaded || (iconFound && icon == null))
            {
                icon = Art.Load("Icons/" + id);
                iconLoaded = true;
                iconFound = icon != null;
            }
            return icon;
        }
    }
}

/// <summary>
/// Static definition of a crop. Crop stage sprites go at Assets/Resources/Crops/&lt;cropId&gt;_0 .. _3
/// (0-2 = growing, 3 = ripe). Without sprites, simple colored shapes are used.
/// </summary>
public class CropDef
{
    public string id, displayName, seedId, produceId;
    public int growDays;     // days of watering needed
    public int regrowDays;   // 0 = single harvest, otherwise days until next harvest
    public int seasonMask;   // bit 0 spring, 1 summer, 2 autumn, 3 winter
    public Color color;

    public bool GrowsIn(int season) { return (seasonMask & (1 << season)) != 0; }

    public int StageFor(int growth)
    {
        if (growth >= growDays) return 3;
        return Mathf.Min(2, growth * 3 / Mathf.Max(1, growDays));
    }

    public string SeasonText()
    {
        string s = "";
        for (int i = 0; i < 4; i++)
        {
            if (GrowsIn(i)) s += (s.Length > 0 ? "/" : "") + GameClock.SeasonNames[i];
        }
        return s;
    }
}

public static class ItemDB
{
    public const int Spring = 1, Summer = 2, Autumn = 4, Winter = 8;

    static readonly Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();
    static readonly Dictionary<string, CropDef> crops = new Dictionary<string, CropDef>();
    public static readonly List<ItemDef> ShopList = new List<ItemDef>();

    static ItemDB()
    {
        items["hoe"] = new ItemDef { id = "hoe", displayName = "Hoe", type = ItemType.Tool, maxStack = 1, color = new Color(0.6f, 0.45f, 0.3f) };
        items["can"] = new ItemDef { id = "can", displayName = "Watering Can", type = ItemType.Tool, maxStack = 1, color = new Color(0.3f, 0.55f, 0.9f) };

        AddCrop("turnip", "Turnip", 4, 0, Spring, 20, 45, new Color(0.92f, 0.85f, 0.95f));
        AddCrop("potato", "Potato", 6, 0, Spring, 40, 90, new Color(0.72f, 0.55f, 0.3f));
        AddCrop("strawberry", "Strawberry", 8, 4, Spring, 100, 70, new Color(0.9f, 0.15f, 0.25f));
        AddCrop("tomato", "Tomato", 8, 3, Summer, 50, 60, new Color(0.9f, 0.2f, 0.1f));
        AddCrop("corn", "Corn", 10, 4, Summer | Autumn, 150, 70, new Color(0.95f, 0.85f, 0.2f));
        AddCrop("pumpkin", "Pumpkin", 12, 0, Autumn, 100, 320, new Color(0.95f, 0.5f, 0.1f));
        AddCrop("eggplant", "Eggplant", 5, 5, Autumn, 20, 60, new Color(0.45f, 0.15f, 0.55f));

        // Animal supplies and products (icons: Resources/Icons/feed, egg, milk)
        var feed = new ItemDef { id = "feed", displayName = "Animal Feed", type = ItemType.Misc, buyPrice = 10, color = new Color(0.85f, 0.75f, 0.35f) };
        items[feed.id] = feed;
        ShopList.Add(feed);
        items["egg"] = new ItemDef { id = "egg", displayName = "Egg", type = ItemType.Misc, sellPrice = 35, color = new Color(0.97f, 0.93f, 0.85f) };
        items["milk"] = new ItemDef { id = "milk", displayName = "Milk", type = ItemType.Misc, sellPrice = 75, color = new Color(0.95f, 0.95f, 1f) };

        // Foraged goods, one per season
        AddMisc("daffodil", "Daffodil", 30, new Color(1f, 0.9f, 0.2f));
        AddMisc("berries", "Wild Berries", 40, new Color(0.35f, 0.2f, 0.7f));
        AddMisc("mushroom", "Mushroom", 60, new Color(0.6f, 0.4f, 0.25f));
        AddMisc("snowroot", "Snow Root", 70, new Color(0.9f, 0.95f, 1f));

        // Fish
        AddMisc("carp", "Carp", 60, new Color(0.8f, 0.55f, 0.2f));
        AddMisc("bass", "Bass", 100, new Color(0.3f, 0.5f, 0.35f));
        AddMisc("trout", "Trout", 80, new Color(0.6f, 0.5f, 0.6f));
        AddMisc("sunfish", "Sunfish", 50, new Color(1f, 0.7f, 0.2f));
        AddMisc("catfish", "Catfish", 150, new Color(0.35f, 0.35f, 0.4f));
    }

    static void AddMisc(string id, string name, int sell, Color c)
    {
        items[id] = new ItemDef { id = id, displayName = name, type = ItemType.Misc, sellPrice = sell, color = c };
    }

    static void AddCrop(string id, string name, int grow, int regrow, int mask, int seedPrice, int sellPrice, Color c)
    {
        var seed = new ItemDef
        {
            id = "seed_" + id, displayName = name + " Seeds", type = ItemType.Seed,
            buyPrice = seedPrice, cropId = id, color = Color.Lerp(c, new Color(0.4f, 0.3f, 0.2f), 0.5f)
        };
        var produce = new ItemDef { id = id, displayName = name, type = ItemType.Crop, sellPrice = sellPrice, color = c };
        items[seed.id] = seed;
        items[produce.id] = produce;
        crops[id] = new CropDef
        {
            id = id, displayName = name, seedId = seed.id, produceId = id,
            growDays = grow, regrowDays = regrow, seasonMask = mask, color = c
        };
        ShopList.Add(seed);
    }

    public static ItemDef Get(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        ItemDef d;
        items.TryGetValue(id, out d);
        return d;
    }

    public static CropDef Crop(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        CropDef d;
        crops.TryGetValue(id, out d);
        return d;
    }
}
