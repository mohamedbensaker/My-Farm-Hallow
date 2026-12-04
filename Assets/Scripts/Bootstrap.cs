using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Creates all game systems at runtime, so no scene wiring is needed.
/// Runs when the first scene loads and again on every later scene load.
/// </summary>
public static class Bootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Build();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Build();
    }

    static void Build()
    {
        // Only gameplay scenes (the ones with a player)
        if (Object.FindFirstObjectByType<PlayerController>() == null) return;
        if (GameObject.Find("_Game") != null) return;

        var go = new GameObject("_Game");
        go.AddComponent<Inventory>();
        go.AddComponent<GameClock>();
        go.AddComponent<SoundManager>();
        go.AddComponent<ForageManager>();
        go.AddComponent<QuestManager>();
        go.AddComponent<AnimalManager>();
        go.AddComponent<SaveSystem>();
        go.AddComponent<GameUI>();
        go.AddComponent<IntroStory>();
        go.AddComponent<Tutorial>();
        go.AddComponent<StarterKit>();

        WorldBuilder.Build();
    }
}
