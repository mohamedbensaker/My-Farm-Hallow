using System.Collections;
using UnityEngine;

/// <summary>Sleep to end the day: the farmer yawns, the screen fades to black, a new day starts.</summary>
public class Bed : MonoBehaviour, IInteractable
{
    public string Prompt { get { return sleeping ? "" : "E: Sleep (ends the day and saves)"; } }

    bool sleeping;
    float fade;   // 0 = clear, 1 = black

    public void Interact(PlayerController player)
    {
        if (sleeping) return;
        if (!Application.isPlaying) { GameClock.I.Sleep(); return; }
        StartCoroutine(SleepRoutine(player));
    }

    IEnumerator SleepRoutine(PlayerController player)
    {
        sleeping = true;
        bool yawned = player != null && player.PlayAction("Yawn", 2.2f);

        // Fade out while yawning
        float t = 0f, dur = yawned ? 2.0f : 0.8f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            fade = Mathf.Clamp01(t / dur);
            yield return null;
        }
        fade = 1f;
        GameClock.I.Sleep();
        yield return new WaitForSecondsRealtime(0.6f);

        // Fade back in on the new morning
        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime;
            fade = 1f - Mathf.Clamp01(t / 1f);
            yield return null;
        }
        fade = 0f;
        sleeping = false;
    }

    void OnDisable() { fade = 0f; sleeping = false; }

    void OnGUI()
    {
        if (fade <= 0f) return;
        GUI.depth = -5;
        Color old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, fade);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;
    }
}
