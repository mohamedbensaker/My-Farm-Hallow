#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Developer helpers for looking at the world from outside the game:
/// Farm > Debug > Capture Views renders a top-down map and a few angled shots to Logs/Captures,
/// Farm > Debug > Dump World writes every object in the scene with its position and size to Logs/world_dump.txt.
/// </summary>
public static class FarmDebugCapture
{
    [MenuItem("Farm/Debug/Capture Views")]
    public static void CaptureViews()
    {
        Bounds world = WorldBounds();
        string dir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "Captures");
        Directory.CreateDirectory(dir);

        var go = new GameObject("__CaptureCam");
        go.hideFlags = HideFlags.HideAndDontSave;
        var cam = go.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 1000f;

        // Top-down maps: whole world and the farm core
        cam.orthographic = true;
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.position = world.center + Vector3.up * 200f;
        cam.orthographicSize = Mathf.Max(world.extents.x, world.extents.z) + 2f;
        Render(cam, Path.Combine(dir, "top_world.png"), 1600, 1600);

        Vector3 farm = FarmCenter(world.center);
        go.transform.position = farm + Vector3.up * 200f;
        cam.orthographicSize = 28f;
        Render(cam, Path.Combine(dir, "top_farm.png"), 1600, 1600);

        // Angled views from the four sides, like a player would see the place
        cam.orthographic = false;
        cam.fieldOfView = 55f;
        string[] names = { "view_south", "view_east", "view_north", "view_west" };
        for (int i = 0; i < 4; i++)
        {
            float yaw = i * 90f;
            Vector3 back = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
            go.transform.position = farm + back * 38f + Vector3.up * 22f;
            go.transform.LookAt(farm + Vector3.up * 1f);
            Render(cam, Path.Combine(dir, names[i] + ".png"), 1600, 900);
        }

        // Ground-level shot from the player
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player != null)
        {
            go.transform.position = player.transform.position + new Vector3(0f, 6f, -9f);
            go.transform.LookAt(player.transform.position + Vector3.up * 1f);
            Render(cam, Path.Combine(dir, "view_player.png"), 1600, 900);
        }

        Object.DestroyImmediate(go);
        Debug.Log("[Farm] Captures written to " + dir);
    }

    static Vector3 FarmCenter(Vector3 fallback)
    {
        var lands = Object.FindObjectsByType<Land>(FindObjectsSortMode.None);
        if (lands.Length == 0) return fallback;
        Bounds b = new Bounds(lands[0].transform.position, Vector3.zero);
        foreach (var l in lands) b.Encapsulate(l.transform.position);
        return b.center;
    }

    static Bounds WorldBounds()
    {
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        bool any = false;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (r.bounds.size.magnitude > 2000f) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void Render(Camera cam, string path, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        cam.targetTexture = null;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    [MenuItem("Farm/Debug/Dump World")]
    public static void DumpWorld()
    {
        var sb = new StringBuilder();
        foreach (var root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            Dump(root.transform, 0, sb);
        string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "world_dump.txt");
        File.WriteAllText(path, sb.ToString());
        Debug.Log("[Farm] World dump written to " + path);
    }

    static void Dump(Transform t, int depth, StringBuilder sb)
    {
        Bounds b; bool has = BoundsOf(t, out b);
        sb.Append(new string(' ', depth * 2)).Append(t.name)
          .Append(t.gameObject.activeInHierarchy ? "" : " [off]")
          .Append(" pos=").Append(V(t.position))
          .Append(" yaw=").Append(t.eulerAngles.y.ToString("0"))
          .Append(" scale=").Append(t.lossyScale.x.ToString("0.##"));
        if (has) sb.Append(" size=").Append(V(b.size)).Append(" min=").Append(V(b.min));
        var cols = t.GetComponents<Collider>();
        if (cols.Length > 0) sb.Append(" col=").Append(cols.Length).Append(cols[0].isTrigger ? "T" : "");
        sb.Append('\n');
        // Prefab instances: don't list their internal parts
        if (depth >= 4 || (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject) && depth > 0)) return;
        foreach (Transform c in t) Dump(c, depth + 1, sb);
    }

    static bool BoundsOf(Transform t, out Bounds b)
    {
        b = new Bounds();
        bool any = false;
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any;
    }

    [MenuItem("Farm/Debug/Reload Scene From Disk (discard changes)")]
    public static void ReloadScene()
    {
        var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(s.path)) return;
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(s.path, UnityEditor.SceneManagement.OpenSceneMode.Single);
        Debug.Log("[Farm] Reloaded " + s.path + " from disk.");
    }

    [MenuItem("Farm/Debug/Measure Prefabs")]
    public static void MeasurePrefabs()
    {
        var sb = new StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/PolygonFarm/Prefabs" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;
            var go = (GameObject)Object.Instantiate(prefab);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;
            Bounds b; bool has = BoundsOf(go.transform, out b);
            int cols = go.GetComponentsInChildren<Collider>().Length;
            int ps = go.GetComponentsInChildren<ParticleSystem>().Length;
            sb.Append(Path.GetFileNameWithoutExtension(path));
            if (has) sb.Append(" size=").Append(V(b.size)).Append(" center=").Append(V(b.center)).Append(" min=").Append(V(b.min));
            sb.Append(" cols=").Append(cols);
            if (ps > 0) sb.Append(" particles=").Append(ps);
            sb.Append('\n');
            Object.DestroyImmediate(go);
        }
        string outPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "prefab_sizes.txt");
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[Farm] Prefab sizes written to " + outPath);
    }

    static string V(Vector3 v) { return "(" + v.x.ToString("0.#") + "," + v.y.ToString("0.#") + "," + v.z.ToString("0.#") + ")"; }
}
#endif
