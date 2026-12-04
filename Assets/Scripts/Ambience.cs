using UnityEngine;

/// <summary>
/// Follows the game clock with the rest of the lighting: ambient light, fog and sky get warm at sunrise and sunset,
/// dark blue at night and greyer in the rain. (GameClock already moves and dims the sun.) Placed by Farm > Decorate Environment.
/// </summary>
public class Ambience : MonoBehaviour
{
    Color sky0, equator0, ground0, fog0;
    Material skyMat;
    float exposure0 = 1f;
    Color tint0 = Color.white;
    bool ready;

    static readonly Color NightSky = new Color(0.2f, 0.24f, 0.4f);
    static readonly Color NightEquator = new Color(0.14f, 0.17f, 0.3f);
    static readonly Color NightGround = new Color(0.08f, 0.08f, 0.12f);
    static readonly Color NightFog = new Color(0.07f, 0.09f, 0.16f);
    static readonly Color DuskTint = new Color(1f, 0.62f, 0.42f);
    static readonly Color RainFog = new Color(0.55f, 0.6f, 0.64f);

    void Start()
    {
        sky0 = RenderSettings.ambientSkyColor;
        equator0 = RenderSettings.ambientEquatorColor;
        ground0 = RenderSettings.ambientGroundColor;
        fog0 = RenderSettings.fogColor;
        if (RenderSettings.skybox != null)
        {
            // Work on a copy so the material asset isn't changed while playing in the Editor
            skyMat = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyMat;
            if (skyMat.HasProperty("_Exposure")) exposure0 = skyMat.GetFloat("_Exposure");
            if (skyMat.HasProperty("_SkyTint")) tint0 = skyMat.GetColor("_SkyTint");
        }
        ready = true;
    }

    void OnDestroy()
    {
        if (skyMat != null) Destroy(skyMat);
    }

    void Update()
    {
        if (!ready || GameClock.I == null) return;
        float h = GameClock.I.Hour;
        bool rain = GameClock.I.raining;

        // Same daylight curve as GameClock's sun
        float day = GameClock.Daylight(h);
        float light = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(day * 1.8f));
        // Golden hour when the sun is low (strongest in the evening)
        float dusk = Mathf.Clamp01(1f - Mathf.Abs(day - 0.22f) / 0.22f) * (h > 12f ? 1f : 0.6f);

        Color sky = Color.Lerp(NightSky, sky0, light);
        Color eq = Color.Lerp(NightEquator, equator0, light);
        Color gr = Color.Lerp(NightGround, ground0, light);
        Color fog = Color.Lerp(NightFog, fog0, light);
        sky = Color.Lerp(sky, sky * DuskTint * 1.25f, dusk * 0.5f);
        eq = Color.Lerp(eq, eq * DuskTint * 1.4f, dusk * 0.6f);
        fog = Color.Lerp(fog, DuskTint * 0.95f, dusk * 0.55f);

        if (rain)
        {
            sky = Color.Lerp(sky, Gray(sky) * 0.85f, 0.6f);
            eq = Color.Lerp(eq, Gray(eq) * 0.85f, 0.6f);
            fog = Color.Lerp(fog, RainFog * Mathf.Max(0.2f, light), 0.7f);
        }

        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = eq;
        RenderSettings.ambientGroundColor = gr;
        RenderSettings.fogColor = fog;
        if (RenderSettings.fog)
        {
            RenderSettings.fogStartDistance = rain ? 25f : 70f;
            RenderSettings.fogEndDistance = rain ? 140f : 260f;
        }

        if (skyMat != null)
        {
            if (skyMat.HasProperty("_Exposure")) skyMat.SetFloat("_Exposure", Mathf.Lerp(0.12f, exposure0, light) * (rain ? 0.7f : 1f));
            if (skyMat.HasProperty("_SkyTint")) skyMat.SetColor("_SkyTint", Color.Lerp(tint0, DuskTint * 0.8f, dusk * 0.5f));
        }
    }

    static Color Gray(Color c)
    {
        float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
        return new Color(g, g, g);
    }
}
