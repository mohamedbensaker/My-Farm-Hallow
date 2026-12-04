using System.Collections.Generic;
using UnityEngine;

/// <summary>Small built-in pixel icons for shop entries that are not inventory items (animals, upgrades, coin).</summary>
public static class ShopIcons
{
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    static readonly string[] Hen =
    {
        "................",
        ".......RR.......",
        "......RRRR......",
        "......WWWW......",
        "......WKWWYY....",
        "......WWWWYY....",
        ".......WWRR.....",
        ".....WWWWWW.....",
        "...WWWWWWWWW....",
        "..WWWWWWWWWWW...",
        "..WWWWWWWWWWW...",
        "..WWWWggWWWWW...",
        "...WWWWggWWW....",
        "....WWWWWWW.....",
        ".....YY..YY.....",
        ".....Y...Y......",
    };

    static readonly string[] Cow =
    {
        "................",
        ".HH..........HH.",
        ".HWW........WWH.",
        "..WWWWWWWWWWWW..",
        "..WWBBWWWWWWWW..",
        "..WBBWKWWWKWWW..",
        "..WWWWWWWWWWWW..",
        "...WWWWWWWWWW...",
        "...PPPPPPPPPP...",
        "..PPPPPPPPPPPP..",
        "..PPNPPPPPPNPP..",
        "..PPPPPPPPPPPP..",
        "...PPPPPPPPPP...",
        "................",
        "................",
        "................",
    };

    static readonly string[] Boost =
    {
        "................",
        ".......GG.......",
        "......GGG.......",
        ".....GGG........",
        "....GGGG........",
        "...GGGGGGGG.....",
        ".....GGGGG......",
        "......GGG.......",
        ".....GGG........",
        "....GG..........",
        "...G............",
        "................",
        "................",
        "................",
        "................",
        "................",
    };

    static Color Col(char c)
    {
        switch (c)
        {
            case 'W': return new Color(0.97f, 0.96f, 0.92f);
            case 'g': return new Color(0.78f, 0.76f, 0.72f);
            case 'K': return new Color(0.1f, 0.08f, 0.08f);
            case 'B': return new Color(0.22f, 0.2f, 0.2f);
            case 'R': return new Color(0.86f, 0.16f, 0.16f);
            case 'Y': return new Color(0.98f, 0.7f, 0.15f);
            case 'P': return new Color(0.96f, 0.67f, 0.67f);
            case 'N': return new Color(0.5f, 0.25f, 0.3f);
            case 'H': return new Color(0.92f, 0.86f, 0.6f);
            case 'G': return new Color(0.4f, 0.9f, 0.45f);
            default: return new Color(0, 0, 0, 0);
        }
    }

    public static Texture2D Get(string key)
    {
        Texture2D t;
        if (cache.TryGetValue(key, out t) && t != null) return t;

        t = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        t.wrapMode = TextureWrapMode.Clamp;
        t.hideFlags = HideFlags.HideAndDontSave;

        if (key == "coin")
        {
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(8f, 8f));
                    Color c = new Color(0, 0, 0, 0);
                    if (d < 7.5f) c = d > 5.8f ? new Color(0.8f, 0.55f, 0.1f) : new Color(1f, 0.85f, 0.2f);
                    if (d < 2.6f && d > 1.2f) c = new Color(0.8f, 0.55f, 0.1f);
                    t.SetPixel(x, y, c);
                }
        }
        else
        {
            string[] rows = key == "hen" ? Hen : (key == "cow" ? Cow : (key == "boost" ? Boost : null));
            if (rows == null) return null;
            for (int y = 0; y < 16; y++)
            {
                string r = rows[y].PadRight(16, '.');
                for (int x = 0; x < 16; x++) t.SetPixel(x, 15 - y, Col(r[x]));
            }
        }
        t.Apply();
        cache[key] = t;
        return t;
    }
}
