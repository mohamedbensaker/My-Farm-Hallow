using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decorative scenery built from POLYGON Farm prefabs: farmhouse, barn, silo, light forest border, fruit trees,
/// rocks, flowers, hay bales and fences. Everything is optional: missing prefabs are skipped.
/// </summary>
public static class Scenery
{
    // If a building appears to face the wrong way in the game, change its yaw here (add or subtract 180).
    public const float HouseYaw = 180f;
    public const float BarnYaw = 180f;

    static System.Random rng;
    static readonly List<Vector4> avoid = new List<Vector4>(); // x, z, radius

    static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    public static void Reset() { avoid.Clear(); }

    public static void Avoid(Vector3 p, float radius) { avoid.Add(new Vector4(p.x, p.z, radius, 0f)); }

    static bool Free(float x, float z, Bounds farm)
    {
        if (x > farm.min.x - 2f && x < farm.max.x + 2f && z > farm.min.z - 2f && z < farm.max.z + 2f) return false;
        foreach (var a in avoid)
        {
            float dx = x - a.x, dz = z - a.y;
            if (dx * dx + dz * dz < a.z * a.z) return false;
        }
        return true;
    }

    /// <summary>Playable area around the farm (80 x 70 m). The scene's own ground plane is only 10 x 10 m, so we add a big grass ground.</summary>
    public static Rect Area(Bounds farm)
    {
        return new Rect(farm.center.x - 40f, farm.center.z - 26f, 80f, 70f);
    }

    static void MakeGround(Transform parent, Bounds farm)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Plane); // 10 x 10 m by default
        g.name = "Grass Ground";
        g.transform.SetParent(parent, false);
        g.transform.position = new Vector3(farm.center.x, farm.center.y - 0.03f, farm.center.z + 8f);
        g.transform.localScale = new Vector3(14f, 1f, 14f); // 140 x 140 m
        var green = new Color(0.40f, 0.60f, 0.28f);
        var plane = GameObject.Find("Plane");
        bool done = false;
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            // Edit mode: use a real material asset, because per-renderer tints are not saved with the scene
            const string path = "Assets/FarmGrass.mat";
            var m = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh != null)
                {
                    m = new Material(sh);
                    m.SetColor("_BaseColor", green);
                    UnityEditor.AssetDatabase.CreateAsset(m, path);
                }
            }
            if (m != null)
            {
                g.GetComponent<Renderer>().sharedMaterial = m;
                if (plane != null && plane.GetComponent<Renderer>() != null) plane.GetComponent<Renderer>().sharedMaterial = m;
                done = true;
            }
        }
