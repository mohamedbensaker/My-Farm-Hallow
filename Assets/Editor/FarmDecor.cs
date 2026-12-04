#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Farm > Decorate Environment dresses the world around the farm with POLYGON Farm props:
/// dirt paths and a road, a forest edge with invisible world bounds, distant hills and clouds, a front garden,
/// a barnyard, a wheat field, an orchard, pond details, a nicer sky and grass. Everything it adds lives under
/// "World Decor" so it can be rebuilt (run it again) or removed (Farm > Remove Decorations) without touching
/// the gameplay objects under "World Structures". It also makes two fixes there: the silo is shrunk and the
/// little border trees are scaled up to forest size.
/// Change the layout in the Build* methods below and run the menu again.
/// </summary>
public static class FarmDecor
{
    const string RootName = "World Decor";
    const string GenFolder = "Assets/Environment/Generated";
    const string TexFolder = "Assets/Environment/Textures";
    const float S = 0.6f;    // the farm's building/prop scale (same as Farm > Build Environment)

    static System.Random rng;
    static Transform root;
    static readonly List<Vector3> occupied = new List<Vector3>();   // x, z, radius
    static Material pathMat;
    static int pathIndex;

    // Farm plots (filled in from the Land tiles)
    static Rect field;

    // ------------------------------------------------------------------ menu

