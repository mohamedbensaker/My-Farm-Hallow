using System.Collections.Generic;
using UnityEngine;

/// <summary>Simple one-at-a-time dialogue box state. GameUI draws it; E / Space / click advances.</summary>
public static class Dialogue
{
    public static bool Active;
    public static string Speaker = "";
    public static string Current = "";
    public static int Hearts = -1;   // -1 = don't show friendship

    // Frame in which the dialogue last closed (so the key press that closed it isn't reused as "interact")
    public static int ClosedFrame = -1;

    static Queue<string> lines = new Queue<string>();
    static int openedFrame = -1;
    static float startTime;
    const float CharsPerSecond = 38f;

    /// <summary>How many characters of the current line are revealed (typewriter effect).</summary>
    public static int ShownCount
    {
        get
        {
            if (string.IsNullOrEmpty(Current)) return 0;
            return Mathf.Min(Current.Length, (int)((Time.unscaledTime - startTime) * CharsPerSecond));
        }
    }
    public static string Visible { get { return string.IsNullOrEmpty(Current) ? "" : Current.Substring(0, ShownCount); } }
    public static bool Typing { get { return Active && !string.IsNullOrEmpty(Current) && ShownCount < Current.Length; } }

    public static void Say(string speaker, int hearts, params string[] text)
    {
        lines = new Queue<string>(text);
        Speaker = speaker;
        Hearts = hearts;
        Active = true;
        openedFrame = Time.frameCount;
        SoundManager.Play("talk");
        Next();
    }

    public static void Advance()
    {
        // Ignore the same key press that opened the dialogue
        if (Time.frameCount == openedFrame) return;
        if (Typing) { startTime = -100000f; return; }   // first press finishes the line
        Next();
    }

    public static void Close()
    {
        lines.Clear();
        Active = false;
        Current = "";
        ClosedFrame = Time.frameCount;
    }

    static void Next()
    {
        if (lines.Count > 0)
        {
            Current = lines.Dequeue();
            startTime = Time.unscaledTime;
        }
        else
        {
            Active = false;
            Current = "";
            ClosedFrame = Time.frameCount;
        }
    }
}
