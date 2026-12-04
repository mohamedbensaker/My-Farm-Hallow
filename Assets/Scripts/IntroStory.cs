using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Opening story shown once at the start of a new game: a letter on a black screen, then a short
/// cinematic fly-through of the farm (farmhouse, fields, pen, pond, villagers) with subtitles.
/// E / Space / click advances a line, Esc skips the whole intro. When it ends the tutorial starts.
/// To change the story, edit the lines in BuildShots().
/// </summary>
public class IntroStory : MonoBehaviour
{
    public static IntroStory I { get; private set; }

    /// <summary>True while the intro is on screen (the game is paused and the HUD hidden).</summary>
    public static bool Playing { get; private set; }

    /// <summary>Set by the save system: the intro was already seen in this save.</summary>
    public bool done;

    class Shot
    {
        public string speaker = "";   // "" = narrator
        public string text;
        public bool letter;           // black screen + paper letter instead of a camera shot
        public bool hasCam;
        public Vector3 target;
        public float dist = 12f, height = 6f, yaw0, yaw1, lookUp = 1f;
    }

    readonly List<Shot> shots = new List<Shot>();
    int index;
    float shotStart;
    float textStart;
    bool ending;
    float endStart;
    float titleUntil;

    Camera cam;
    CameraController follow;
    Vector3 camPos0;
    Quaternion camRot0;
    Vector3 lastPos;
    Quaternion lastRot;

    bool decided;
    int readyFrame = -1;

    const float CharsPerSecond = 40f;
    const float FadeTime = 0.8f;
    const float EndBlend = 2.2f;

    void Awake() { I = this; }

    void OnDestroy()
    {
        if (I == this) I = null;
        Playing = false;
    }

    // ------------------------------------------------------------------ start / stop

    void Update()
    {
        // Decide once, shortly after the main menu closes: no save on disk = a brand new game
        if (!decided)
        {
            if (GameUI.MenuOpen) return;
            if (readyFrame < 0) { readyFrame = Time.frameCount + 2; return; }
            if (Time.frameCount < readyFrame) return;
            decided = true;
            bool newGame = SaveSystem.I == null || !SaveSystem.I.HasSave;
            if (newGame && !done) Play();
            return;
        }

        if (!Playing) return;

        if (ending)
        {
            UpdateEnd();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape)) { BeginEnd(); return; }