#endif
        if (!done)
        {
            Util.Tint(g, green);
            if (plane != null) Util.Tint(plane, green);
        }
        Physics.SyncTransforms();
    }

    public static void Build(Transform root, Bounds farm)
    {
        rng = new System.Random(20260);
        var scn = new GameObject("Scenery").transform;
        scn.SetParent(root, false);
        MakeGround(scn, farm);
        Rect area = Area(farm);
        float y = farm.center.y;

        // Light forest border: a loose ring of trees along the edge, about half the slots left empty.
        string[] border = { "SM_Generic_Tree_01", "SM_Generic_Tree_02", "SM_Generic_Tree_03", "SM_Generic_Tree_04", "SM_Env_Tree_Large_01" };
        float inset = 3f, step = 6f;
        for (float x = area.xMin + inset; x <= area.xMax - inset; x += step)
        {
            BorderTree(scn, border, x, area.yMin + inset, farm, y);
            BorderTree(scn, border, x, area.yMax - inset, farm, y);
        }
        for (float z = area.yMin + inset + step; z <= area.yMax - inset - step; z += step)
        {
            BorderTree(scn, border, area.xMin + inset, z, farm, y);
            BorderTree(scn, border, area.xMax - inset, z, farm, y);
        }

        Rect inner = new Rect(area.xMin + 6f, area.yMin + 6f, area.width - 12f, area.height - 12f);

        Scatter(scn, new[] { "SM_Env_Tree_Apple_Grown_01", "SM_Env_Tree_Cherry_Grown_01", "SM_Env_Tree_Pear_Grown_01", "SM_Env_Tree_Peach_Grown_01" }, 8, inner, farm, y, 2.2f, true);
        Scatter(scn, new[] { "SM_Generic_Small_Rocks_01", "SM_Generic_Small_Rocks_02", "SM_Generic_Small_Rocks_03", "SM_Generic_Small_Rocks_04", "SM_Generic_Small_Rocks_05" }, 10, inner, farm, y, 1f, false);
        Scatter(scn, new[] { "SM_Env_Flowers_01", "SM_Env_Flowers_02", "SM_Env_Flowers_03" }, 16, inner, farm, y, 1f, false);
        Scatter(scn, new[] { "SM_Generic_Grass_Patch_01", "SM_Generic_Grass_Patch_02", "SM_Generic_Grass_Patch_03" }, 20, inner, farm, y, 1f, false);
        Scatter(scn, new[] { "SM_Generic_TreeStump_01", "SM_Env_Tree_Stump_01" }, 3, inner, farm, y, 1.2f, false);
    }

    static void BorderTree(Transform parent, string[] names, float x, float z, Bounds farm, float fallbackY)
    {
        if (rng.NextDouble() < 0.5) return;
        x += R(-1.5f, 1.5f); z += R(-1.5f, 1.5f);
        if (!Free(x, z, farm)) return;
        Place(parent, names[rng.Next(names.Length)], x, z, fallbackY, R(0f, 360f), R(0.9f, 1.3f), true);
    }

    static void Scatter(Transform parent, string[] names, int count, Rect area, Bounds farm, float fallbackY, float clearRadius, bool solid)
    {
        for (int i = 0; i < count; i++)
        {
            for (int tries = 0; tries < 20; tries++)
            {
                float x = R(area.xMin, area.xMax), z = R(area.yMin, area.yMax);
                if (!Free(x, z, farm)) continue;
                var go = Place(parent, names[rng.Next(names.Length)], x, z, fallbackY, R(0f, 360f), R(0.9f, 1.15f), solid);
                if (go != null) Avoid(new Vector3(x, 0f, z), clearRadius);
                break;
            }
        }
    }

    static GameObject Place(Transform parent, string name, float x, float z, float fallbackY, float yaw, float scale, bool solid)
    {
        Vector3 g = Synty.GroundAt(x, z, fallbackY);
        var go = Synty.Spawn(name, parent, g, yaw, scale);
        if (go != null && solid)
        {
            // Trees: a slim trunk-sized collider so the player bumps into the trunk, not the whole canopy
            if (go.GetComponentInChildren<Collider>() == null)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                Bounds b = Synty.BoundsOf(go);
                cap.center = go.transform.InverseTransformPoint(new Vector3(b.center.x, b.min.y + 1f, b.center.z));
                cap.radius = 0.35f; cap.height = 2f;
            }
        }
        return go;
    }

    /// <summary>A fence between two points built from repeated segments. gap = optional opening (centre fraction 0..1 and width in metres).</summary>
    public static void FenceLine(Transform parent, Vector3 a, Vector3 b, float gapAt = -1f, float gapWidth = 0f)
    {
        const string name = "SM_Prop_Fence_Wood_01";
        var probe = Synty.Spawn(name, parent, Vector3.zero, 0f);
        if (probe == null) return;
        Bounds pb = Synty.BoundsOf(probe);
        Synty.Kill(probe);
        bool alongX = pb.size.x >= pb.size.z;
        float len = Mathf.Max(0.5f, alongX ? pb.size.x : pb.size.z);

        Vector3 d = b - a;
        float dist = d.magnitude;
        if (dist < 0.1f) return;
        d /= dist;
        int n = Mathf.Max(1, Mathf.RoundToInt(dist / len));
        float seg = dist / n;
        float theta = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float yaw = alongX ? theta - 90f : theta;
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) * seg;
            if (gapAt >= 0f && Mathf.Abs(t - gapAt * dist) < gapWidth * 0.5f) continue;
            Vector3 p = a + d * t;
            Vector3 g = Synty.GroundAt(p.x, p.z, a.y);
            var go = Synty.Spawn(name, parent, g, yaw, seg / len);
            if (go != null) Synty.EnsureSolid(go);
        }
    }
}
