using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Skinned IMGUI pieces (panels, buttons, tabs, ribbon, icons) cut from the
/// "Racing UI Kit" by Ville Seppanen (CC BY 4.0).
/// The images live in Assets/Resources/UIKit/*.bytes (plain PNG bytes, so no import settings are needed).
/// Every getter returns null when an image is missing, so callers can fall back to flat colors.
/// </summary>
public static class UIKit
{
    public const string Credit = "UI art: Racing UI Kit by Ville Seppanen (CC BY 4.0)";

    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    public static Texture2D Tex(string name)
    {
        Texture2D t;
        if (cache.TryGetValue(name, out t)) return t;
        t = null;
        var bytes = Resources.Load<TextAsset>("UIKit/" + name);
        if (bytes != null)
        {
            t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (t.LoadImage(bytes.bytes))
            {
                t.filterMode = FilterMode.Bilinear;
                t.wrapMode = TextureWrapMode.Clamp;
                t.hideFlags = HideFlags.HideAndDontSave;
            }
            else t = null;
        }
        cache[name] = t;
        return t;
    }

    static GUIStyle panelDark, panelCream, tabBlue, ribbon, button, buttonDark;

    static GUIStyle Sliced(string tex, int l, int r, int t, int b)
    {
        var tx = Tex(tex);
        if (tx == null) return null;
        var s = new GUIStyle();
        s.normal.background = tx;
        s.border = new RectOffset(l, r, t, b);
        return s;
    }

    public static GUIStyle PanelDark { get { if (panelDark == null) panelDark = Sliced("panel_dark", 12, 12, 12, 12); return panelDark; } }
    public static GUIStyle PanelCream { get { if (panelCream == null) panelCream = Sliced("panel_cream", 12, 12, 12, 12); return panelCream; } }
    public static GUIStyle TabBlue { get { if (tabBlue == null) tabBlue = Sliced("tab_blue", 12, 12, 10, 2); return tabBlue; } }
    public static GUIStyle Ribbon { get { if (ribbon == null) ribbon = Sliced("ribbon", 60, 60, 0, 0); return ribbon; } }

    /// <summary>Blue kit button (normal / hover / pressed). Null if the images are missing.</summary>
    public static GUIStyle Button(int fontSize)
    {
        if (button == null)
        {
            var n = Tex("btn_blue");
            if (n == null) return null;
            button = new GUIStyle();
            button.normal.background = n;
            button.hover.background = Tex("btn_blue_hover") ?? n;
            button.active.background = Tex("btn_blue_down") ?? n;
            button.focused.background = n;
            button.normal.textColor = Color.white;
            button.hover.textColor = Color.white;
            button.active.textColor = new Color(0.9f, 0.92f, 1f);
            button.focused.textColor = Color.white;
            button.border = new RectOffset(10, 10, 8, 12);
            button.padding = new RectOffset(8, 8, 3, 7);
            button.alignment = TextAnchor.MiddleCenter;
            button.fontStyle = FontStyle.Bold;
        }
        var s = new GUIStyle(button) { fontSize = fontSize };
        return s;
    }

    /// <summary>Dark grey kit button, for secondary actions.</summary>
    public static GUIStyle ButtonDark(int fontSize)
    {
        if (buttonDark == null)
        {
            var b = Button(fontSize);
            var n = Tex("btn_dark");
            if (b == null || n == null) return b;
            buttonDark = new GUIStyle(b);
            buttonDark.normal.background = n;
            buttonDark.focused.background = n;
            buttonDark.hover.background = Tex("btn_blue_hover") ?? n;
        }
        return new GUIStyle(buttonDark) { fontSize = fontSize };
    }

    /// <summary>Draws a 9-sliced style (or a flat fallback color when the image is missing).</summary>
    public static void Draw(Rect r, GUIStyle style, Color fallback)
    {
        if (style == null)
        {
            Color old = GUI.color;
            GUI.color = fallback;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
            return;
        }
        if (Event.current.type == EventType.Repaint) style.Draw(r, false, false, false, false);
    }

    /// <summary>Draws a plain icon keeping its aspect. Returns false when the image is missing.</summary>
    public static bool Icon(Rect r, string name)
    {
        var t = Tex(name);
        if (t == null) return false;
        GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
        return true;
    }
}
