using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Placeholder UI drawn with IMGUI (no assets needed): status panel, hotbar, prompts, toasts, shop, pause menu.
/// Swap for your own uGUI/UI Toolkit screens when you have art.
/// </summary>
public class GameUI : MonoBehaviour
{
    public static GameUI I { get; private set; }

    public static bool ShopOpen;
    public static bool PauseOpen;
    public static bool MenuOpen = true;
    // Set before reloading the scene so the main menu is skipped the next time
    public static bool skipMenu;
    float eraseArmedUntil = -1f; // "New game" needs a second click within a few seconds
    public static bool Blocking { get { return ShopOpen || PauseOpen || MenuOpen || Dialogue.Active || FishingSpot.Busy || IntroStory.Playing; } }

    class ToastMsg
    {
        public string text;
        public float until;
    }

    static readonly List<ToastMsg> toasts = new List<ToastMsg>();

    public static void Toast(string text)
    {
        toasts.Add(new ToastMsg { text = text, until = Time.unscaledTime + 4f });
        if (toasts.Count > 5) toasts.RemoveAt(0);
    }

    PlayerController player;
    bool showHelp = true;
    Vector2 shopScroll;

    bool stylesReady;
    GUIStyle label, labelBold, small, button, title;

    void Awake()
    {
        I = this;
        MenuOpen = !skipMenu;
        skipMenu = false;
    }

    void OnDestroy()
    {
        if (I == this) I = null;
        ShopOpen = false;
        PauseOpen = false;
        Dialogue.Close();
        toasts.Clear();
    }

    void Start()
    {
        player = FindFirstObjectByType<PlayerController>();
    }

    public void OpenShop()
    {
        ShopOpen = true;
    }