        var s = shots[index];
        bool press = Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) ||
                     Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0);
        float shown = (Time.unscaledTime - textStart) * CharsPerSecond;
        bool typed = shown >= s.text.Length;

        if (press)
        {
            if (!typed) textStart = -1000f;   // first press finishes the line
            else NextShot();
        }
        else if (typed && Time.unscaledTime - textStart > s.text.Length / CharsPerSecond + Mathf.Max(3.5f, s.text.Length / 18f))
        {
            NextShot();                        // auto-advance after a reading pause
        }
    }

    void LateUpdate()
    {
        if (!Playing || cam == null) return;

        if (ending)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - endStart) / EndBlend));
            cam.transform.position = Vector3.Lerp(lastPos, camPos0, k);
            cam.transform.rotation = Quaternion.Slerp(lastRot, camRot0, k);
            return;
        }

        var s = shots[index];
        if (!s.hasCam) return;
        float dur = Mathf.Max(6f, s.text.Length / CharsPerSecond + Mathf.Max(3.5f, s.text.Length / 18f));
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - shotStart) / dur));
        float yaw = Mathf.Lerp(s.yaw0, s.yaw1, t);
        float d = s.dist * Mathf.Lerp(1.06f, 0.94f, t);
        Vector3 pos = s.target + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, s.height, -d);
        Vector3 look = s.target + Vector3.up * s.lookUp;
        cam.transform.position = pos;
        cam.transform.rotation = Quaternion.LookRotation(look - pos);
        lastPos = pos;
        lastRot = cam.transform.rotation;
    }

    public void Play()
    {
        cam = Camera.main;
        if (cam == null) { Finish(); return; }

        BuildShots();
        if (shots.Count == 0) { Finish(); return; }

        follow = cam.GetComponent<CameraController>();
        if (follow != null) follow.enabled = false;
        camPos0 = cam.transform.position;
        camRot0 = cam.transform.rotation;
        lastPos = camPos0;
        lastRot = camRot0;

        Playing = true;
        ending = false;
        index = -1;
        NextShot();
    }

    void NextShot()
    {
        index++;
        if (index >= shots.Count) { BeginEnd(); return; }
        shotStart = Time.unscaledTime;
        textStart = Time.unscaledTime + (shots[index].hasCam ? 0.4f : 0.6f);
        SoundManager.Play("talk");
    }

    void BeginEnd()
    {
        if (ending) return;
        ending = true;
        endStart = Time.unscaledTime;
        if (index >= shots.Count) index = shots.Count - 1;
        // A letter shot has no camera pose: start the blend from wherever the camera is
        if (cam != null && (index < 0 || !shots[index].hasCam))
        {
            lastPos = cam.transform.position;
            lastRot = cam.transform.rotation;
        }
    }

    void UpdateEnd()
    {
        if (Time.unscaledTime - endStart < EndBlend) return;
        Finish();
    }

    void Finish()
    {
        if (cam != null)
        {
            cam.transform.position = camPos0;
            cam.transform.rotation = camRot0;
        }
        if (follow != null) follow.enabled = true;
        Playing = false;
        ending = false;
        done = true;
        titleUntil = Time.unscaledTime + 3.5f;
        SoundManager.Play("newday");
        if (Tutorial.I != null) Tutorial.I.Begin();
    }

    // ------------------------------------------------------------------ the story

    void BuildShots()
    {
        shots.Clear();

        Vector3 farm = FarmCenter();
        Vector3 house = Pos<Bed>(farm + new Vector3(-10f, 0f, 12f));
        Vector3 pen = AnimalManager.I != null && AnimalManager.I.hasHome ? AnimalManager.I.home : farm + new Vector3(0f, 0f, 8f);
        Vector3 pond = Pos<FishingSpot>(farm + new Vector3(-8f, 0f, 0f));
        Vector3 tom = NpcPos("tom", farm);
        Vector3 mira = NpcPos("mira", farm);

        Letter("The city never slept, and lately, neither did you.\n\nThen one grey morning, a letter arrived.");
        Letter("Dear child,\n\nYour grandmother's farm in Hallow has stood empty since she passed. " +
               "The fields have gone quiet, but the soil still remembers her hands.\n\n" +
               "It's yours now, if you want it. Come home.\n\n                                        - Old Tom");
        Cam("", "So you packed one bag and took the last bus out to Hallow Valley.", farm, 30f, 20f, -40f, 25f, 0f);
        Cam("", "Grandma's farmhouse. A little dusty... but the bed is still soft.", house, 13f, 5f, -25f, 15f, 2f);
        Cam("", "The old fields. Weeds, stones, and a whole lot of potential.", farm, 9f, 6f, 20f, -10f, 0f);
        Cam("", "The animal pen sits empty for now. Maybe one day it will be full of chickens and cows.", pen, 8f, 4.5f, -20f, 20f, 0.5f);
        Cam("", "And the pond, where Grandma used to fish on rainy afternoons.", pond, 9f, 5f, 30f, -5f, 0f);
        Cam("Old Tom", "So you came after all. She'd be proud of you. Her old tools are in the chest by the porch. Come find me once you have them.", tom, 3.2f, 1.7f, -15f, 10f, 1.5f);
        Cam("Mira", "Oh, you must be the new farmer! I'm Mira. If you ever need a hand, come and find me!", mira, 3.2f, 1.7f, 15f, -10f, 1.5f);
        Cam("", "A new life starts today. Time to get your hands dirty.", farm, 14f, 9f, 0f, 0f, 0f);
    }

    void Letter(string text)
    {
        shots.Add(new Shot { text = text, letter = true });
    }

    void Cam(string speaker, string text, Vector3 target, float dist, float height, float yaw0, float yaw1, float lookUp)
    {
        shots.Add(new Shot
        {
            speaker = speaker, text = text, hasCam = true, target = target,
            dist = dist, height = height, yaw0 = yaw0, yaw1 = yaw1, lookUp = lookUp
        });
    }

    static Vector3 FarmCenter()
    {
        var lands = FindObjectsByType<Land>(FindObjectsSortMode.None);
        var player = FindFirstObjectByType<PlayerController>();
        float y = player != null ? player.transform.position.y : 0f;
        if (lands.Length == 0) return player != null ? player.transform.position : Vector3.zero;
        Vector3 sum = Vector3.zero;
        foreach (var l in lands) sum += l.transform.position;
        sum /= lands.Length;
        sum.y = y;
        return sum;
    }

    static Vector3 Pos<T>(Vector3 fallback) where T : Component
    {
        var c = FindFirstObjectByType<T>();
        return c != null ? c.transform.position : fallback;
    }

    static Vector3 NpcPos(string id, Vector3 fallback)
    {
        foreach (var n in FindObjectsByType<Npc>(FindObjectsSortMode.None))
            if (n.npcId == id) return n.transform.position;
        return fallback;
    }

    // ------------------------------------------------------------------ drawing

    GUIStyle text, speaker, letter, hint, big;

    void Styles()
    {
        if (text != null) return;
        text = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.UpperCenter, wordWrap = true };
        text.normal.textColor = Color.white;
        speaker = new GUIStyle(text) { fontSize = 20, fontStyle = FontStyle.Bold };
        speaker.normal.textColor = new Color(1f, 0.82f, 0.35f);
        letter = new GUIStyle(GUI.skin.label) { fontSize = 21, fontStyle = FontStyle.Italic, wordWrap = true, alignment = TextAnchor.UpperLeft };
        letter.normal.textColor = new Color(0.25f, 0.17f, 0.1f);
        hint = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleRight };
        hint.normal.textColor = new Color(1f, 1f, 1f, 0.55f);
        big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        big.normal.textColor = Color.white;
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        bool showTitle = !Playing && Time.unscaledTime < titleUntil && GameClock.I != null && !GameUI.MenuOpen;
        if (!Playing && !showTitle) return;

        Styles();
        GUI.depth = -10;
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;

        if (showTitle) { DrawTitleCard(W); return; }

        float now = Time.unscaledTime;

        if (ending)
        {
            float k = Mathf.Clamp01((now - endStart) / EndBlend);
            float bar = Mathf.Lerp(90f, 0f, k);
            Fill(new Rect(0, 0, W, bar), Color.black);
            Fill(new Rect(0, H - bar, W, bar), Color.black);
            return;
        }

        var sh = shots[index];
        int count = Mathf.Clamp((int)((now - textStart) * CharsPerSecond), 0, sh.text.Length);
        string visible = sh.text.Substring(0, count);

        if (sh.letter)
        {
            Fill(new Rect(0, 0, W, H), Color.black);
            bool paper = sh.text.StartsWith("Dear");
            if (paper)
            {
                Rect pr = new Rect(W / 2f - 330, H / 2f - 210, 660, 400);
                UIKit.Draw(pr, UIKit.PanelCream, new Color(0.93f, 0.89f, 0.8f));
                GUI.Label(new Rect(pr.x + 44, pr.y + 36, pr.width - 88, pr.height - 60), visible, letter);
            }
            else
            {
                GUI.Label(new Rect(W / 2f - 360, H / 2f - 60, 720, 160), visible, text);
            }
        }
        else
        {
            // Cinematic letterbox with subtitles in the bottom bar
            const float bar = 90f;
            Fill(new Rect(0, 0, W, bar), Color.black);
            Fill(new Rect(0, H - bar, W, bar), Color.black);

            float y = H - bar + 10f;
            if (sh.speaker != "")
            {
                GUI.Label(new Rect(0, y - 4, W, 26), sh.speaker, speaker);
                y += 22f;
            }
            GUI.Label(new Rect(W / 2f - 420, y, 840, bar - 20), visible, text);

            // Fade in from black at the start of each shot
            float a = 1f - Mathf.Clamp01((now - shotStart) / FadeTime);
            if (a > 0f) Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, a));
        }

        GUI.Label(new Rect(W - 330, 8, 320, 22), "E / click: next      Esc: skip", hint);
    }

    void DrawTitleCard(float W)
    {
        float left = titleUntil - Time.unscaledTime;
        float a = Mathf.Clamp01(left / 0.8f) * Mathf.Clamp01((3.5f - left) / 0.5f);
        Color old = GUI.color;
        GUI.color = new Color(1, 1, 1, a);
        Rect r = new Rect(W / 2f - 260, 170, 520, 92);
        UIKit.Draw(r, UIKit.Ribbon, new Color(0.2f, 0.18f, 0.28f, 0.85f));
        var c = GameClock.I;
        GUI.Label(new Rect(r.x, r.y + 8, r.width, 50), GameClock.SeasonNames[c.Season] + " " + c.DayOfSeason + "  -  Year " + c.Year, big);
        GUI.color = old;
    }
}
