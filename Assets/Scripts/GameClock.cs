using System;
using UnityEngine;

/// <summary>Day/night cycle, calendar (4 seasons x 28 days), weather and sleeping.</summary>
public class GameClock : MonoBehaviour
{
    public static GameClock I { get; private set; }

    /// <summary>Fired after the day counter changed and weather was rolled.</summary>
    public static event Action OnNewDay;

    public const int DayStartHour = 6;
    public const int DayEndHour = 26;   // 2 AM: you pass out
    public const int DaysPerSeason = 28;

    public static readonly string[] SeasonNames = { "Spring", "Summer", "Autumn", "Winter" };

    [Tooltip("In-game minutes per real second. 2 = a full day lasts about 10 real minutes.")]
    public float gameMinutesPerSecond = 2f;

    public int day = 1;
    public float minutes = DayStartHour * 60;
    public bool raining;

    Light sun;
    Color sunColor0;
    float sunIntensity0 = 1f;

    public int Season { get { return ((day - 1) / DaysPerSeason) % 4; } }
    public int DayOfSeason { get { return (day - 1) % DaysPerSeason + 1; } }
    public int Year { get { return (day - 1) / (DaysPerSeason * 4) + 1; } }
    public float Hour { get { return minutes / 60f; } }

    /// <summary>Sun up and down (hours). Sunrise is before the 6 AM wake-up so mornings start lit.</summary>
    public const float SunriseHour = 4.5f, SunsetHour = 21f;

    /// <summary>0 at night, 1 at noon. Shared with Ambience so sky, fog and sun agree.</summary>
    public static float Daylight(float hour)
    {
        if (hour < SunriseHour || hour > SunsetHour) return 0f;
        return Mathf.Sin(Mathf.InverseLerp(SunriseHour, SunsetHour, hour) * Mathf.PI);
    }

    void Awake() { I = this; }

    void OnDestroy()
    {
        if (I == this) I = null;
    }

    void Start()
    {
        sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) { sun = l; break; }
            }
        }
        if (sun != null)
        {
            sunColor0 = sun.color;
            sunIntensity0 = sun.intensity;
        }
    }

    void Update()
    {
        if (!GameUI.Blocking)
        {
            minutes += gameMinutesPerSecond * Time.deltaTime;
            if (minutes >= DayEndHour * 60)
            {
                GameUI.Toast("You passed out from exhaustion...");
                StartNewDay(0.5f);
            }
        }
        UpdateSun();
    }

    /// <summary>Called by the bed.</summary>
    public void Sleep()
    {
        StartNewDay(1f);
    }

    void StartNewDay(float energyFraction)
    {
        day++;
        minutes = DayStartHour * 60;
        raining = Season != 3 && UnityEngine.Random.value < 0.15f;
        Inventory.I.RestoreEnergy(energyFraction);

        if (OnNewDay != null) OnNewDay();
        SoundManager.Play("newday");

        GameUI.Toast(SeasonNames[Season] + " " + DayOfSeason + (raining ? "  -  it's raining today" : ""));
        if (SaveSystem.I != null) SaveSystem.I.Save();
    }

    public string TimeString()
    {
        int total = (int)minutes;
        int h = (total / 60) % 24;
        int m = (total % 60) / 10 * 10;
        string ampm = h >= 12 ? "PM" : "AM";
        int h12 = h % 12;
        if (h12 == 0) h12 = 12;
        return h12 + ":" + m.ToString("00") + " " + ampm;
    }

    void UpdateSun()
    {
        if (sun == null) return;

        float f = Mathf.InverseLerp(SunriseHour, SunsetHour, Hour);
        float daylight = Daylight(Hour);

        sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(10f, 170f, Mathf.Clamp01(f)), -30f, 0f);

        float intensity = Mathf.Lerp(0.08f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(daylight * 1.6f)));
        if (raining) intensity *= 0.55f;
        sun.intensity = sunIntensity0 * intensity;

        Color warm = new Color(1f, 0.62f, 0.38f);
        Color night = new Color(0.25f, 0.3f, 0.55f);
        Color c = Color.Lerp(warm, sunColor0, Mathf.Clamp01(daylight * 2.5f));
        sun.color = Color.Lerp(night, c, Mathf.Clamp01(daylight * 6f));
    }
}
