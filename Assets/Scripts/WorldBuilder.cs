using UnityEngine;

public static class Util
{
    /// <summary>Colors every renderer under go without creating material copies (works in URP and Built-in).</summary>
    public static void Tint(GameObject go, Color c)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var pb = new MaterialPropertyBlock();
            pb.SetColor("_BaseColor", c);
            pb.SetColor("_Color", c);
            r.SetPropertyBlock(pb);
        }
    }
}

/// <summary>
/// Places the bed, shipping bin, shop stall, animal pen and villagers near the farm plots using simple
/// placeholder shapes. Replace these with your own prefabs later.
/// </summary>
public static class WorldBuilder
{
    public static void Build()
    {
        var player = Object.FindFirstObjectByType<PlayerController>();
        var lands = Object.FindObjectsByType<Land>(FindObjectsSortMode.None);

        Bounds b;
        if (lands.Length > 0)
        {
            b = new Bounds(lands[0].transform.position, Vector3.zero);
            foreach (var l in lands) b.Encapsulate(l.transform.position);
        }
        else if (player != null)
        {
            b = new Bounds(player.transform.position + Vector3.forward * 3f, Vector3.zero);
        }
        else
        {
            return;
        }

        // Stand everything on the player's feet level (the farm plots' pivots sit lower than the ground surface)
        if (player != null) b.center = new Vector3(b.center.x, player.transform.position.y, b.center.z);
        Physics.SyncTransforms();
        Vector3 center = b.center;
        float z = b.min.z - 3.5f;

        // Already built in the editor (Farm > Build Environment): just hook the runtime systems up to it
        var built = GameObject.Find("World Structures");
        if (built != null)
        {
            var pen = built.transform.Find("Animal Pen");
            if (pen != null && AnimalManager.I != null) { AnimalManager.I.home = pen.position; AnimalManager.I.hasHome = true; }
            if (ForageManager.I != null) ForageManager.I.Setup(center);
            return;
        }

        var root = new GameObject("World Structures").transform;
        Scenery.Reset();
        Synty.WorldScale = 0.6f;

        Vector3 bedPos = Ground(new Vector3(b.min.x - 0.5f, 0f, z), center);
        Vector3 binPos = Ground(new Vector3(center.x, 0f, z), center);
        Vector3 shopPos = Ground(new Vector3(b.max.x + 0.5f, 0f, z), center);

        Scenery.Avoid(binPos, 2.5f); Scenery.Avoid(shopPos, 3.5f);
        if (!MakeFarmstead(root, b, center)) MakeBed(root, bedPos);
        MakeBin(root, binPos);
        MakeShop(root, shopPos);

        // Animal pen behind the fields
        Vector3 penPos = Ground(new Vector3(center.x, 0f, b.max.z + 4.5f), center);
        MakePen(root, penPos);
        if (AnimalManager.I != null)
        {
            AnimalManager.I.home = penPos;
            AnimalManager.I.hasHome = true;
        }

        // Pond to the side of the fields
        var pondPos = Ground(new Vector3(b.min.x - 6f, 0f, center.z + 1f), center);
        Scenery.Avoid(pondPos, 5f);
        MakePond(root, pondPos);

        Scenery.Avoid(penPos, 6f);
        Scenery.Build(root, b);
        Synty.WorldScale = 1f;

        if (ForageManager.I != null) ForageManager.I.Setup(center);

        // Villagers
        MakeNpc(root, "mira", "Mira", Ground(shopPos + new Vector3(-3f, 0f, -0.5f), center), new Color(0.85f, 0.4f, 0.6f),
            new[] { "Oh, hello! You must be the new farmer.", "Welcome to Hollow. Let me know if you need anything.", "The rain is good for the crops, you know." },
            new[] { "Good to see you again!", "Your farm is looking lovely.", "I do love a fresh tomato. Just saying." },
            new[] { "There's my favorite farmer!", "I told everyone in town about your harvest.", "You always brighten my day." },
            new[] { "tomato", "strawberry", "egg" });

        MakeNpc(root, "tom", "Old Tom", Ground(binPos + new Vector3(0f, 0f, -2.5f), center), new Color(0.4f, 0.5f, 0.75f),
            new[] { "Hmph. Another young farmer.", "Watch the seasons. They'll catch you out.", "Water daily, that's the whole secret." },
            new[] { "You're not as green as you look.", "Fine work on those plots.", "I used to farm this very land, you know." },
            new[] { "You remind me of myself, long ago.", "Stay as long as you like, friend.", "This old farm is lucky to have you." },
            new[] { "pumpkin", "potato", "corn" });
    }

