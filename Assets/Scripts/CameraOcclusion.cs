using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hides trees that stand between the camera and the player (they keep their shadow), so walking along the
/// forest edge or behind a grove never puts a wall of leaves in front of the camera.
/// Added to the main camera automatically when a scene loads.
/// </summary>
public class CameraOcclusion : MonoBehaviour
{
    class Entry { public Renderer r; public ShadowCastingMode mode; public bool hidden; }

    readonly List<Entry> trees = new List<Entry>();
    float rescanAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
        Attach();
    }

    static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) { Attach(); }

    static void Attach()
    {
        var cam = Camera.main;
        if (cam != null && cam.GetComponent<CameraOcclusion>() == null) cam.gameObject.AddComponent<CameraOcclusion>();
    }

    void Scan()
    {
        trees.Clear();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || !IsTree(r.transform)) continue;
            if (r.bounds.size.y < 2.5f) continue;   // small bushes never block the view
            trees.Add(new Entry { r = r, mode = r.shadowCastingMode });
        }
    }

    static bool IsTree(Transform t)
    {
        // Walk up a few parents: the prefab root carries the Synty name (SM_Generic_Tree_01, SM_Env_Tree_..., Tree_Patch)
        for (int i = 0; i < 4 && t != null; i++, t = t.parent)
            if (t.name.Contains("Tree") && !t.name.Contains("Stump")) return true;
        return false;
    }

    void LateUpdate()
    {
        if (Time.time >= rescanAt) { Scan(); rescanAt = Time.time + 30f; }
        var player = PlayerController.Local;
        if (player == null) return;

        Vector3 from = transform.position;
        Vector3 to = player.transform.position + Vector3.up * 1.1f;
        Vector3 d = to - from;
        float dist = d.magnitude;
        if (dist < 0.01f) return;
        var ray = new Ray(from, d / dist);

        foreach (var e in trees)
        {
            if (e.r == null) continue;
            Bounds b = e.r.bounds;
            b.Expand(new Vector3(0.6f, 0f, 0.6f));
            float hit;
            bool block = b.IntersectRay(ray, out hit) && hit < dist - 0.4f && !b.Contains(to);
            if (block == e.hidden) continue;
            e.hidden = block;
            e.r.shadowCastingMode = block ? ShadowCastingMode.ShadowsOnly : e.mode;
        }
    }

    void OnDisable()
    {
        foreach (var e in trees)
            if (e.r != null && e.hidden) { e.r.shadowCastingMode = e.mode; e.hidden = false; }
    }
}
