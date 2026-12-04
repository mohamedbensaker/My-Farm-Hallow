using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loads POLYGON Farm prefabs by name and places them so their footprint is centred on a point and their base sits on the ground.
/// Works in the Editor (AssetDatabase). Every call returns null when a prefab is missing, so callers fall back to placeholders.
/// </summary>
public static class Synty
{
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly HashSet<string> warned = new HashSet<string>();

    public static GameObject Get(string name)
    {
        GameObject go;
        if (cache.TryGetValue(name, out go)) return go;
        go = null;
#if UNITY_EDITOR
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets(name + " t:Prefab", new[] { "Assets/PolygonFarm" }))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
            {
                go = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                break;
            }
        }
#endif
        if (go == null) go = Resources.Load<GameObject>("Synty/" + name) ?? Resources.Load<GameObject>("FarmAnimals/" + name); // used by standalone builds (see Farm > Prepare Build Resources)
        if (go == null && warned.Add(name)) Debug.LogWarning("[Synty] prefab not found: " + name);
        cache[name] = go;
        return go;
    }

    /// <summary>Prefab name for a crop at a growth stage (1 small, 2 medium, 3 large), or null to keep the sprite.</summary>
    public static string CropModel(string cropId, int stage)
    {
        if (stage < 0) return null;
        if (stage < 1) stage = 1; // freshly planted: use the small model too
        string size = stage == 1 ? "S" : (stage == 2 ? "M" : "L");
        string name = null;
        switch (cropId)
        {
            case "potato": name = "SM_Prop_Plant_Potato_01_" + size; break;
            case "pumpkin": name = "SM_Prop_Pumpkin_01_" + size; break;
            case "eggplant": name = "SM_Prop_Eggplant_01_" + size; break;
            case "corn": name = "SM_Prop_Plant_Corn_01_" + size; break;
            case "turnip": name = "SM_Prop_Beetroot_01_" + size; break;
            case "tomato": name = stage == 3 ? "SM_Prop_Plant_Bush_02_Tomato" : "SM_Prop_Plant_Bush_02_" + size; break;
            case "strawberry": name = stage >= 2 ? "SM_Prop_Plant_Strawberry_01" : null; break;
        }
        return name != null && Has(name) ? name : null;
    }

    /// <summary>Destroys an object in play mode or edit mode.</summary>
    public static void Kill(GameObject go)
    {
        if (go == null) return;
        if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
    }

    public static bool Has(string name) { return Get(name) != null; }

    /// <summary>Lowers the arms of a T-posed humanoid (Synty characters have no animation here) by rotating the shoulder bones about the body's forward axis.</summary>
    public static void RelaxArms(GameObject go, float angle = 70f)
    {
        foreach (var an in go.GetComponentsInChildren<Animator>()) an.enabled = false; // otherwise Play mode snaps the rig back to its T-pose
        Vector3 fwd = go.transform.forward;
        foreach (var tr in go.GetComponentsInChildren<Transform>())
        {
            if (tr.name == "Shoulder_L") tr.rotation = Quaternion.AngleAxis(angle, fwd) * tr.rotation;
            else if (tr.name == "Shoulder_R") tr.rotation = Quaternion.AngleAxis(-angle, fwd) * tr.rotation;
        }
    }

    static bool WorldBounds(GameObject go, out Bounds b)
    {
        b = new Bounds();
        bool any = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return any;
    }

    /// <summary>Spawns a prefab with yaw rotation, footprint centre at ground.x/z and its lowest point at ground.y.</summary>
    /// <summary>Global size factor for environment props/buildings (set by WorldBuilder during a build; characters are exempt).</summary>
    public static float WorldScale = 1f;

    public static GameObject Spawn(string name, Transform parent, Vector3 ground, float yaw = 0f, float scale = 1f)
    {
        if (!name.StartsWith("SM_Chr")) scale *= WorldScale;
        var prefab = Get(name);
        if (prefab == null) return null;
        GameObject go = null;
#if UNITY_EDITOR
        // In edit mode (Farm > Build Environment) keep the link to the prefab so the objects behave like normal scene objects
        if (!Application.isPlaying) go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, parent);
#endif
        if (go == null) go = (GameObject)Object.Instantiate(prefab, parent);
        go.name = name;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = prefab.transform.localScale * scale;
        go.transform.position = ground;
        // Animated (skinned) models report unreliable bounds in edit mode; their pivot is at the feet, so just stand them on the ground
        if (go.GetComponentInChildren<SkinnedMeshRenderer>() != null) return go;
        Bounds b;
        if (WorldBounds(go, out b))
        {
            go.transform.position += new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
        }
        return go;
    }

    /// <summary>Like Spawn, but shrinks the model if its footprint is wider than maxWidth.</summary>
    public static GameObject SpawnFit(string name, Transform parent, Vector3 ground, float maxWidth, float yaw = 0f, float scale = 1f)
    {
        var go = Spawn(name, parent, ground, yaw, scale);
        if (go == null) return null;
        Bounds b;
        if (WorldBounds(go, out b))
        {
            float w = Mathf.Max(b.size.x, b.size.z);
            if (w > maxWidth && w > 0.001f)
            {
                go.transform.localScale *= maxWidth / w;
                if (WorldBounds(go, out b))
                    go.transform.position += new Vector3(ground.x - b.center.x, ground.y - b.min.y, ground.z - b.center.z);
            }
        }
        return go;
    }

    public static Bounds BoundsOf(GameObject go)
    {
        Bounds b;
        if (!WorldBounds(go, out b)) b = new Bounds(go.transform.position, Vector3.one);
        return b;
    }

    /// <summary>Adds a solid box collider fitted to the model if it has no collider at all.</summary>
    public static void EnsureSolid(GameObject go)
    {
        if (go == null || go.GetComponentInChildren<Collider>() != null) return;
        Bounds b = BoundsOf(go);
        var box = go.AddComponent<BoxCollider>();
        box.center = go.transform.InverseTransformPoint(b.center);
        Vector3 ls = go.transform.lossyScale;
        box.size = new Vector3(b.size.x / Mathf.Max(0.0001f, ls.x), b.size.y / Mathf.Max(0.0001f, ls.y), b.size.z / Mathf.Max(0.0001f, ls.z));
    }

    /// <summary>The world is a flat plane, so the ground height is simply fallbackY (the player's foot level).</summary>
    public static Vector3 GroundAt(float x, float z, float fallbackY)
    {
        return new Vector3(x, fallbackY, z);
    }
}
