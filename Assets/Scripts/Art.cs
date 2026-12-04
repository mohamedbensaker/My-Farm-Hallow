using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loads sprites by name. Lookup order for a path like "Icons/hoe":
///   1. Assets/Resources/Icons/hoe  imported as a Sprite  (your own art)
///   2. Assets/Resources/Icons/hoe  imported as a Texture (your own art, any PNG)
///   3. Assets/Resources/PlaceholderArt/Icons/hoe.bytes   (the generated placeholder)
/// So to replace a placeholder, just drop a PNG with the same name into Resources/Icons or Resources/Crops.
/// </summary>
public static class Art
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // 32px sprites become 0.8 world units tall (a crop fits on a 1x1 tile)
    const float PixelsPerUnit = 40f;

    public static Sprite Load(string path)
    {
        Sprite s;
        if (cache.TryGetValue(path, out s) && s != null) return s;

        s = Resources.Load<Sprite>(path);

        if (s == null)
        {
            var tex = Resources.Load<Texture2D>(path);
            if (tex != null) s = MakeSprite(tex);
        }

        if (s == null)
        {
            var bytes = Resources.Load<TextAsset>("PlaceholderArt/" + path);
            if (bytes != null)
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (tex.LoadImage(bytes.bytes)) s = MakeSprite(tex);
            }
        }

        cache[path] = s;
        return s;
    }

    static Sprite MakeSprite(Texture2D tex)
    {
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;
        var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), PixelsPerUnit);
        sp.hideFlags = HideFlags.HideAndDontSave;
        return sp;
    }
}