    // The world is flat: everything stands at the farm's ground level (toward.y). Keeps the spot as given.
    static Vector3 Ground(Vector3 desired, Vector3 toward)
    {
        return new Vector3(desired.x, toward.y, desired.z);
    }

    public static GameObject Part(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 scale, Color c)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        Util.Tint(go, c);
        return go;
    }

    static Transform NewStructure(Transform root, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        return go.transform;
    }

    // Farmhouse (sleep at its door), barn, silo, water tower and a few props behind the fields. Returns false if the farmhouse prefab is missing.
    static bool MakeFarmstead(Transform root, Bounds b, Vector3 center)
    {
        float cx = center.x, zBack = b.max.z + 12f;
        float side = Mathf.Max(10f, b.size.x * 0.5f + 5f);

        Vector3 housePos = Synty.GroundAt(cx - side, zBack, center.y);
        var house = Synty.Spawn("SM_Bld_Farmhouse_01", root, housePos, Scenery.HouseYaw);
        if (house == null) return false;
        Synty.EnsureSolid(house);
        Bounds hb = Synty.BoundsOf(house);
        Scenery.Avoid(hb.center, Mathf.Max(hb.extents.x, hb.extents.z) + 3f);

        // Door trigger on the south side (towards the fields): E to sleep
        var door = new GameObject("Farmhouse Door (Bed)");
        door.transform.SetParent(house.transform, true);
        door.transform.position = new Vector3(hb.center.x, hb.min.y + 0.8f, hb.min.z - 0.3f);
        var trig = door.AddComponent<SphereCollider>();
        trig.isTrigger = true;
        trig.radius = 1.0f;
        door.AddComponent<Bed>();
        Synty.Spawn("SM_Prop_LetterBox_01", root, new Vector3(hb.center.x + 3f, hb.min.y, hb.min.z - 2.5f), 0f);
        Synty.Spawn("SM_Prop_Bench_01", root, new Vector3(hb.center.x - 3f, hb.min.y, hb.min.z - 1.2f), Scenery.HouseYaw);

        Vector3 barnPos = Synty.GroundAt(cx + side, zBack + 1f, center.y);
        var barn = Synty.Spawn("SM_Bld_Barn_01", root, barnPos, Scenery.BarnYaw);
        if (barn != null)
        {
            Synty.EnsureSolid(barn);
            Bounds bb = Synty.BoundsOf(barn);
            Scenery.Avoid(bb.center, Mathf.Max(bb.extents.x, bb.extents.z) + 3f);
            var silo = Synty.Spawn("SM_Bld_Silo_01", root, new Vector3(bb.max.x + 4f, bb.min.y, bb.center.z), 0f);
            if (silo != null) { Synty.EnsureSolid(silo); Scenery.Avoid(silo.transform.position, 4f); }
            Synty.Spawn("SM_Prop_Hay_Bale_Round_01", root, new Vector3(bb.min.x - 2f, bb.min.y, bb.min.z - 1.5f), 0f);
            Synty.Spawn("SM_Prop_Hay_Bale_Square_01", root, new Vector3(bb.min.x - 3.5f, bb.min.y, bb.min.z - 0.8f), 25f);
        }

        var tower = Synty.Spawn("SM_Bld_WaterTower_01", root, Synty.GroundAt(cx, zBack + 9f, center.y), 0f);
        if (tower != null) { Synty.EnsureSolid(tower); Scenery.Avoid(tower.transform.position, 4f); }

        // Scarecrow guarding the fields
        Synty.Spawn("SM_Prop_Scarecrow_01", root, Synty.GroundAt(b.max.x + 1.5f, center.z, center.y), -90f);
        return true;
    }

    static void MakeBed(Transform root, Vector3 pos)
    {
        var t = NewStructure(root, "Bed", pos);
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f), new Vector3(1.2f, 0.3f, 2.2f), new Color(0.45f, 0.28f, 0.15f));
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(1.1f, 0.15f, 2.0f), new Color(0.85f, 0.35f, 0.35f));
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.48f, 0.7f), new Vector3(0.8f, 0.12f, 0.4f), Color.white);
        t.gameObject.AddComponent<Bed>();
    }

    static void MakeBin(Transform root, Vector3 pos)
    {
        var t = NewStructure(root, "Shipping Bin", pos);
        var crate = Synty.Spawn("SM_Prop_PalletCrate_01", t, pos, 0f) ?? Synty.Spawn("SM_Prop_Crate_01", t, pos, 0f);
        if (crate != null)
        {
            Synty.EnsureSolid(crate);
            t.gameObject.AddComponent<ShipBin>();
            return;
        }
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.4f, 0f), new Vector3(1.2f, 0.8f, 1f), new Color(0.55f, 0.38f, 0.2f));
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.85f, 0f), new Vector3(1.3f, 0.1f, 1.1f), new Color(0.35f, 0.22f, 0.1f));
        t.gameObject.AddComponent<ShipBin>();
    }

    static void MakeShop(Transform root, Vector3 pos)
    {
        var t = NewStructure(root, "Shop Stall", pos);
        var model = Synty.Spawn("SM_Bld_ProduceStand_01", t, pos, 0f);
        if (model != null)
        {
            Synty.EnsureSolid(model);
            Synty.Spawn("SM_Prop_Barrel_01", t, pos + new Vector3(2.6f, 0f, 0.2f), 20f);
            Synty.Spawn("SM_Prop_Crate_01", t, pos + new Vector3(-2.6f, 0f, 0.3f), -10f);
            t.gameObject.AddComponent<ShopStall>();
            return;
        }
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.5f, 0f), new Vector3(2.4f, 1f, 1f), new Color(0.8f, 0.25f, 0.2f));
        foreach (float x in new[] { -1.1f, 1.1f })
        {
            Part(t, PrimitiveType.Cube, new Vector3(x, 1.1f, -0.4f), new Vector3(0.15f, 2.2f, 0.15f), new Color(0.4f, 0.3f, 0.2f));
        }
        Part(t, PrimitiveType.Cube, new Vector3(0f, 2.25f, -0.2f), new Vector3(2.8f, 0.12f, 1.6f), new Color(0.2f, 0.4f, 0.8f));
        t.gameObject.AddComponent<ShopStall>();
    }

    static void MakePond(Transform root, Vector3 pos)
    {
        var t = NewStructure(root, "Pond", pos);
        var pond = Synty.SpawnFit("SM_Env_Pond_01", t, pos, 6f, 0f); // the prefab is a big landscape tile, so shrink it to pond size
        if (pond != null)
        {
            Bounds pb = Synty.BoundsOf(pond);
            var trig = t.gameObject.AddComponent<SphereCollider>();
            trig.isTrigger = true;
            trig.center = t.InverseTransformPoint(pb.center);
            trig.radius = Mathf.Max(pb.extents.x, pb.extents.z) + 0.8f;
            Synty.Spawn("SM_Env_Reeds_01", t, pb.center + new Vector3(pb.extents.x * 0.8f, 0f, 0f) - new Vector3(0f, pb.center.y - pos.y, 0f), 0f);
            Synty.Spawn("SM_Env_Reeds_02", t, pb.center + new Vector3(-pb.extents.x * 0.7f, 0f, pb.extents.z * 0.6f) - new Vector3(0f, pb.center.y - pos.y, 0f), 90f);
            Synty.Spawn("SM_Env_Lillypads_01", t, pb.center + new Vector3(0f, 0.05f, 0f) - new Vector3(0f, pb.center.y - pos.y, 0f), 30f);
            t.gameObject.AddComponent<FishingSpot>();
            return;
        }
        Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(3.2f, 0.04f, 3.2f), new Color(0.2f, 0.45f, 0.8f));
        Part(t, PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(3.8f, 0.02f, 3.8f), new Color(0.35f, 0.3f, 0.2f));
        t.gameObject.AddComponent<FishingSpot>();
    }

    // Open pen: corner posts and a trough. Animals wander inside the radius on their own.
    static void MakePen(Transform root, Vector3 pos)
    {
        var t = NewStructure(root, "Animal Pen", pos);
        float r = AnimalManager.PenRadius + 0.6f;
        if (Synty.Has("SM_Prop_Fence_Wood_01"))
        {
            var c1 = pos + new Vector3(-r, 0f, -r); var c2 = pos + new Vector3(-r, 0f, r);
            var c3 = pos + new Vector3(r, 0f, r);   var c4 = pos + new Vector3(r, 0f, -r);
            Scenery.FenceLine(t, c1, c2); Scenery.FenceLine(t, c2, c3);
            Scenery.FenceLine(t, c3, c4); Scenery.FenceLine(t, c4, c1, 0.5f, 2.2f); // gate gap in the middle of the south side
            Synty.Spawn("SM_Prop_Chicken_Coop_01", t, pos + new Vector3(0f, 0f, r + 2.2f), 180f);
            Synty.Spawn("SM_Prop_Hay_Bale_Square_01", t, pos + new Vector3(r - 0.8f, 0f, -r + 0.9f), 15f);
            Synty.Spawn("hay_feeder", t, pos + new Vector3(-r + 0.9f, 0f, r - 0.8f), 90f);
            Synty.Spawn("nesting_box", t, pos + new Vector3(r - 0.9f, 0f, r - 0.7f), 180f);
            Synty.Spawn("mud_puddle", t, pos + new Vector3(-0.4f, 0.01f, -0.3f), 20f);
            return;
        }
        foreach (float x in new[] { -r, r })
        {
            foreach (float z in new[] { -r, r })
            {
                Part(t, PrimitiveType.Cube, new Vector3(x, 0.5f, z), new Vector3(0.2f, 1f, 0.2f), new Color(0.5f, 0.35f, 0.2f));
            }
        }
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.15f, r - 0.2f), new Vector3(1.4f, 0.3f, 0.4f), new Color(0.45f, 0.3f, 0.15f));
        Part(t, PrimitiveType.Cube, new Vector3(0f, 0.33f, r - 0.2f), new Vector3(1.2f, 0.06f, 0.3f), new Color(0.9f, 0.8f, 0.3f));
    }

    static void MakeNpc(Transform root, string id, string npcName, Vector3 pos, Color body,
        string[] stranger, string[] friend, string[] close, string[] loved)
    {
        var t = NewStructure(root, "NPC " + npcName, pos);
        string model = id == "mira" ? "SM_Chr_Farmer_Female_01" : "SM_Chr_Farmer_Male_Old_01";
        var figure = Synty.Spawn(model, t, pos, 180f);
        if (figure != null)
        {
            Synty.RelaxArms(figure);
            var cap = t.gameObject.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 0.9f, 0f); cap.radius = 0.4f; cap.height = 1.8f;
        }
        else
        {
            Part(t, PrimitiveType.Capsule, new Vector3(0f, 0.9f, 0f), new Vector3(0.6f, 0.9f, 0.6f), body);
            Part(t, PrimitiveType.Sphere, new Vector3(0f, 2.0f, 0f), new Vector3(0.45f, 0.45f, 0.45f), new Color(0.95f, 0.8f, 0.65f));
        }
        var npc = t.gameObject.AddComponent<Npc>();
        npc.npcId = id;
        npc.npcName = npcName;
        npc.strangerLines = stranger;
        npc.friendLines = friend;
        npc.closeLines = close;
        npc.lovedItems = loved;
    }
}