    [MenuItem("Farm/Decorate Environment")]
    public static void Build()
    {
        if (Application.isPlaying) { EditorUtility.DisplayDialog("Farm", "Stop Play mode first.", "OK"); return; }
        if (GameObject.Find("World Structures") == null)
        {
            EditorUtility.DisplayDialog("Farm", "Run Farm > Build Environment first (no 'World Structures' in the scene).", "OK");
            return;
        }

        Remove(false);
        rng = new System.Random(4242);
        occupied.Clear();
        pathIndex = 0;
        Synty.WorldScale = 1f;

        var go = new GameObject(RootName);
        root = go.transform;
        Undo.RegisterCreatedObjectUndo(go, "Decorate Environment");

        FindField();
        CollectExisting();
        FixExisting();

        EnsureFolders();
        pathMat = MakePathMaterial();

        BuildSkyAndGround();
        BuildPaths();
        BuildEntrance();
        BuildFieldFrame();
        BuildFrontGarden();
        BuildBarnyard();
        BuildWheatField();
        BuildOrchard();
        BuildPond();
        BuildNorthMeadow();
        BuildForestAndBounds();
        BuildScatter();
        BuildDistance();

        foreach (Transform t in root) MarkStatic(t.gameObject);

        AssetDatabase.SaveAssets();
        var scene = root.gameObject.scene;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Farm] Environment decorated: " + CountChildren(root) + " objects under '" + RootName + "'. Scene saved.");
    }

    [MenuItem("Farm/Remove Decorations")]
    static void RemoveMenu()
    {
        if (!EditorUtility.DisplayDialog("Farm", "Remove everything under 'World Decor'? (World Structures and the gameplay objects stay.)", "Remove", "Cancel")) return;
        Remove(true);
    }

    static void Remove(bool save)
    {
        var old = GameObject.Find(RootName);
        if (old != null) Undo.DestroyObjectImmediate(old);
        if (save)
        {
            var s = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(s);
        }
    }

    static int CountChildren(Transform t)
    {
        int n = 0;
        foreach (Transform c in t) n += 1 + CountChildren(c);
        return n;
    }

    // ------------------------------------------------------------------ helpers

    static float R(float a, float b) { return a + (float)rng.NextDouble() * (b - a); }
    static bool Chance(float p) { return rng.NextDouble() < p; }
    static T Pick<T>(T[] a) { return a[rng.Next(a.Length)]; }

    static Transform Group(string name)
    {
        var g = new GameObject(name).transform;
        g.SetParent(root, false);
        return g;
    }

    static void Reserve(float x, float z, float r) { occupied.Add(new Vector3(x, z, r)); }

    static bool Free(float x, float z, float r)
    {
        foreach (var o in occupied)
        {
            float dx = x - o.x, dz = z - o.y, rr = r + o.z;
            if (dx * dx + dz * dz < rr * rr) return false;
        }
        return true;
    }

    /// <summary>Spawns a POLYGON Farm prefab standing on the ground at (x, z). solid = keep/add colliders, else colliders are turned off.</summary>
    static GameObject Put(Transform parent, string name, float x, float z, float yaw, float scale, bool solid, float reserve = 0f)
    {
        var go = Synty.Spawn(name, parent, new Vector3(x, 0f, z), yaw, scale);
        if (go == null) return null;
        if (solid) Synty.EnsureSolid(go);
        else foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        if (reserve > 0f) Reserve(x, z, reserve);
        return go;
    }

    /// <summary>Put only if the spot is free (keeps clear of buildings, paths and other props).</summary>
    static GameObject TryPut(Transform parent, string name, float x, float z, float yaw, float scale, bool solid, float radius)
    {
        if (!Free(x, z, radius)) return null;
        return Put(parent, name, x, z, yaw, scale, solid, radius);
    }

    static void MarkStatic(GameObject go)
    {
        if (go.GetComponentInChildren<ParticleSystem>() != null) return;
        if (go.GetComponent<CloudDrift>() != null) return;
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        foreach (Transform c in go.transform) MarkStatic(c.gameObject);
    }

    /// <summary>A fence from a to b made of repeated segments (prefab measured at runtime), with optional gaps (distance along, width).</summary>
    static void Fence(Transform parent, string name, Vector3 a, Vector3 b, float scale, params Vector2[] gaps)
    {
        var probe = Synty.Spawn(name, parent, Vector3.zero, 0f, scale);
        if (probe == null) return;
        Bounds pb = Synty.BoundsOf(probe);
        Object.DestroyImmediate(probe);
        float len = Mathf.Max(0.3f, Mathf.Max(pb.size.x, pb.size.z));
        bool alongX = pb.size.x >= pb.size.z;

        Vector3 d = b - a; d.y = 0f;
        float dist = d.magnitude;
        if (dist < 0.2f) return;
        d /= dist;
        int n = Mathf.Max(1, Mathf.RoundToInt(dist / len));
        float seg = dist / n;
        float theta = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float yaw = alongX ? theta - 90f : theta;
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) * seg;
            bool skip = false;
            foreach (var g in gaps) if (Mathf.Abs(t - g.x) < g.y * 0.5f) skip = true;
            if (skip) continue;
            Vector3 p = a + d * t;
            var go = Synty.Spawn(name, parent, new Vector3(p.x, 0f, p.z), yaw, scale * seg / len);
            if (go != null) Synty.EnsureSolid(go);
            Reserve(p.x, p.z, seg * 0.55f);
        }
    }

    // ------------------------------------------------------------------ what's already there

    static void FindField()
    {
        var lands = Object.FindObjectsByType<Land>(FindObjectsSortMode.None);
        if (lands.Length == 0) { field = new Rect(-3f, -1f, 6f, 4f); return; }
        Bounds b = new Bounds(lands[0].transform.position, Vector3.zero);
        foreach (var l in lands)
        {
            var c = l.GetComponent<Collider>();
            if (c != null) b.Encapsulate(c.bounds); else b.Encapsulate(l.transform.position);
        }
        field = new Rect(b.min.x, b.min.z, b.size.x, b.size.z);
    }

    static void CollectExisting()
    {
        // The field and a walking margin around it
        Reserve(field.center.x, field.center.y, Mathf.Max(field.width, field.height) * 0.5f + 1.6f);

        var ws = GameObject.Find("World Structures");
        foreach (Transform t in ws.transform) AddFootprints(t, 0);

        // The player's start
        var player = Object.FindFirstObjectByType<PlayerController>();
        if (player != null) Reserve(player.transform.position.x, player.transform.position.z, 1.5f);
    }

    static void AddFootprints(Transform t, int depth)
    {
        if (t.name == "Grass Ground") return;
        if (t.name == "Scenery" && depth == 0)
        {
            foreach (Transform c in t) AddFootprints(c, 1);
            return;
        }
        Bounds b = Synty.BoundsOf(t.gameObject);
        float r = Mathf.Max(b.extents.x, b.extents.z);
        if (t.name.Contains("Tree_Large")) r = 2.5f;          // big trees: only the trunk area matters
        else if (t.name.Contains("Tree")) r = Mathf.Min(r, 1.4f);
        if (t.GetComponent<Npc>() != null) r = 1.8f;
        Reserve(b.center.x, b.center.z, Mathf.Max(0.4f, r));
    }

    /// <summary>Two fixes to the existing scenery: a smaller silo, and border trees at forest size.</summary>
    static void FixExisting()
    {
        var ws = GameObject.Find("World Structures");
        foreach (var tr in ws.GetComponentsInChildren<Transform>(true))
        {
            if (!PrefabUtility.IsAnyPrefabInstanceRoot(tr.gameObject)) continue;
            if (tr.name == "SM_Bld_Silo_01" && tr.localScale.x > 0.45f)
            {
                Undo.RecordObject(tr, "Silo size");
                tr.localScale = Vector3.one * 0.42f;
            }
            else if (tr.name.StartsWith("SM_Generic_Tree_0") && tr.localScale.x < 1f)
            {
                Undo.RecordObject(tr, "Tree size");
                tr.localScale *= 2.1f;
            }
        }
    }

    // ------------------------------------------------------------------ sky, ground, light

    static void BuildSkyAndGround()
    {
        var g = Group("Ground & Sky");

        // Grass: a soft hand-painted noise instead of a flat colour, on the existing ground and a much larger outer ground
        var grassTex = MakeNoiseTexture("FarmGrass", 512, new Color(0.24f, 0.37f, 0.15f), new Color(0.37f, 0.5f, 0.22f), 0.03f, false);
        var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/FarmGrass.mat");
        if (grass != null)
        {
            Undo.RecordObject(grass, "Grass");
            grass.SetTexture("_BaseMap", grassTex);
            grass.SetTextureScale("_BaseMap", new Vector2(20f, 20f));
            grass.SetColor("_BaseColor", Color.white);
            grass.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(grass);
        }

        var outerMat = LoadOrCreateMaterial(GenFolder + "/OuterGrass.mat");
        outerMat.SetTexture("_BaseMap", grassTex);
        outerMat.SetTextureScale("_BaseMap", new Vector2(90f, 90f));
        outerMat.SetColor("_BaseColor", new Color(0.95f, 0.97f, 0.95f));
        outerMat.SetFloat("_Smoothness", 0.05f);
        EditorUtility.SetDirty(outerMat);

        // The scene's original 10 x 10 m plane would show the grass texture at the wrong size: keep its collider, hide it
        var plane = GameObject.Find("Plane");
        if (plane != null && plane.transform.parent == null)
        {
            var pr = plane.GetComponent<Renderer>();
            if (pr != null) { Undo.RecordObject(pr, "Plane"); pr.enabled = false; }
        }

        var outer = GameObject.CreatePrimitive(PrimitiveType.Plane);
        outer.name = "Outer Ground";
        outer.transform.SetParent(g, false);
        outer.transform.position = new Vector3(0f, -0.06f, 10f);
        outer.transform.localScale = new Vector3(70f, 1f, 70f);   // 700 m
        outer.GetComponent<Renderer>().sharedMaterial = outerMat;

        // Sky: procedural sky with a warmer horizon, matching fog, three-colour ambient (Ambience.cs tints these by time of day)
        var sky = LoadOrCreateMaterial(GenFolder + "/FarmSky.mat", "Skybox/Procedural");
        sky.SetFloat("_SunDisk", 2f);
        sky.DisableKeyword("_SUNDISK_NONE");
        sky.DisableKeyword("_SUNDISK_SIMPLE");
        sky.EnableKeyword("_SUNDISK_HIGH_QUALITY");
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 0.85f);
        sky.SetColor("_SkyTint", new Color(0.52f, 0.62f, 0.8f));
        sky.SetColor("_GroundColor", new Color(0.55f, 0.62f, 0.5f));
        sky.SetFloat("_Exposure", 1.2f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 70f;
        RenderSettings.fogEndDistance = 260f;
        RenderSettings.fogColor = new Color(0.74f, 0.82f, 0.88f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.5f);
        RenderSettings.ambientGroundColor = new Color(0.32f, 0.31f, 0.26f);

        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
        {
            if (l.type != LightType.Directional) continue;
            Undo.RecordObject(l, "Sun");
            l.color = new Color(1f, 0.95f, 0.86f);
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.85f;
            RenderSettings.sun = l;
            break;
        }

        // Time-of-day ambience (ambient light, fog colour, drifting clouds) is driven by this component at runtime
        var amb = new GameObject("Ambience");
        amb.transform.SetParent(g, false);
        amb.AddComponent<Ambience>();
    }

    // ------------------------------------------------------------------ paths

    static void BuildPaths()
    {
        var g = Group("Paths");
        float fx0 = field.xMin, fx1 = field.xMax, fz0 = field.yMin, fz1 = field.yMax;
        float fcx = field.center.x;

        // Yard in front of the shop and shipping bin (where Mira and Old Tom stand)
        var shop = GameObject.Find("Shop Stall");
        var bin = GameObject.Find("Shipping Bin");
        Vector3 yard = new Vector3(fcx, 0f, fz0 - 5f);
        if (shop != null && bin != null) yard = (shop.transform.position + bin.transform.position) * 0.5f + new Vector3(0f, 0f, -1.6f);
        Blob(g, "Yard", yard, 4.3f, 3.6f);
        Reserve(yard.x, yard.z, 3.8f);

        // Main road: from the south edge of the world up to the yard, bending west round the big trees
        Path(g, "Road", 3.0f,
            new Vector3(-8f, 0f, -75f), new Vector3(-6.8f, 0f, -45f), new Vector3(-4.6f, 0f, -28f),
            new Vector3(-1.6f, 0f, -18f), new Vector3(yard.x - 0.4f, 0f, -11.5f), new Vector3(yard.x, 0f, yard.z - 2f));

        // Field to the farmhouse porch
        var house = GameObject.Find("SM_Bld_Farmhouse_01");
        Vector3 porch = new Vector3(fx0 - 7f, 0f, fz1 + 8f);
        if (house != null) { Bounds hb = Synty.BoundsOf(house); porch = new Vector3(hb.center.x, 0f, hb.min.z - 0.4f); }
        Path(g, "Path House", 1.8f,
            new Vector3(fx0 - 0.9f, 0f, fz0 + 1.1f), new Vector3(fx0 - 2.1f, 0f, fz1 + 1.9f),
            new Vector3(porch.x + 1.4f, 0f, porch.z - 3.8f),
            new Vector3(porch.x, 0f, porch.z - 2.5f), new Vector3(porch.x, 0f, porch.z + 0.2f));

        // Field to the barn door
        var barn = GameObject.Find("SM_Bld_Barn_01");
        Vector3 barnDoor = new Vector3(fx1 + 7f, 0f, fz1 + 7f);
        if (barn != null) { Bounds bb = Synty.BoundsOf(barn); barnDoor = new Vector3(bb.center.x, 0f, bb.min.z - 0.3f); }
        Path(g, "Path Barn", 1.8f,
            new Vector3(fx1 + 0.6f, 0f, fz1 - 0.4f), new Vector3(fx1 + 2.2f, 0f, fz1 + 1.4f),
            new Vector3(Mathf.Lerp(fx1 + 2.2f, barnDoor.x, 0.55f), 0f, Mathf.Lerp(fz1 + 1.4f, barnDoor.z, 0.65f)),
            new Vector3(barnDoor.x, 0f, barnDoor.z));

        // Yard to the field's south edge
        Path(g, "Path Field", 1.8f, new Vector3(yard.x - 1.2f, 0f, yard.z + 2.2f), new Vector3(fcx - 0.6f, 0f, fz0 - 0.9f));

        // Pond spur and the walk round the pond to the orchard
        var pond = GameObject.Find("Pond");
        Vector3 pc = pond != null ? pond.transform.position : new Vector3(fx0 - 5.5f, 0f, field.center.y);
        float pr = 3f;
        if (pond != null) { var sc = pond.GetComponent<SphereCollider>(); if (sc != null) pr = sc.radius - 0.8f; }
        Path(g, "Path Pond", 1.5f, new Vector3(fx0 - 0.9f, 0f, fz0 + 0.9f), new Vector3(pc.x + pr + 0.6f, 0f, pc.z - 0.6f));
        Path(g, "Path Orchard", 1.6f,
            new Vector3(fx0 - 1.0f, 0f, fz0 + 0.6f), new Vector3(pc.x + pr * 0.6f, 0f, pc.z - pr - 1.6f),
            new Vector3(pc.x - pr, 0f, pc.z - pr - 2.0f), new Vector3(-17.5f, 0f, pc.z - pr - 2.6f), new Vector3(-20.5f, 0f, pc.z - pr - 2.2f));

        // Field to the wheat field gate
        Path(g, "Path Wheat", 1.6f,
            new Vector3(fx1 + 0.6f, 0f, fz0 + 0.2f), new Vector3(fx1 + 5.2f, 0f, fz0 - 0.7f),
            new Vector3(fx1 + 9.7f, 0f, fz0 - 1.3f), new Vector3(WheatMin.x - 0.6f, 0f, WheatGateZ));
    }

    /// <summary>A dirt ribbon along a smooth curve through the given points. Also reserves the space so props keep off it.</summary>
    static void Path(Transform parent, string name, float width, params Vector3[] pts)
    {
        var samples = new List<Vector3>();
        for (int i = 0; i < pts.Length - 1; i++)
        {
            Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Length - 1, i + 2)];
            int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(p1, p2) / 0.5f));
            for (int s = 0; s < steps; s++) samples.Add(CatmullRom(p0, p1, p2, p3, s / (float)steps));
        }
        samples.Add(pts[pts.Length - 1]);

        float y = 0.02f + pathIndex * 0.004f;
        pathIndex++;
        float seed = R(0f, 100f);
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float along = 0f;
        for (int i = 0; i < samples.Count; i++)
        {
            Vector3 p = samples[i];
            Vector3 dir = (i < samples.Count - 1 ? samples[i + 1] - p : p - samples[i - 1]); dir.y = 0f;
            dir.Normalize();
            Vector3 side = new Vector3(dir.z, 0f, -dir.x);
            if (i > 0) along += Vector3.Distance(samples[i - 1], p);
            // Rounded, slightly wobbly edges; ends taper so paths blend into each other
            float taper = Mathf.Clamp01(Mathf.Min(along, TotalLength(samples) - along) / 0.8f);
            taper = 0.55f + 0.45f * taper;
            float wl = width * 0.5f * taper * (0.88f + 0.24f * Mathf.PerlinNoise(seed, along * 0.35f));
            float wr = width * 0.5f * taper * (0.88f + 0.24f * Mathf.PerlinNoise(seed + 50f, along * 0.35f));
            verts.Add(new Vector3(p.x, y, p.z) + side * wl);
            verts.Add(new Vector3(p.x, y, p.z) - side * wr);
            uvs.Add(new Vector2(0f, along / 2f));
            uvs.Add(new Vector2(width / 2f, along / 2f));
            if (i > 0)
            {
                int a = verts.Count - 4;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 1); tris.Add(a + 3); tris.Add(a + 2);
            }
            if (i % 2 == 0) Reserve(p.x, p.z, width * 0.5f + 0.3f);
        }
        MeshObject(parent, name, verts, uvs, tris, pathMat);

        // Soften the edges: pebbles and tufts of grass along the sides
        var edge = new GameObject(name + " Edges").transform;
        edge.SetParent(parent, false);
        for (int i = 2; i < samples.Count - 2; i += 3)
        {
            if (!Chance(0.45f)) continue;
            Vector3 p = samples[i];
            Vector3 dir = samples[i + 1] - p; dir.y = 0f; dir.Normalize();
            Vector3 side = new Vector3(dir.z, 0f, -dir.x) * (Chance(0.5f) ? 1f : -1f);
            Vector3 q = p + side * (width * 0.5f + R(0.05f, 0.35f));
            string n = Chance(0.55f) ? Pick(new[] { "SM_Generic_Grass_Patch_01", "SM_Generic_Grass_Patch_03" }) : Pick(new[] { "SM_Env_Pebbles_01", "SM_Env_Pebbles_03", "SM_Generic_Small_Rocks_03" });
            Put(edge, n, q.x, q.z, R(0f, 360f), S * R(0.8f, 1.2f), false);
        }
    }

    static float TotalLength(List<Vector3> s)
    {
        float l = 0f;
        for (int i = 1; i < s.Count; i++) l += Vector3.Distance(s[i - 1], s[i]);
        return l;
    }

    static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return 0.5f * ((2f * p1) + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
    }

    /// <summary>A rounded patch of dirt (rx by rz metres) with a wobbly edge.</summary>
    static void Blob(Transform parent, string name, Vector3 c, float rx, float rz, float y = 0.018f, float square = 0f)
    {
        var verts = new List<Vector3> { new Vector3(c.x, y, c.z) };
        var uvs = new List<Vector2> { new Vector2(c.x / 2f, c.z / 2f) };
        var tris = new List<int>();
        int n = 40;
        float seed = R(0f, 100f);
        for (int i = 0; i < n; i++)
        {
            float a = i / (float)n * Mathf.PI * 2f;
            float k = 0.88f + 0.24f * Mathf.PerlinNoise(seed + Mathf.Cos(a) * 1.5f, seed + Mathf.Sin(a) * 1.5f);
            float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
            // square > 0 pushes the ellipse towards a rounded rectangle
            float sq = Mathf.Lerp(1f, 1f / Mathf.Max(Mathf.Abs(ca), Mathf.Abs(sa)), square);
            Vector3 p = new Vector3(c.x + ca * rx * k * sq, y, c.z + sa * rz * k * sq);
            verts.Add(p);
            uvs.Add(new Vector2(p.x / 2f, p.z / 2f));
            tris.Add(0); tris.Add(1 + (i + 1) % n); tris.Add(1 + i);
        }
        MeshObject(parent, name, verts, uvs, tris, pathMat);
    }

    static void MeshObject(Transform parent, string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris, Material mat)
    {
        var mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = GenFolder + "/Mesh_" + name.Replace(' ', '_') + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    // ------------------------------------------------------------------ farm entrance

    static void BuildEntrance()
    {
        var g = Group("Entrance");
        // Ranch sign over the road, with the property fence running off either side
        float z = -15.5f;
        float roadX = RoadX(z);
        float yaw = Mathf.Atan2(RoadX(z + 1f) - RoadX(z - 1f), 2f) * Mathf.Rad2Deg;
        Put(g, "SM_Prop_Ranch_Sign_01", roadX, z, yaw, S, true);
        Fence(g, "SM_Prop_Fence_Wood_01", new Vector3(roadX - 2.6f, 0f, z), new Vector3(BX0 + 0.6f, 0f, z - 2.2f), S);
        Fence(g, "SM_Prop_Fence_Wood_01", new Vector3(roadX + 2.6f, 0f, z), new Vector3(BX1 - 0.6f, 0f, z - 0.8f), S);
        Put(g, "SM_Prop_LetterBox_Signal_Flag_01", roadX + 2.4f, z + 1.4f, 180f, S, true);
        Put(g, "SM_Prop_SignPost_02", roadX - 2.2f, z + 2.6f, 160f, S, true);
        Put(g, "SM_Env_Flowers_01", roadX - 3.2f, z + 1.2f, R(0f, 360f), S, false);
        Put(g, "SM_Env_Flowers_02", roadX + 3.4f, z + 1.1f, R(0f, 360f), S, false);

        // Where the road leaves the map: a road block and a sign to town
        float zb = -24.5f;
        Put(g, "SM_Prop_Horse_Jump_02", RoadX(zb), zb, 0f, S * 1.2f, true);
        Put(g, "SM_Prop_SignPost_02", RoadX(zb) + 2.4f, zb + 1.2f, 200f, S * 1.2f, true);
        Put(g, "SM_Prop_Hay_Bale_Square_01", RoadX(zb) - 2.3f, zb - 0.4f, 12f, S, true);

    }

    static float RoadX(float z)
    {
        // Same bend as the Road path (piecewise linear is close enough for props)
        float[] zs = { -75f, -45f, -28f, -18f, -11.5f, -7.5f };
        float[] xs = { -8f, -6.8f, -4.6f, -1.6f, 1.4f, 1.8f };
        if (z <= zs[0]) return xs[0];
        for (int i = 0; i < zs.Length - 1; i++)
            if (z <= zs[i + 1]) return Mathf.Lerp(xs[i], xs[i + 1], (z - zs[i]) / (zs[i + 1] - zs[i]));
        return xs[xs.Length - 1];
    }

    // ------------------------------------------------------------------ the field

    static void BuildFieldFrame()
    {
        var g = Group("Field Frame");
        // A worked-soil border round the plots, with a post at each corner (no fence, so the field stays open on every side)
        Blob(g, "Field Soil", new Vector3(field.center.x, 0f, field.center.y), field.width * 0.5f + 1.0f, field.height * 0.5f + 1.0f, 0.016f, 0.25f);
        float m = 0.75f;
        float x0 = field.xMin - m, x1 = field.xMax + m, z0 = field.yMin - m, z1 = field.yMax + m;
        foreach (var c in new[] { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) })
            Put(g, "SM_Prop_Fence_Wood_Round_Pole_01", c.x, c.y, R(0f, 90f), S, true);
        Put(g, "SM_Prop_Tool_Bucket_01", x0 - 0.4f, z0 - 0.3f, 30f, S, true);
        Put(g, "SM_Prop_GrainBag_01", x0 - 0.5f, z1 + 0.2f, 200f, S, true);
        Put(g, "SM_Prop_Tool_Rake_01", x1 + 0.4f, z1 + 0.5f, 80f, S, false);
    }

    // ------------------------------------------------------------------ farmhouse

    static void BuildFrontGarden()
    {
        var house = GameObject.Find("SM_Bld_Farmhouse_01");
        if (house == null) return;
        var g = Group("Farmhouse Garden");
        Bounds hb = Synty.BoundsOf(house);
        float front = hb.min.z - 2.2f;
        float doorX = hb.center.x;

        // White picket fence along the front garden, open at the path
        Fence(g, "SM_Prop_Fence_Painted_01", new Vector3(hb.min.x - 0.6f, 0, front), new Vector3(doorX - 1.1f, 0, front), S);
        Fence(g, "SM_Prop_Fence_Painted_01", new Vector3(doorX + 1.1f, 0, front), new Vector3(hb.max.x + 0.6f, 0, front), S);
        Fence(g, "SM_Prop_Fence_Painted_01", new Vector3(hb.min.x - 0.6f, 0, front), new Vector3(hb.min.x - 0.6f, 0, hb.min.z + 3f), S);

        // Flower beds inside the fence
        for (float x = hb.min.x + 0.2f; x < hb.max.x - 0.2f; x += 1.1f)
        {
            if (Mathf.Abs(x - doorX) < 1.6f) continue;
            Put(g, Pick(new[] { "SM_Env_Flowers_01", "SM_Env_Flowers_02", "SM_Env_Flowers_03" }), x + R(-0.2f, 0.2f), front + 0.7f + R(-0.15f, 0.15f), R(0f, 360f), S * R(0.9f, 1.15f), false);
        }
        foreach (float x in new[] { doorX - 1.5f, doorX + 1.5f })
            Put(g, "SM_Prop_Pot_01", x, front + 0.35f, R(0f, 360f), S * 1.6f, true);
        // Sunflowers along the side of the house
        for (float z = hb.min.z + 0.5f; z < hb.max.z - 1f; z += 0.8f)
            Put(g, Pick(new[] { "SM_Prop_Sunflower_01", "SM_Prop_Sunflower_02" }), hb.min.x - 0.3f, z + R(-0.1f, 0.1f), R(0f, 360f), R(0.95f, 1.15f), false);
        Reserve(doorX, front + 0.6f, 1.2f);
        Reserve(hb.center.x, hb.center.z, Mathf.Max(hb.extents.x, hb.extents.z) + 1.5f);

        // Well, clothesline and a log pile by the house
        Put(g, "SM_Prop_Well_01", hb.min.x - 3.8f, hb.min.z - 1.5f, 20f, S * 1.1f, true, 1.4f);
        Put(g, "SM_Prop_Tool_Bucket_01", hb.min.x - 2.9f, hb.min.z - 2.3f, 0f, S, true);
        Put(g, "SM_Prop_ClothesLine_02", hb.min.x - 2.5f, hb.max.z + 1.6f, 0f, S * 1.1f, true, 2f);
        Put(g, "SM_Prop_Wood_Stack_01", hb.max.x + 1.3f, hb.center.z - 0.5f, 90f, S * 1.2f, true, 1.2f);
        Put(g, "SM_Prop_Wood_Stack_02", hb.max.x + 1.4f, hb.center.z + 1.2f, 90f, S * 1.2f, true);
        Put(g, "SM_Generic_TreeStump_01", hb.max.x + 2.6f, hb.center.z - 2.2f, 0f, 1.3f, true, 0.8f);
        Put(g, "SM_Prop_Tool_Axe_01", hb.max.x + 2.6f, hb.center.z - 1.6f, 60f, S, false);
        Put(g, "SM_Prop_Chair_Rocking_01", doorX + 2.8f, hb.min.z - 1.0f, 200f, S, true);

        // Kitchen garden west of the house
        float vx = hb.min.x - 8.5f, vz = hb.center.z - 1.5f;
        string[] rows = { "SM_Env_Vege_Rows_01", "SM_Env_Vege_Rows_02", "SM_Env_Vege_Rows_03" };
        for (int i = 0; i < 3; i++)
            for (int j = 0; j < 2; j++)
                Put(g, rows[(i + j) % 3], vx + i * 2.8f, vz + j * 2.9f, 0f, S, false, 1.8f);
        Fence(g, "SM_Prop_Fence_Wood_02", new Vector3(vx - 1.8f, 0, vz - 1.9f), new Vector3(vx + 7.4f, 0, vz - 1.9f), S, new Vector2(4.6f, 1.6f));
        Fence(g, "SM_Prop_Fence_Wood_02", new Vector3(vx - 1.8f, 0, vz + 4.8f), new Vector3(vx + 7.4f, 0, vz + 4.8f), S);
        Fence(g, "SM_Prop_Fence_Wood_02", new Vector3(vx - 1.8f, 0, vz - 1.9f), new Vector3(vx - 1.8f, 0, vz + 4.8f), S);
        Put(g, "SM_Prop_Scarecrow_01", vx + 2.8f, vz + 1.45f, 160f, S, true);
        Put(g, "SM_Prop_Wheelbarrow_01", vx + 6.9f, vz - 2.4f, 120f, S, true, 1f);
    }

    // ------------------------------------------------------------------ barn

    static void BuildBarnyard()
    {
        var barn = GameObject.Find("SM_Bld_Barn_01");
        if (barn == null) return;
        var g = Group("Barnyard");
        Bounds bb = Synty.BoundsOf(barn);
        Reserve(bb.center.x, bb.center.z, Mathf.Max(bb.extents.x, bb.extents.z) + 1f);
        float door = bb.center.x, front = bb.min.z;

        Put(g, "SM_Veh_TractorOld_01", bb.max.x + 2.8f, front - 2.5f, 205f, S * 1.25f, true, 2.2f);
        Put(g, "SM_Prop_Hay_Pile_01", bb.min.x + 1.2f, front - 1.4f, 30f, S, true, 1.2f);
        Put(g, "SM_Prop_GrainBag_01", door - 2.2f, front - 0.6f, 10f, S, true);
        Put(g, "SM_Prop_GrainBag_Open_01", door - 2.9f, front - 0.8f, 200f, S, true);
        Put(g, "SM_Prop_Crate_01", door + 2.3f, front - 0.6f, 15f, S, true);
        Put(g, "SM_Prop_Crate_01", door + 2.4f, front - 0.6f + 0.0f, 40f, S * 0.8f, true);
        Put(g, "SM_Prop_Barrel_01", door + 3.3f, front - 0.7f, 0f, S, true);
        Put(g, "SM_Prop_Tool_Pitchfork_01", door - 3.5f, front - 0.3f, 90f, S, true);
        Put(g, "SM_Prop_Rusted_Drum_01", bb.max.x + 0.8f, front + 1.5f, 0f, S, true);
        Put(g, "SM_Prop_Tyre_01", bb.max.x + 1.0f, front + 3.0f, 30f, S, true);

        // Water trough by the animal pen
        var pen = GameObject.Find("Animal Pen");
        if (pen != null)
        {
            Vector3 p = pen.transform.position;
            Put(g, "SM_Prop_Trough_01", p.x + AnimalManager.PenRadius + 1.7f, p.z, 90f, S, true, 1f);
            Put(g, "SM_Prop_Hay_Bale_Square_02", p.x - AnimalManager.PenRadius - 1.9f, p.z + 1.2f, 80f, S, true, 1f);
        }

        // Shelter with hay behind the barn
        Put(g, "SM_Bld_Shelter_01", bb.max.x + 4.5f, bb.max.z + 3f, 180f, S, true, 2.4f);
        Put(g, "SM_Prop_Hay_Bale_Square_03", bb.max.x + 4.5f, bb.max.z + 3.2f, 0f, S, true);
    }

    // ------------------------------------------------------------------ wheat field

    static readonly Vector2 WheatMin = new Vector2(17.5f, -8.5f);
    static readonly Vector2 WheatMax = new Vector2(31f, 5.5f);
    const float WheatGateZ = -1.5f;

    static void BuildWheatField()
    {
        var g = Group("Wheat Field");
        float x0 = WheatMin.x, x1 = WheatMax.x, z0 = WheatMin.y, z1 = WheatMax.y;

        // Wire fence with a gate facing the farm
        float gateAt = WheatGateZ - z0;
        Fence(g, "SM_Prop_Fence_Wire_01", new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), S, new Vector2(gateAt, 2.4f));
        Fence(g, "SM_Prop_Fence_Wire_01", new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), S);
        Fence(g, "SM_Prop_Fence_Wire_01", new Vector3(x1, 0, z1), new Vector3(x1, 0, z0), S);
        Fence(g, "SM_Prop_Fence_Wire_01", new Vector3(x1, 0, z0), new Vector3(x0, 0, z0), S);
        Put(g, "SM_Prop_Fence_Wire_Gate_01", x0 - 0.9f, WheatGateZ + 1.6f, 70f, S, true);
        Put(g, "SM_Prop_Sign_Veges_01", x0 - 1.2f, WheatGateZ - 1.9f, 250f, S, true);

        // Rows of wheat, with a tractor track down the middle and a corner already harvested
        for (float x = x0 + 1.0f; x < x1 - 0.6f; x += 0.95f)
        {
            for (float z = z0 + 1.0f; z < z1 - 0.6f; z += 0.85f)
            {
                if (Mathf.Abs(z - WheatGateZ) < 1.0f) continue;   // track
                float jx = x + R(-0.15f, 0.15f), jz = z + R(-0.12f, 0.12f);
                bool cut = jx > x1 - 4.5f && jz < z0 + 4f;
                string n = cut ? Pick(new[] { "SM_Prop_Plant_Wheat_Cut_01", "SM_Prop_Plant_Wheat_Cut_02" })
                               : Pick(new[] { "SM_Prop_Plant_Wheat_Optimised_03", "SM_Prop_Plant_Wheat_Optimised_04", "SM_Prop_Plant_Wheat_Optimised_04" });
                Put(g, n, jx, jz, R(0f, 360f), S * R(0.95f, 1.15f), false);
            }
        }
        Put(g, "SM_Prop_Hay_Bale_Round_01", x1 - 2.2f, z0 + 1.6f, 30f, S, true);
        Put(g, "SM_Prop_Hay_Bale_Round_01", x1 - 3.6f, z0 + 2.4f, 75f, S, true);
        Reserve((x0 + x1) * 0.5f, (z0 + z1) * 0.5f, Mathf.Max(x1 - x0, z1 - z0) * 0.5f + 1.5f);

        // Windmill landmark north of the field
        Put(g, "SM_Prop_Windmill_01", x0 + 5.5f, z1 + 4.5f, 200f, S * 1.1f, true, 2.6f);
    }

    // ------------------------------------------------------------------ orchard

    static void BuildOrchard()
    {
        var g = Group("Orchard");
        string[] trees = { "SM_Env_Tree_Apple_Grown_01", "SM_Env_Tree_Pear_Grown_01", "SM_Env_Tree_Peach_Grown_01", "SM_Env_Tree_Plum_Grown_01", "SM_Env_Tree_Orange_Grown_01" };
        float x0 = -31f, z0 = -13f;
        for (int i = 0; i < 4; i++)
        {
            for (int j = 0; j < 4; j++)
            {
                float x = x0 + i * 4.4f + R(-0.3f, 0.3f), z = z0 + j * 4.2f + R(-0.3f, 0.3f);
                TryPut(g, trees[(i + j * 2) % trees.Length], x, z, R(0f, 360f), 0.75f * R(0.9f, 1.1f), true, 1.4f);
            }
        }
        TryPut(g, "SM_Prop_Sign_Apples_01", -17.4f, -6.2f, 270f, S, true, 0.5f);
        for (int k = 0; k < 4; k++)
            TryPut(g, "SM_Prop_Beehive_0" + (1 + k % 3), -26f + k * 1.6f, -14.8f + R(-0.2f, 0.2f), R(-15f, 15f), S, true, 0.6f);
        TryPut(g, "SM_Prop_Box_Apple_01", -16.8f, -7.6f, 20f, S, true, 0.5f);
        TryPut(g, "SM_Prop_Box_Apple_02", -16.4f, -8.4f, 70f, S, true, 0.5f);
        TryPut(g, "SM_Prop_Table_01", -16.2f, -10.2f, 0f, S, true, 1f);
        // Wild flowers for the bees
        for (int k = 0; k < 14; k++)
            TryPut(g, Pick(new[] { "SM_Env_Flowers_01", "SM_Env_Flowers_02", "SM_Env_Flowers_03" }), R(-30f, -19f), R(-16f, -13.5f), R(0f, 360f), S * R(0.9f, 1.3f), false, 0.3f);
    }

    // ------------------------------------------------------------------ pond

    static void BuildPond()
    {
        var pond = GameObject.Find("Pond");
        if (pond == null) return;
        var g = Group("Pond Details");
        Vector3 c = pond.transform.position;
        float r = 3f;
        var sc = pond.GetComponent<SphereCollider>();
        if (sc != null) { c = pond.transform.TransformPoint(sc.center); r = sc.radius - 0.8f; }

        // Stones and reeds round the bank (not on the east side where the player fishes)
        for (int i = 0; i < 16; i++)
        {
            float a = i / 16f * 360f + R(-8f, 8f);
            if (a < 50f || a > 320f) continue;
            Vector3 p = c + Quaternion.Euler(0f, a, 0f) * Vector3.right * (r + R(0.1f, 0.5f));
            string n = i % 3 == 0 ? "SM_Env_Reeds_03" : Pick(new[] { "SM_Env_Pebbles_01", "SM_Env_Pebbles_03", "SM_Generic_Small_Rocks_02" });
            Put(g, n, p.x, p.z, R(0f, 360f), S * R(0.9f, 1.2f), false);
        }
        Put(g, "SM_Env_Lillypads_02", c.x - r * 0.35f, c.z + r * 0.3f, R(0f, 360f), S, false);
        // A bench to sit and watch the water
        Put(g, "SM_Prop_Bench_01", c.x - r - 1.5f, c.z, 90f, S * 1.2f, true, 1f);
        Put(g, "SM_Prop_Tool_Bucket_01", c.x - r - 1.4f, c.z + 1.4f, 0f, S, true);
        Reserve(c.x, c.z, r + 1f);
    }

    // ------------------------------------------------------------------ north meadow

    static void BuildNorthMeadow()
    {
        var g = Group("North Meadow");
        // Freshly baled hay
        for (int i = 0; i < 7; i++)
            TryPut(g, Pick(new[] { "SM_Prop_Hay_Bale_Round_01", "SM_Prop_Hay_Bale_Round_02" }), R(-12f, 10f), R(27f, 37f), R(0f, 360f), S, true, 1.6f);
        TryPut(g, "SM_Prop_Truck_Rusted_01", -24f, 31f, 125f, S * 1.1f, true, 3f);
        TryPut(g, "SM_Generic_TreeDead_01", -26.5f, 34.5f, 40f, 1.3f, true, 1.2f);
        TryPut(g, "SM_Bld_Greenhouse_01", -21f, 22f, 90f, S, true, 3.2f);
        TryPut(g, "SM_Prop_PlantBox_Large_01", -17.5f, 20f, 0f, S, true, 1f);
        TryPut(g, "SM_Prop_Wheelbarrow_Metal_01", -17.6f, 23.8f, 210f, S, true, 0.8f);
    }

    // ------------------------------------------------------------------ forest edge and world bounds

    const float BX0 = -35f, BX1 = 35f, BZ0 = -22.5f, BZ1 = 41f;

    static void BuildForestAndBounds()
    {
        var g = Group("Forest");
        string[] trees = { "SM_Generic_Tree_01", "SM_Generic_Tree_02", "SM_Generic_Tree_03", "SM_Generic_Tree_04" };

        // Dense ring of trees outside the playable area, with big tree clumps further out
        for (float x = -66f; x <= 66f; x += 5f)
        {
            for (float z = -58f; z <= 75f; z += 5f)
            {
                float jx = x + R(-1.6f, 1.6f), jz = z + R(-1.6f, 1.6f);
                bool inside = jx > BX0 - 0.5f && jx < BX1 + 0.5f && jz > BZ0 - 0.5f && jz < BZ1 + 0.5f;
                if (inside) continue;
                if (jz < BZ0 && Mathf.Abs(jx - RoadX(jz)) < 3.2f) continue;      // keep the road open
                float edge = Mathf.Max(Mathf.Max(BX0 - jx, jx - BX1), Mathf.Max(BZ0 - jz, jz - BZ1));
                if (edge > 12f && Chance(0.12f))
                {
                    Put(g, Pick(new[] { "SM_Generic_Tree_Patch_01", "SM_Generic_Tree_Patch_02" }), jx, jz, R(0f, 360f), R(0.8f, 1.05f), true);
                    continue;
                }
                if (Chance(edge > 18f ? 0.45f : 0.1f)) continue;
                string n = Chance(0.04f) ? "SM_Generic_TreeDead_01" : Pick(trees);
                Put(g, n, jx, jz, R(0f, 360f), R(1.5f, 2.4f), true);
                if (Chance(0.25f))
                    Put(g, Pick(new[] { "SM_Generic_Grass_Patch_02", "SM_Generic_Grass_Patch_03", "SM_Prop_Plant_Ground_01_L" }), jx + R(-1.5f, 1.5f), jz + R(-1.5f, 1.5f), R(0f, 360f), S * 1.3f, false);
            }
        }

        // A few groves inside the playable area to break up the open grass
        Grove(g, trees, -29f, 33f, 4.5f, 7);
        Grove(g, trees, 29f, 36f, 4.5f, 6);
        Grove(g, trees, -30f, -18f, 3.5f, 5);
        Grove(g, trees, 30f, -17f, 3.5f, 5);
        Grove(g, trees, 32f, 14f, 3f, 4);

        // Invisible walls so the player can't walk off the world
        var walls = new GameObject("World Bounds").transform;
        walls.SetParent(root, false);
        Wall(walls, new Vector3((BX0 + BX1) * 0.5f, 1.5f, BZ0), new Vector3(BX1 - BX0 + 2f, 3f, 1f));
        Wall(walls, new Vector3((BX0 + BX1) * 0.5f, 1.5f, BZ1), new Vector3(BX1 - BX0 + 2f, 3f, 1f));
        Wall(walls, new Vector3(BX0, 1.5f, (BZ0 + BZ1) * 0.5f), new Vector3(1f, 3f, BZ1 - BZ0 + 2f));
        Wall(walls, new Vector3(BX1, 1.5f, (BZ0 + BZ1) * 0.5f), new Vector3(1f, 3f, BZ1 - BZ0 + 2f));
    }

    static void Grove(Transform g, string[] trees, float cx, float cz, float r, int n)
    {
        for (int i = 0; i < n; i++)
        {
            Vector2 o = Random2(r);
            TryPut(g, Pick(trees), cx + o.x, cz + o.y, R(0f, 360f), R(1.3f, 2f), true, 1.1f);
        }
        for (int i = 0; i < n; i++)
        {
            Vector2 o = Random2(r + 1.5f);
            TryPut(g, Pick(new[] { "SM_Generic_Grass_Patch_02", "SM_Generic_Grass_Patch_03", "SM_Env_Flowers_03", "SM_Prop_Plant_Ground_02_L" }), cx + o.x, cz + o.y, R(0f, 360f), S * R(1f, 1.4f), false, 0.4f);
        }
    }

    static Vector2 Random2(float r)
    {
        float a = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(0f, 1f)) * r;
        return new Vector2(Mathf.Cos(a) * d, Mathf.Sin(a) * d);
    }

    static void Wall(Transform parent, Vector3 center, Vector3 size)
    {
        var w = new GameObject("Wall");
        w.transform.SetParent(parent, false);
        w.transform.position = center;
        w.AddComponent<BoxCollider>().size = size;
    }

    // ------------------------------------------------------------------ small things everywhere

    static void BuildScatter()
    {
        var g = Group("Meadow Scatter");
        // Flower clusters
        for (int i = 0; i < 40; i++)
        {
            float cx = R(BX0 + 2f, BX1 - 2f), cz = R(BZ0 + 2f, BZ1 - 2f);
            int n = rng.Next(2, 6);
            for (int k = 0; k < n; k++)
                TryPut(g, Pick(new[] { "SM_Env_Flowers_01", "SM_Env_Flowers_02", "SM_Env_Flowers_03" }), cx + R(-1.2f, 1.2f), cz + R(-1.2f, 1.2f), R(0f, 360f), S * R(0.9f, 1.3f), false, 0.35f);
        }
        // Grass tufts and ground plants
        for (int i = 0; i < 170; i++)
            TryPut(g, Pick(new[] { "SM_Generic_Grass_Patch_01", "SM_Generic_Grass_Patch_02", "SM_Generic_Grass_Patch_03", "SM_Prop_Plant_Ground_01_M", "SM_Prop_Plant_Ground_03_M" }),
                R(BX0 + 1f, BX1 - 1f), R(BZ0 + 1f, BZ1 - 1f), R(0f, 360f), S * R(0.9f, 1.4f), false, 0.4f);
        // Rocks
        for (int i = 0; i < 25; i++)
            TryPut(g, Pick(new[] { "SM_Generic_Small_Rocks_01", "SM_Generic_Small_Rocks_02", "SM_Generic_Small_Rocks_04", "SM_Env_Pebbles_02" }),
                R(BX0 + 1f, BX1 - 1f), R(BZ0 + 1f, BZ1 - 1f), R(0f, 360f), S * R(0.9f, 1.6f), false, 0.6f);
        // Stumps
        for (int i = 0; i < 5; i++)
            TryPut(g, Pick(new[] { "SM_Env_Tree_Stump_02", "SM_Env_Tree_Stump_03" }), R(BX0 + 3f, BX1 - 3f), R(BZ0 + 3f, BZ1 - 3f), R(0f, 360f), S * 1.2f, true, 0.8f);

        // (The pack's FX_Pollen_Wind_01 renders as big orange squares in this URP setup, so no pollen.)
    }

    // ------------------------------------------------------------------ hills and clouds on the horizon

    static void BuildDistance()
    {
        var g = Group("Horizon");
        string[] hills = { "SM_Generic_Mountains_Grass_01", "SM_Generic_Mountains_Grass_02", "SM_Generic_Mountains_Soft_01" };
        Vector3 c = new Vector3(0f, 0f, 10f);
        for (int i = 0; i < 22; i++)
        {
            float a = i / 22f * 360f + R(-6f, 6f);
            float d = R(140f, 190f);
            Vector3 p = c + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d;
            bool snow = a > 300f || a < 60f;   // snowy peaks to the north
            string n = snow && Chance(0.5f) ? "SM_Generic_Mountains_Snow_01" : Pick(hills);
            Put(g, n, p.x, p.z, R(0f, 360f), R(4f, 7f), false);
        }

        var clouds = new GameObject("Clouds").transform;
        clouds.SetParent(g, false);
        for (int i = 0; i < 26; i++)
        {
            float x = R(-170f, 170f), z = R(-120f, 180f);
            var cl = Synty.Spawn("SM_Generic_Cloud_0" + (1 + rng.Next(5)), clouds, new Vector3(x, 0f, z), R(-20f, 20f), R(5f, 10f));
            if (cl == null) continue;
            cl.transform.position = new Vector3(x, R(45f, 70f), z);
            foreach (var c2 in cl.GetComponentsInChildren<Collider>()) c2.enabled = false;
            foreach (var r in cl.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cl.AddComponent<CloudDrift>();
        }
    }

    // ------------------------------------------------------------------ assets

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Environment")) AssetDatabase.CreateFolder("Assets", "Environment");
        if (!AssetDatabase.IsValidFolder(GenFolder)) AssetDatabase.CreateFolder("Assets/Environment", "Generated");
        if (!AssetDatabase.IsValidFolder(TexFolder)) AssetDatabase.CreateFolder("Assets/Environment", "Textures");
    }

    static Material LoadOrCreateMaterial(string path, string shader = "Universal Render Pipeline/Lit")
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        var sh = Shader.Find(shader);
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Material MakePathMaterial()
    {
        var tex = MakeNoiseTexture("FarmDirt", 256, new Color(0.42f, 0.31f, 0.21f), new Color(0.6f, 0.47f, 0.32f), 0.06f, true);
        var m = LoadOrCreateMaterial(GenFolder + "/FarmPath.mat");
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", Vector2.one);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.02f);
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Writes a seamless noise texture (two colours, soft blotches, fine grain, optional pebbles) as a PNG and returns it.</summary>
    static Texture2D MakeNoiseTexture(string name, int size, Color dark, Color light, float grain, bool pebbles)
    {
        string path = TexFolder + "/" + name + ".png";
        var rnd = new System.Random(name.GetHashCode());
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        float[][] lattices = { Lattice(rnd, 4), Lattice(rnd, 8), Lattice(rnd, 16), Lattice(rnd, 32) };
        int[] freqs = { 4, 8, 16, 32 };
        float[] amps = { 0.45f, 0.3f, 0.15f, 0.1f };
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float n = 0f;
                for (int o = 0; o < 4; o++) n += amps[o] * Periodic(lattices[o], freqs[o], x / (float)size, y / (float)size);
                n = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.2f) / 0.6f));
                Color c = Color.Lerp(dark, light, n);
                float gr = ((float)rnd.NextDouble() - 0.5f) * 2f * grain;
                c = new Color(c.r + gr, c.g + gr, c.b + gr * 0.6f);
                px[y * size + x] = c;
            }
        }
        if (pebbles)
        {
            for (int k = 0; k < size * size / 220; k++)
            {
                int cx = rnd.Next(size), cy = rnd.Next(size);
                float rad = 1f + (float)rnd.NextDouble() * 2.2f;
                float shade = 0.75f + (float)rnd.NextDouble() * 0.45f;
                for (int dy = -3; dy <= 3; dy++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        if (dx * dx + dy * dy > rad * rad) continue;
                        int ix = (cx + dx + size) % size, iy = (cy + dy + size) % size;
                        Color b = px[iy * size + ix];
                        px[iy * size + ix] = b * shade + new Color(0.05f, 0.05f, 0.05f) * (dy < 0 ? 0f : 1f);
                    }
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null)
        {
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 4;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float[] Lattice(System.Random rnd, int f)
    {
        var a = new float[f * f];
        for (int i = 0; i < a.Length; i++) a[i] = (float)rnd.NextDouble();
        return a;
    }

    static float Periodic(float[] lat, int f, float u, float v)
    {
        float x = u * f, y = v * f;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float tx = x - x0, ty = y - y0;
        tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
        int xa = ((x0 % f) + f) % f, xb = (xa + 1) % f, ya = ((y0 % f) + f) % f, yb = (ya + 1) % f;
        float a = lat[ya * f + xa], b = lat[ya * f + xb], c = lat[yb * f + xa], d = lat[yb * f + xb];
        return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
    }
}
#endif
