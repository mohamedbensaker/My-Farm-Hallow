using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Plays sound effects. Every sound has a built-in synthesized placeholder; to use your own, import a clip to
/// Assets/Resources/Audio/&lt;name&gt; (till, water, plant, harvest, coin, pickup, bite, splash, talk, newday).
/// Optional looping music: Assets/Resources/Audio/music
/// </summary>
public class SoundManager : MonoBehaviour
{
    public static SoundManager I { get; private set; }

    AudioSource sfx;
    AudioSource music;
    AudioSource voice;
    AudioClip[] voiceClips;
    string lastLine;
    int lastShown;
    readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    const int Rate = 44100;

    void Awake()
    {
        I = this;
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.spatialBlend = 0f;
        voice = gameObject.AddComponent<AudioSource>();
        voice.spatialBlend = 0f;
        voiceClips = new[]
        {
            Make("v0", 0.09f, (t, p) => (Tone(220f, t) + 0.6f * Tone(440f, t) + 0.35f * Tone(660f, t) + 0.12f * Tone(880f, t)) * 0.22f * Mathf.Sin(p * Mathf.PI)),
            Make("v1", 0.08f, (t, p) => (Tone(220f, t) + 0.3f * Tone(440f, t) + 0.6f * Tone(880f, t) + 0.3f * Tone(1100f, t)) * 0.2f * Mathf.Sin(p * Mathf.PI)),
            Make("v2", 0.1f, (t, p) => (Tone(220f, t) + 0.8f * Tone(330f, t) + 0.2f * Tone(660f, t)) * 0.24f * Mathf.Sin(p * Mathf.PI)),
        };

        var m = Resources.Load<AudioClip>("Audio/music");
        if (m == null) m = MakeMusic();
        if (m != null)
        {
            music = gameObject.AddComponent<AudioSource>();
            music.clip = m;
            music.loop = true;
            music.volume = 0.3f;
            music.spatialBlend = 0f;
            music.Play();
        }
    }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Update()
    {
        // M toggles the music
        if (music != null && Input.GetKeyDown(KeyCode.M)) music.mute = !music.mute;
        UpdateVoice();
    }

    // Villager "speech": a short babble blip for every other letter as the dialogue text types out
    void UpdateVoice()
    {
        if (!Dialogue.Active || string.IsNullOrEmpty(Dialogue.Current)) { lastLine = null; lastShown = 0; return; }
        if (lastLine != Dialogue.Current) { lastLine = Dialogue.Current; lastShown = 0; }
        int shown = Dialogue.ShownCount;
        if (shown <= lastShown) return;
        bool blip = false;
        for (int i = lastShown; i < shown && i < Dialogue.Current.Length; i++)
            if (char.IsLetter(Dialogue.Current[i]) && i % 2 == 0) blip = true;
        lastShown = shown;
        if (!blip || Dialogue.Speaker == "") return;
        voice.pitch = SpeakerPitch(Dialogue.Speaker) * Random.Range(0.88f, 1.15f);
        voice.PlayOneShot(voiceClips[Random.Range(0, voiceClips.Length)], 0.5f);
    }

    static float SpeakerPitch(string speaker)
    {
        if (speaker.Contains("Mira")) return 1.55f;
        if (speaker.Contains("Tom")) return 0.7f;
        int h = 0;
        foreach (char c in speaker) h = h * 31 + c;
        return 0.75f + (Mathf.Abs(h) % 80) / 100f;
    }

    // ---------------------------------------------------------------- generated placeholder music

    /// <summary>A calm 24 second loop: soft chord pad (C - Am - F - G) with a plucked pentatonic melody.</summary>
    static AudioClip MakeMusic()
    {
        const int rate = 22050;
        const float beat = 0.75f;               // 80 bpm
        int bars = 8;                            // 8 bars x 4 beats = 24 s
        int n = (int)(rate * beat * 4 * bars);
        float[] d = new float[n];

        float[][] chords =
        {
            new[] { 130.81f, 164.81f, 196.00f },   // C
            new[] { 110.00f, 130.81f, 164.81f },   // Am
            new[] { 87.31f, 110.00f, 130.81f },    // F
            new[] { 98.00f, 123.47f, 146.83f },    // G
        };
        float barLen = beat * 4f;
        for (int bar = 0; bar < bars; bar++)
        {
            var ch = chords[bar % 4];
            int start = (int)(bar * barLen * rate);
            int len = (int)(barLen * rate);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float p = i / (float)len;
                float env = Mathf.Min(1f, p * 6f) * Mathf.Min(1f, (1f - p) * 6f);
                float s = 0f;
                for (int k = 0; k < ch.Length; k++) s += Mathf.Sin(2f * Mathf.PI * ch[k] * 2f * t);
                s += 0.5f * Mathf.Sin(2f * Mathf.PI * ch[0] * t);
                d[(start + i) % n] += s * 0.05f * env;
            }
        }