    void Update()
    {
        if (Dialogue.Active)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) Dialogue.Close();
            else if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetMouseButtonDown(0))
            {
                Dialogue.Advance();
            }
        }
        else if (Input.GetKeyDown(KeyCode.Escape) && !MenuOpen && !IntroStory.Playing)
        {
            if (FishingSpot.Busy) FishingSpot.Cancel();
            else if (ShopOpen) ShopOpen = false;
            else PauseOpen = !PauseOpen;
        }

        if (!Blocking)
        {
            if (Input.GetKeyDown(KeyCode.H)) showHelp = !showHelp;
            if (Input.GetKeyDown(KeyCode.F5) && SaveSystem.I != null) SaveSystem.I.Save();
        }

        for (int i = toasts.Count - 1; i >= 0; i--)
        {
            if (Time.unscaledTime > toasts[i].until) toasts.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------------- drawing helpers

    void EnsureStyles()
    {
        if (stylesReady) return;
        stylesReady = true;

        label = new GUIStyle(GUI.skin.label) { fontSize = 16 };
        label.normal.textColor = Color.white;

        labelBold = new GUIStyle(label) { fontStyle = FontStyle.Bold };

        small = new GUIStyle(label) { fontSize = 11, alignment = TextAnchor.MiddleCenter, wordWrap = true };

        title = new GUIStyle(label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

        // Blue buttons from the UI kit (falls back to the default skin if the images are missing)
        button = UIKit.Button(16) ?? new GUIStyle(GUI.skin.button) { fontSize = 16 };
    }

    static void Fill(Rect r, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    static void DrawIcon(Rect r, ItemDef def)
    {
        var sp = def.Icon;
        if (sp != null)
        {
            Rect tr = sp.textureRect;
            var tex = sp.texture;
            GUI.DrawTextureWithTexCoords(r, tex, new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height));
        }
        else
        {
            Fill(new Rect(r.x + 4, r.y + 4, r.width - 8, r.height - 8), def.color);
        }
    }

    void OnGUI()
    {
        if (Inventory.I == null || GameClock.I == null) return;
        EnsureStyles();

        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
        float W = Screen.width / s;
        float H = Screen.height / s;

        if (IntroStory.Playing) return;   // the intro draws the whole screen

        if (GameClock.I.raining && !MenuOpen) DrawRain(W, H);
        DrawStatus();
        DrawQuests();
        DrawFishing(W, H);
        DrawHotbar(W, H);
        DrawToasts(W);
        bool tutorialOn = Tutorial.I != null && Tutorial.I.active;
        if (showHelp && !Blocking && !tutorialOn) DrawHelp(W);
        if (ShopOpen) DrawShop(W, H);
        if (Dialogue.Active) DrawDialogue(W, H);
        if (PauseOpen) DrawPause(W, H);
        if (MenuOpen) DrawMainMenu(W, H);
    }

    // ---------------------------------------------------------------- Quests, dialogue, main menu

    void DrawRain(float W, float H)
    {
        Fill(new Rect(0, 0, W, H), new Color(0.15f, 0.2f, 0.3f, 0.2f));
        Color streak = new Color(0.8f, 0.9f, 1f, 0.35f);
        for (int i = 0; i < 140; i++)
        {
            float x = (i * 97.3f) % W;
            float y = ((i * 53.7f) + Time.time * 650f) % (H + 40f) - 20f;
            Fill(new Rect(x, y, 1.5f, 16f), streak);
        }
    }

    void DrawFishing(float W, float H)
    {
        if (!FishingSpot.Busy) return;
        bool bite = FishingSpot.Current == FishingSpot.State.Bite;
        Rect r = new Rect(W / 2f - 160, H / 2f - 120, 320, 50);
        Fill(r, bite ? new Color(0.9f, 0.3f, 0.1f, 0.9f) : new Color(0, 0, 0, 0.6f));
        GUI.Label(r, bite ? "BITE!  Press E!" : "Waiting for a bite...  (Esc to cancel)",
            new GUIStyle(labelBold) { fontSize = bite ? 26 : 16, alignment = TextAnchor.MiddleCenter });
    }

    void DrawQuests()
    {
        var qm = QuestManager.I;
        if (qm == null) return;

        var lines = new List<string>();
        foreach (var q in qm.defs)
        {
            if (qm.State(q.id) != QuestState.Active) continue;
            int have = Mathf.Min(Inventory.I.Count(q.item), q.count);
            lines.Add(q.title + ": " + have + "/" + q.count + " " + ItemDB.Get(q.item).displayName);
        }
        if (lines.Count == 0) return;

        Rect box = new Rect(10, 130, 260, 28 + lines.Count * 22);
        Fill(box, new Color(0, 0, 0, 0.55f));
        GUI.Label(new Rect(20, 132, 240, 24), "Quests", labelBold);
        for (int i = 0; i < lines.Count; i++)
        {
            GUI.Label(new Rect(20, 156 + i * 22, 245, 22), lines[i], new GUIStyle(label) { fontSize = 13 });
        }
    }

    void DrawDialogue(float W, float H)
    {
        Rect box = new Rect(W / 2f - 380, H - 250, 760, 150);
        UIKit.Draw(box, UIKit.PanelDark, new Color(0.1f, 0.08f, 0.07f, 0.95f));
        if (!string.IsNullOrEmpty(Dialogue.Speaker))
        {
            Rect tab = new Rect(box.x + 16, box.y - 32, 200, 34);
            UIKit.Draw(tab, UIKit.TabBlue, new Color(0.3f, 0.4f, 0.8f, 0.95f));
            GUI.Label(new Rect(tab.x + 14, tab.y + 2, tab.width - 20, tab.height - 2), Dialogue.Speaker, new GUIStyle(labelBold) { fontSize = 18 });
        }

        if (Dialogue.Hearts >= 0)
        {
            GUI.Label(new Rect(box.xMax - 250, box.y + 10, 230, 24), "Friendship " + Dialogue.Hearts + "/10",
                new GUIStyle(label) { fontSize = 13, alignment = TextAnchor.MiddleRight });
        }

        GUI.Label(new Rect(box.x + 18, box.y + 42, box.width - 36, 80), Dialogue.Visible, new GUIStyle(label) { fontSize = 18, wordWrap = true });
        GUI.Label(new Rect(box.xMax - 250, box.yMax - 28, 235, 22), "E / click to continue",
            new GUIStyle(label) { fontSize = 12, alignment = TextAnchor.MiddleRight });
    }

    void DrawMainMenu(float W, float H)
    {
        Fill(new Rect(0, 0, W, H), new Color(0.12f, 0.2f, 0.1f, 0.96f));
        UIKit.Draw(new Rect(W / 2f - 330, H / 2f - 230, 660, 110), UIKit.Ribbon, new Color(0, 0, 0, 0));
        GUI.Label(new Rect(0, H / 2f - 222, W, 60), "My Farm Hallow", new GUIStyle(title) { fontSize = 48 });
        GUI.Label(new Rect(0, H / 2f - 150, W, 30), "A cozy farming game", new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });

        bool hasSave = SaveSystem.I != null && SaveSystem.I.HasSave;
        float bw = 260, bx = W / 2f - bw / 2f, y = H / 2f - 80;

        if (GUI.Button(new Rect(bx, y, bw, 44), hasSave ? "Continue" : "Play", button)) MenuOpen = false;
        y += 56;

        if (hasSave)
        {
            bool armed = Time.unscaledTime < eraseArmedUntil;
            if (GUI.Button(new Rect(bx, y, bw, 44), armed ? "Click again to erase save" : "New game (erase save)", button))
            {
                if (!armed) { eraseArmedUntil = Time.unscaledTime + 4f; return; }
                eraseArmedUntil = -1f;
                SaveSystem.I.DeleteSave();
                skipMenu = true;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            y += 56;
        }

        if (!hasSave && SaveSystem.I != null && SaveSystem.I.HasBackup)
        {
            if (GUI.Button(new Rect(bx, y, bw, 44), "Restore erased save", button))
            {
                SaveSystem.I.RestoreBackup();
                skipMenu = true;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            y += 56;
        }

        if (GUI.Button(new Rect(bx, y, bw, 44), "Quit", button)) QuitGame();

        GUI.Label(new Rect(0, H - 52, W, 24), "WASD move  |  E interact  |  Click use tool  |  Esc menu",
            new GUIStyle(label) { fontSize = 13, alignment = TextAnchor.MiddleCenter });
        GUI.Label(new Rect(0, H - 28, W, 20), UIKit.Credit,
            new GUIStyle(label) { fontSize = 11, alignment = TextAnchor.MiddleCenter, normal = { textColor = new Color(1, 1, 1, 0.45f) } });
    }

    static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ---------------------------------------------------------------- HUD

    void DrawStatus()
    {
        var clock = GameClock.I;
        var inv = Inventory.I;

        Rect box = new Rect(10, 10, 260, 112);
        Fill(box, new Color(0, 0, 0, 0.55f));

        string weather = clock.raining ? "Rain" : (clock.Season == 3 ? "Cold" : "Clear");
        GUI.Label(new Rect(20, 14, 240, 26), GameClock.SeasonNames[clock.Season] + " " + clock.DayOfSeason + ", Year " + clock.Year, labelBold);
        GUI.Label(new Rect(20, 38, 240, 26), clock.TimeString() + "   " + weather, label);
        GUI.Label(new Rect(20, 62, 240, 26), "Gold: " + inv.money, label);

        Fill(new Rect(20, 94, 240, 14), new Color(0.2f, 0.2f, 0.2f, 0.9f));
        float e = Mathf.Clamp01(inv.energy / (float)inv.maxEnergy);
        Fill(new Rect(20, 94, 240 * e, 14), Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.3f, 0.85f, 0.3f), e));
        GUI.Label(new Rect(22, 89, 240, 22), "Energy " + inv.energy, small);
    }

    void DrawHotbar(float W, float H)
    {
        var inv = Inventory.I;
        const float size = 56f, gap = 6f;
        float total = Inventory.SlotCount * (size + gap) - gap;
        float x0 = (W - total) / 2f;
        float y = H - size - 14f;

        // Selected item name + contextual prompt
        var sel = inv.SelectedDef;
        if (sel != null)
        {
            GUI.Label(new Rect(0, y - 28, W, 24), sel.displayName, new GUIStyle(labelBold) { alignment = TextAnchor.MiddleCenter });
        }

        string prompt = null;
        if (!Blocking && player != null && player.Interaction != null && player.Interaction.Nearby != null)
        {
            prompt = player.Interaction.Nearby.Prompt;
        }
        if (prompt != null)
        {
            Rect pr = new Rect(W / 2f - 190, y - 62, 380, 30);
            Fill(pr, new Color(0, 0, 0, 0.6f));
            GUI.Label(pr, prompt, new GUIStyle(label) { alignment = TextAnchor.MiddleCenter });
        }

        for (int i = 0; i < Inventory.SlotCount; i++)
        {
            Rect r = new Rect(x0 + i * (size + gap), y, size, size);
            bool isSel = i == inv.selected;
            Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), isSel ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(0, 0, 0, 0.35f));
            Fill(r, new Color(0.12f, 0.12f, 0.15f, 0.9f));

            var stack = inv.slots[i];
            if (!stack.IsEmpty)
            {
                var def = ItemDB.Get(stack.id);
                if (def != null)
                {
                    DrawIcon(new Rect(r.x + 8, r.y + 2, r.width - 16, r.width - 16), def);
                    GUI.Label(new Rect(r.x, r.yMax - 28, r.width, 28), def.displayName, small);
                    if (stack.count > 1)
                    {
                        GUI.Label(new Rect(r.x, r.y, r.width - 3, 18), stack.count.ToString(), new GUIStyle(small) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Bold });
                    }
                }
            }
            string key = i < 9 ? (i + 1).ToString() : (i == 9 ? "0" : (i == 10 ? "-" : "="));
            GUI.Label(new Rect(r.x + 3, r.y, 20, 16), key, new GUIStyle(small) { alignment = TextAnchor.UpperLeft, normal = { textColor = new Color(1, 1, 1, 0.6f) } });
        }
    }

    void DrawToasts(float W)
    {
        float y = 20f;
        foreach (var t in toasts)
        {
            float a = Mathf.Clamp01(t.until - Time.unscaledTime);
            Rect r = new Rect(W / 2f - 220, y, 440, 28);
            Fill(r, new Color(0, 0, 0, 0.6f * a));
            var st = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            st.normal.textColor = new Color(1, 1, 1, a);
            GUI.Label(r, t.text, st);
            y += 32f;
        }
    }

    void DrawHelp(float W)
    {
        Rect r = new Rect(W - 330, 10, 320, 190);
        Fill(r, new Color(0, 0, 0, 0.55f));
        string txt =
            "WASD  move      Shift  run\n" +
            "1-9, 0, -, =  or  mouse wheel:  hotbar\n" +
            "Left click / Ctrl:  use tool, plant, harvest\n" +
            "E:  shop, bin, bed, villagers, animals,\n" +
            "     pond (fish), pick up forage\n" +
            "F5:  save      Esc:  menu      H:  hide help\n\n" +
            "Hoe the soil, water it, plant seeds,\n" +
            "water daily, harvest, ship, sleep.";
        GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 12), txt, new GUIStyle(label) { fontSize = 13 });
    }

    // ---------------------------------------------------------------- Shop

    void DrawShop(float W, float H)
    {
        var inv = Inventory.I;
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.55f));

        Rect win = new Rect(W / 2f - 320, H / 2f - 260, 640, 520);
        Fill(new Rect(win.x - 3, win.y - 3, win.width + 6, win.height + 6), new Color(0.55f, 0.38f, 0.2f, 1f));
        Fill(win, new Color(0.17f, 0.13f, 0.1f, 0.98f));
        Fill(new Rect(win.x, win.y, win.width, 54), new Color(0.3f, 0.2f, 0.12f, 1f));
        GUI.Label(new Rect(win.x, win.y + 8, win.width, 34), "General Store", title);

        var coin = ShopIcons.Get("coin");
        if (coin != null) GUI.DrawTexture(new Rect(win.x + 20, win.y + 64, 22, 22), coin);
        var goldStyle = new GUIStyle(labelBold);
        goldStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
        GUI.Label(new Rect(win.x + 48, win.y + 62, 300, 26), inv.money + " gold", goldStyle);

        var small = new GUIStyle(label) { fontSize = 12 };
        var good = new GUIStyle(labelBold);
        good.normal.textColor = new Color(0.55f, 0.92f, 0.5f);
        var bad = new GUIStyle(labelBold);
        bad.normal.textColor = new Color(0.95f, 0.45f, 0.4f);
        var head = new GUIStyle(labelBold);
        head.normal.textColor = new Color(0.9f, 0.75f, 0.5f);

        const float rowH = 54f;
        const float headH = 28f;
        int seedCount = 0, supplyCount = 0;
        foreach (var d in ItemDB.ShopList) { if (d.type == ItemType.Seed) seedCount++; else supplyCount++; }

        Rect view = new Rect(win.x + 10, win.y + 94, win.width - 20, win.height - 156);
        Rect content = new Rect(0, 0, view.width - 22, (seedCount + supplyCount + 3) * rowH + 4 * headH);
        shopScroll = GUI.BeginScrollView(view, shopScroll, content);
        float w = content.width;
        float y = 0f;

        // ---- Seeds and supplies
        for (int pass = 0; pass < 2; pass++)
        {
            bool seeds = pass == 0;
            if ((seeds ? seedCount : supplyCount) == 0) continue;
            GUI.Label(new Rect(4, y, w, headH), seeds ? "SEEDS" : "SUPPLIES", head);
            Fill(new Rect(4, y + headH - 4, w - 8, 1), new Color(1, 1, 1, 0.18f));
            y += headH;

            for (int i = 0; i < ItemDB.ShopList.Count; i++)
            {
                var def = ItemDB.ShopList[i];
                if ((def.type == ItemType.Seed) != seeds) continue;
                var crop = ItemDB.Crop(def.cropId);
                Rect row = new Rect(0, y, w, rowH - 4);
                Fill(row, new Color(1, 1, 1, 0.07f));
                Fill(new Rect(row.x + 5, row.y + 5, 44, 44), new Color(0, 0, 0, 0.35f));
                DrawIcon(new Rect(row.x + 7, row.y + 7, 40, 40), def);

                int have = inv.Count(def.id);
                GUI.Label(new Rect(row.x + 56, row.y + 2, 260, 24), def.displayName + (have > 0 ? "   (have " + have + ")" : ""), labelBold);
                string desc = crop == null
                    ? "Feeds one animal for a day"
                    : crop.SeasonText() + "  -  " + crop.growDays + " days  -  sells " + ItemDB.Get(crop.produceId).sellPrice + "g";
                GUI.Label(new Rect(row.x + 56, row.y + 25, 300, 22), desc, small);

                bool can1 = inv.money >= def.buyPrice;
                GUI.Label(new Rect(row.xMax - 255, row.y + 12, 80, 28), def.buyPrice + "g", can1 ? good : bad);
                GUI.enabled = can1 && inv.Room(def.id) >= 1;
                if (GUI.Button(new Rect(row.xMax - 170, row.y + 9, 76, 32), "Buy 1", button)) Buy(def, 1);
                GUI.enabled = inv.money >= def.buyPrice * 5 && inv.Room(def.id) >= 5;
                if (GUI.Button(new Rect(row.xMax - 88, row.y + 9, 76, 32), "Buy 5", button)) Buy(def, 5);
                GUI.enabled = true;
                y += rowH;
            }
        }

        // ---- Animals
        GUI.Label(new Rect(4, y, w, headH), "ANIMALS", head);
        Fill(new Rect(4, y + headH - 4, w - 8, 1), new Color(1, 1, 1, 0.18f));
        y += headH;
        var am = AnimalManager.I;
        for (int k = 0; k < 2; k++)
        {
            var kind = k == 0 ? AnimalKind.Chicken : AnimalKind.Cow;
            Rect row = new Rect(0, y, w, rowH - 4);
            Fill(row, new Color(1, 1, 1, 0.07f));
            Fill(new Rect(row.x + 5, row.y + 5, 44, 44), new Color(0, 0, 0, 0.35f));
            var tex = ShopIcons.Get(k == 0 ? "hen" : "cow");
            if (tex != null) GUI.DrawTexture(new Rect(row.x + 7, row.y + 7, 40, 40), tex, ScaleMode.ScaleToFit);
            int owned = am != null ? am.Count(kind) : 0;
            GUI.Label(new Rect(row.x + 56, row.y + 2, 260, 24), (k == 0 ? "Chicken" : "Cow") + "  (" + owned + "/" + AnimalManager.Max(kind) + ")", labelBold);
            GUI.Label(new Rect(row.x + 56, row.y + 25, 300, 22), k == 0 ? "Lays 1 egg a day when fed" : "Gives 1 milk a day when fed", small);
            bool afford = inv.money >= AnimalManager.Price(kind);
            GUI.Label(new Rect(row.xMax - 255, row.y + 12, 80, 28), AnimalManager.Price(kind) + "g", afford ? good : bad);
            GUI.enabled = am != null && owned < AnimalManager.Max(kind) && afford;
            if (GUI.Button(new Rect(row.xMax - 170, row.y + 9, 158, 32), owned >= AnimalManager.Max(kind) ? "Full" : "Buy", button)) am.Buy(kind);
            GUI.enabled = true;
            y += rowH;
        }

        // ---- Upgrades (stamina: 3 levels, price doubles each time)
        GUI.Label(new Rect(4, y, w, headH), "UPGRADES", head);
        Fill(new Rect(4, y + headH - 4, w - 8, 1), new Color(1, 1, 1, 0.18f));
        y += headH;
        {
            int level = Mathf.Max(0, (inv.maxEnergy - 100) / 25);
            bool maxed = level >= 3;
            int cost = 500 << Mathf.Min(level, 3);
            Rect row = new Rect(0, y, w, rowH - 4);
            Fill(row, new Color(1, 1, 1, 0.07f));
            Fill(new Rect(row.x + 5, row.y + 5, 44, 44), new Color(0, 0, 0, 0.35f));
            var tex = ShopIcons.Get("boost");
            if (tex != null) GUI.DrawTexture(new Rect(row.x + 7, row.y + 7, 40, 40), tex, ScaleMode.ScaleToFit);
            GUI.Label(new Rect(row.x + 56, row.y + 2, 260, 24), "Stamina Boost  (" + level + "/3)", labelBold);
            GUI.Label(new Rect(row.x + 56, row.y + 25, 300, 22), "+25 max energy, permanent", small);
            bool afford = inv.money >= cost;
            if (!maxed) GUI.Label(new Rect(row.xMax - 255, row.y + 12, 80, 28), cost + "g", afford ? good : bad);
            GUI.enabled = !maxed && afford;
            if (GUI.Button(new Rect(row.xMax - 170, row.y + 9, 158, 32), maxed ? "Maxed" : "Buy", button))
            {
                inv.money -= cost;
                inv.maxEnergy += 25;
                inv.energy += 25;
                SoundManager.Play("coin");
            }
            GUI.enabled = true;
            y += rowH;
        }
        GUI.EndScrollView();

        if (GUI.Button(new Rect(win.x + win.width / 2f - 60, win.yMax - 52, 120, 38), "Close", button)) ShopOpen = false;
    }

    void Buy(ItemDef def, int n)
    {
        var inv = Inventory.I;
        int cost = def.buyPrice * n;
        if (inv.money < cost || inv.Room(def.id) < n) return;
        inv.money -= cost;
        inv.Add(def.id, n);
        SoundManager.Play("coin");
    }

    // ---------------------------------------------------------------- Pause menu

    void DrawPause(float W, float H)
    {
        Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
        bool canSkip = Tutorial.I != null && Tutorial.I.active;
        Rect win = new Rect(W / 2f - 160, H / 2f - 150, 320, canSkip ? 348 : 300);
        UIKit.Draw(win, UIKit.PanelDark, new Color(0.15f, 0.12f, 0.1f, 0.97f));
        GUI.Label(new Rect(win.x, win.y + 10, win.width, 36), "Paused", title);

        float bx = win.x + 40, bw = win.width - 80;
        if (GUI.Button(new Rect(bx, win.y + 64, bw, 38), "Resume", button)) PauseOpen = false;
        if (GUI.Button(new Rect(bx, win.y + 112, bw, 38), "Save game", button) && SaveSystem.I != null) SaveSystem.I.Save();
        bool armed = Time.unscaledTime < eraseArmedUntil;
        if (GUI.Button(new Rect(bx, win.y + 160, bw, 38), armed ? "Click again to erase" : "New game (erase save)", button))
        {
            if (!armed) { eraseArmedUntil = Time.unscaledTime + 4f; return; }
            eraseArmedUntil = -1f;
            if (SaveSystem.I != null) SaveSystem.I.DeleteSave();
            PauseOpen = false;
            skipMenu = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        if (GUI.Button(new Rect(bx, win.y + 208, bw, 38), "Quit", button)) QuitGame();
        if (canSkip && GUI.Button(new Rect(bx, win.y + 256, bw, 38), "Skip tutorial", UIKit.ButtonDark(16) ?? button))
        {
            Tutorial.I.Skip();
            PauseOpen = false;
        }
    }
}
