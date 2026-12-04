using UnityEngine;

/// <summary>
/// Shows the selected hotbar item in the player's right hand: the hoe (POLYGON Farm model), a watering can,
/// a seed packet, and a fishing rod with line and bobber while fishing. Added to the player by PlayerController.
/// The models follow the hand bone, so they swing along with the dig / water / plant animations.
/// </summary>
public class HeldItem : MonoBehaviour
{
    Animator animator;
    Transform hand;
    Transform socket;        // child of the hand whose rotation matches the character's body in the idle pose
    bool calibrated;
    float idleSince = -1f;
    float scale = 1f;        // tool sizes below are for a 1.4 m tall character

    string shownId = null;
    GameObject shown;
    GameObject rod;
    LineRenderer line;
    GameObject bobber;
    Transform rodTip;

    static Material plain;

    void Start()
    {
        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.isHuman) hand = animator.GetBoneTransform(HumanBodyBones.RightHand);

        // Character height, to size the tools
        Bounds b = new Bounds(transform.position, Vector3.zero);
        bool any = false;
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        if (any && b.size.y > 0.3f) scale = Mathf.Clamp(b.size.y / 1.4f, 0.4f, 3f);
    }

    void LateUpdate()
    {
        if (hand == null) return;

        // The hand bone's own axes differ per rig, so measure them once in the idle pose and build a socket
        // that faces the same way as the body. Tools are then placed in "body space" relative to the hand.
        if (!calibrated)
        {
            if (!InIdle()) return;
            socket = new GameObject("HandSocket").transform;
            socket.SetParent(hand, false);
            socket.rotation = transform.rotation;
            calibrated = true;
        }

        bool fishing = FishingSpot.Busy && FishingSpot.Active != null;
        bool hide = IntroStory.Playing || StateIs("Carry") || StateIs("Yawn");

        string want = null;
        if (!hide && !fishing && Inventory.I != null)
        {
            var def = Inventory.I.SelectedDef;
            if (def != null)
            {
                if (def.id == "hoe" || def.id == "can") want = def.id;
                else if (def.type == ItemType.Seed) want = "seed";
            }
        }
        // During an action, hold the tool that action uses, whatever the hotbar says
        var pc = PlayerController.Local;
        if (!hide && !fishing && pc != null && pc.CurrentAction != null)
        {
            if (pc.CurrentAction == "Dig") want = "hoe";
            else if (pc.CurrentAction == "Water") want = "can";
            else if (pc.CurrentAction == "Plant") want = shownId == "seed" ? "seed" : null;
        }
        if (want != shownId) Show(want);

        UpdateRod(fishing && !hide);
    }

    bool InIdle()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return true;
        if (animator.IsInTransition(0)) return false;
        // Wait until the idle clip has really been playing a moment: on the first frames the rig is still in its T-pose
        var st = animator.GetCurrentAnimatorStateInfo(0);
        if (!st.IsName("Idle")) { idleSince = -1f; return false; }
        if (idleSince < 0f) idleSince = Time.time;
        return Time.time - idleSince > 0.4f && st.normalizedTime > 0.1f;
    }

    bool StateIs(string state)
    {
        return animator != null && animator.runtimeAnimatorController != null && animator.GetCurrentAnimatorStateInfo(0).IsName(state);
    }

    // ------------------------------------------------------------------ hand items

    void Show(string id)
    {
        if (shown != null) Destroy(shown);
        shown = null;
        shownId = id;
        if (id == null) return;

        if (id == "hoe") shown = MakeHoe();
        else if (id == "can") shown = MakeCan();
        else if (id == "seed") shown = MakeSeeds();
        if (shown == null) return;

        foreach (var c in shown.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var r in shown.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    /// <summary>Creates an empty holder at the hand. offset and euler are in body space (x right, y up, z forward), in metres for a 1.4 m character.</summary>
    Transform Holder(string name, Vector3 offset, Vector3 euler)
    {
        var t = new GameObject(name).transform;
        t.SetParent(socket, false);
        t.localPosition = offset * scale;
        t.localRotation = Quaternion.Euler(euler);
        t.localScale = Vector3.one * scale;
        return t;
    }

    GameObject MakeHoe()
    {
        // Held a third of the way down the handle, blade forward and down
        var holder = Holder("Held_Hoe", Vector3.zero, new Vector3(-20f, 0f, 0f));
        var prefab = Synty.Get("SM_Prop_Tool_Hoe_01");
        if (prefab != null)
        {
            // The model hangs from its pivot at the top of the handle: 1.31 m long, blade at the bottom facing +Z
            var m = Instantiate(prefab, holder);
            float s = 1.0f / 1.31f;
            m.transform.localScale = Vector3.one * s;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localPosition = new Vector3(0f, 0.32f, 0f);   // grip point at the hand
            return holder.gameObject;
        }
        // Fallback: simple wooden hoe
        Part(holder, PrimitiveType.Cylinder, new Vector3(0f, -0.18f, 0f), Vector3.zero, new Vector3(0.035f, 0.5f, 0.035f), new Color(0.55f, 0.38f, 0.22f));
        Part(holder, PrimitiveType.Cube, new Vector3(0f, -0.66f, 0.06f), new Vector3(20f, 0f, 0f), new Vector3(0.2f, 0.03f, 0.14f), new Color(0.55f, 0.57f, 0.6f));
        return holder.gameObject;
    }

    GameObject MakeCan()
    {
        // Hangs from its top handle, spout pointing forward
        var holder = Holder("Held_WateringCan", new Vector3(0f, -0.02f, 0.02f), Vector3.zero);
        Color body = new Color(0.25f, 0.6f, 0.45f);
        Color dark = new Color(0.18f, 0.42f, 0.32f);
        Part(holder, PrimitiveType.Cylinder, new Vector3(0f, -0.17f, 0f), Vector3.zero, new Vector3(0.18f, 0.08f, 0.18f), body);            // body
        Part(holder, PrimitiveType.Cylinder, new Vector3(0f, -0.085f, 0f), Vector3.zero, new Vector3(0.19f, 0.008f, 0.19f), dark);        // rim
        Part(holder, PrimitiveType.Cube, new Vector3(0f, -0.03f, 0f), Vector3.zero, new Vector3(0.025f, 0.02f, 0.14f), dark);             // handle bar
        Part(holder, PrimitiveType.Cube, new Vector3(0f, -0.06f, -0.06f), Vector3.zero, new Vector3(0.025f, 0.06f, 0.02f), dark);          // handle back post
        Part(holder, PrimitiveType.Cube, new Vector3(0f, -0.06f, 0.06f), Vector3.zero, new Vector3(0.025f, 0.06f, 0.02f), dark);           // handle front post
        Part(holder, PrimitiveType.Cylinder, new Vector3(0f, -0.15f, 0.15f), new Vector3(50f, 0f, 0f), new Vector3(0.03f, 0.08f, 0.03f), body); // spout
        Part(holder, PrimitiveType.Cylinder, new Vector3(0f, -0.1f, 0.21f), new Vector3(50f, 0f, 0f), new Vector3(0.055f, 0.012f, 0.055f), dark); // rose
        return holder.gameObject;
    }

    GameObject MakeSeeds()
    {
        var holder = Holder("Held_Seeds", new Vector3(0f, -0.03f, 0.03f), new Vector3(0f, 90f, 0f));
        var prefab = Synty.Get("SM_Prop_SeedPacket_01");
        if (prefab != null)
        {
            // 23 x 28 cm packet with its pivot at the bottom: scale it to a hand-sized 15 cm
            var m = Instantiate(prefab, holder);
            m.transform.localScale = Vector3.one * 0.55f;
            m.transform.localRotation = Quaternion.identity;
            m.transform.localPosition = new Vector3(0f, -0.09f, 0f);
            return holder.gameObject;
        }
        Part(holder, PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), Vector3.zero, new Vector3(0.12f, 0.15f, 0.02f), new Color(0.85f, 0.7f, 0.35f));
        return holder.gameObject;
    }

    // ------------------------------------------------------------------ fishing rod

    void UpdateRod(bool on)
    {
        if (!on)
        {
            if (rod != null) { Destroy(rod); rod = null; }
            if (bobber != null) { Destroy(bobber); bobber = null; }
            return;
        }
        if (rod == null)
        {
            var holder = Holder("Held_FishingRod", Vector3.zero, new Vector3(55f, 0f, 0f));   // tilted forward, tip out over the water
            Part(holder, PrimitiveType.Cylinder, new Vector3(0f, 0.05f, 0f), Vector3.zero, new Vector3(0.04f, 0.12f, 0.04f), new Color(0.2f, 0.2f, 0.22f)); // grip
            Part(holder, PrimitiveType.Cylinder, new Vector3(0f, 0.75f, 0f), Vector3.zero, new Vector3(0.018f, 0.6f, 0.018f), new Color(0.55f, 0.38f, 0.22f)); // rod
            Part(holder, PrimitiveType.Cylinder, new Vector3(0.035f, 0.08f, 0f), new Vector3(0f, 0f, 90f), new Vector3(0.06f, 0.02f, 0.06f), new Color(0.7f, 0.7f, 0.72f)); // reel
            rodTip = new GameObject("Tip").transform;
            rodTip.SetParent(holder, false);
            rodTip.localPosition = new Vector3(0f, 1.35f, 0f);
            rod = holder.gameObject;
            foreach (var c in rod.GetComponentsInChildren<Collider>()) Destroy(c);

            bobber = new GameObject("Bobber");
            Part(bobber.transform, PrimitiveType.Sphere, Vector3.zero, Vector3.zero, Vector3.one * 0.07f * scale, new Color(0.9f, 0.15f, 0.12f));
            Part(bobber.transform, PrimitiveType.Sphere, new Vector3(0f, 0.025f * scale, 0f), Vector3.zero, Vector3.one * 0.05f * scale, Color.white);
            foreach (var c in bobber.GetComponentsInChildren<Collider>()) Destroy(c);
            line = bobber.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.widthMultiplier = 0.008f * scale;
            line.material = Mat(new Color(0.95f, 0.95f, 0.95f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // Bobber on the water in front of the player, bobbing harder when a fish bites
        Vector3 fwd = transform.forward;
        Vector3 spot = transform.position + fwd * 2.4f * scale;
        float waterY = FishingSpot.Active.WaterHeight(transform.position.y);
        bool bite = FishingSpot.Current == FishingSpot.State.Bite;
        float bob = bite ? Mathf.Sin(Time.time * 30f) * 0.04f - 0.03f : Mathf.Sin(Time.time * 2.5f) * 0.012f;
        bobber.transform.position = new Vector3(spot.x, waterY + bob * scale, spot.z);

        line.SetPosition(0, rodTip.position);
        line.SetPosition(1, bobber.transform.position);
    }

    // ------------------------------------------------------------------ helpers

    static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 euler, Vector3 size, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = size;
        var rend = go.GetComponent<Renderer>();
        if (plain == null && rend.sharedMaterial != null) plain = new Material(rend.sharedMaterial);   // the pipeline's default lit material
        rend.sharedMaterial = Mat(color);
        return go;
    }

    static readonly System.Collections.Generic.Dictionary<Color, Material> mats = new System.Collections.Generic.Dictionary<Color, Material>();

    static Material Mat(Color c)
    {
        Material m;
        if (mats.TryGetValue(c, out m) && m != null) return m;
        if (plain == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            plain = new Material(sh);
        }
        m = new Material(plain);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        m.color = c;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.25f);
        mats[c] = m;
        return m;
    }

    void OnDestroy()
    {
        if (bobber != null) Destroy(bobber);
    }
}