        float[] notes = { 523.25f, 587.33f, 659.25f, 783.99f, 880.00f };
        var rnd = new System.Random(7);
        int steps = bars * 8;                    // eighth notes
        int idx = 2;
        for (int st = 0; st < steps; st++)
        {
            if (rnd.NextDouble() < 0.4) continue;
            idx = Mathf.Clamp(idx + rnd.Next(-2, 3), 0, notes.Length - 1);
            float f = notes[idx];
            int start = (int)(st * beat * 0.5f * rate);
            int len = (int)(rate * 1.4f);
            for (int i = 0; i < len; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-3.5f * t) * Mathf.Min(1f, t * 200f);
                float s = Mathf.Sin(2f * Mathf.PI * f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * f * 2f * t);
                d[(start + i) % n] += s * 0.09f * env;
            }
        }

        for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(d[i], -1f, 1f);
        var clip = AudioClip.Create("music", n, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }

    public static void Play(string name)
    {
        if (I != null) I.PlayClip(name);
    }

    void PlayClip(string name)
    {
        AudioClip c;
        if (!cache.TryGetValue(name, out c))
        {
            c = Resources.Load<AudioClip>("Audio/" + name);
            if (c == null) c = Synth(name);
            cache[name] = c;
        }
        if (c != null) sfx.PlayOneShot(c, 0.6f);
    }

    // ---------------------------------------------------------------- synthesized placeholders

    delegate float Wave(float t, float p);

    static float Noise() { return Random.value * 2f - 1f; }
    static float Tone(float f, float t) { return Mathf.Sin(2f * Mathf.PI * f * t); }

    static AudioClip Synth(string name)
    {
        switch (name)
        {
            case "till":    return Make(name, 0.14f, (t, p) => (Noise() * 0.6f + Tone(90f, t) * 0.5f) * (1f - p));
            case "water":   return Make(name, 0.3f, (t, p) => Noise() * 0.25f * Mathf.Sin(p * Mathf.PI));
            case "plant":   return Make(name, 0.16f, (t, p) => Tone(p < 0.5f ? 330f : 440f, t) * 0.4f * (1f - p));
            case "harvest": return Make(name, 0.3f, (t, p) => Tone(p < 0.5f ? 520f : 780f, t) * 0.4f * (1f - p));
            case "coin":    return Make(name, 0.28f, (t, p) => (Tone(988f, t) * (p < 0.3f ? 1f : 0f) + Tone(1319f, t) * (p >= 0.3f ? 1f : 0f)) * 0.35f * (1f - p));
            case "pickup":  return Make(name, 0.12f, (t, p) => Tone(660f + p * 300f, t) * 0.4f * (1f - p));
            case "bite":    return Make(name, 0.25f, (t, p) => Tone(220f, t) * Mathf.Sign(Tone(14f, t)) * 0.4f);
            case "splash":  return Make(name, 0.35f, (t, p) => Noise() * 0.35f * (1f - p) * (1f - p));
            case "talk":    return Make(name, 0.05f, (t, p) => Tone(480f, t) * 0.25f * (1f - p));
            case "newday":  return Make(name, 0.8f, (t, p) => Tone(p < 0.33f ? 523f : (p < 0.66f ? 659f : 784f), t) * 0.35f * (1f - p));
            default:        return Make(name, 0.1f, (t, p) => Tone(440f, t) * 0.3f * (1f - p));
        }
    }

    static AudioClip Make(string name, float seconds, Wave w)
    {
        int n = Mathf.Max(1, (int)(Rate * seconds));
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            data[i] = Mathf.Clamp(w(t, i / (float)n), -1f, 1f);
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
