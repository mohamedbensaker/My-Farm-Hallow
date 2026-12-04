#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Sets up the Mixamo animations in Assets/Animations/Mixamo:
///  1. imports every FBX there as a Humanoid clip (in place, no root motion, idles looped),
///  2. adds action states (Dig, Plant, Water, FishCast, FishIdle, Carry, Yawn) to the player's Animator Controller,
///  3. creates Assets/Resources/Animation/NPC.controller (Idle, Wave, Talk) for the villagers.
/// Runs by itself after scripts compile when something is missing, and can be re-run from Farm > Setup Animations.
/// To add a new player action: drop the FBX in the folder, add a line to PlayerActions, and call
/// PlayerController.PlayAction("YourState", seconds) from gameplay code.
/// </summary>
[InitializeOnLoad]
public static class FarmAnimationSetup
{
    const string Folder = "Assets/Animations/Mixamo";
    const string PlayerControllerPath = "Assets/Imported Assets/Animation/Controller/Player.controller";
    const string NpcControllerPath = "Assets/Resources/Animation/NPC.controller";
    const string IdleClipPath = "Assets/Imported Assets/Animation/Idle.anim";
    const string Marker = "farm-anim-v2";   // v2: root height from feet (no sinking into the ground)

    // state name, FBX file name (without .fbx), loops?
    static readonly string[,] PlayerActions =
    {
        { "Dig", "Digging", "0" },
        { "Plant", "DigAndPlant", "0" },
        { "Water", "Watering", "0" },
        { "FishCast", "FishingCast", "0" },
        { "FishIdle", "FishingIdle", "1" },
        { "Carry", "BoxWalkArc", "0" },
        { "Yawn", "Yawn", "0" },
    };

    static readonly string[] LoopingFiles = { "FishingIdle", "Talking" };

    static FarmAnimationSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (NeedsSetup()) Run(false);
        };
    }

    [MenuItem("Farm/Setup Animations")]
    static void RunFromMenu() { Run(true); }

    static string[] Fbx()
    {
        if (!AssetDatabase.IsValidFolder(Folder)) return new string[0];
        return AssetDatabase.FindAssets("t:Model", new[] { Folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    static bool NeedsSetup()
    {
        foreach (var p in Fbx())
        {
            var mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi != null && mi.userData != Marker) return true;
        }
        var pc = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerControllerPath);
        if (pc != null && FindState(pc, "Dig") == null && Clip("Digging") != null) return true;
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(NpcControllerPath) == null && Clip("Waving") != null) return true;
        return false;
    }

    static void Run(bool verbose)
    {
        int reimported = ConfigureImports();
        if (reimported > 0) AssetDatabase.Refresh();

        int added = SetupPlayer();
        bool npc = SetupNpc();
        AssetDatabase.SaveAssets();

        Debug.Log("[Farm] Animations: " + reimported + " FBX imported as Humanoid, " + added + " player states added" +
                  (npc ? ", villager controller ready." : ", villager controller unchanged."));
        if (verbose && Fbx().Length == 0) Debug.LogWarning("[Farm] No FBX found in " + Folder);
    }

    // ------------------------------------------------------------------ import settings

    static int ConfigureImports()
    {
        int n = 0;
        foreach (var path in Fbx())
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null || mi.userData == Marker) continue;

            string file = Path.GetFileNameWithoutExtension(path);
            bool loop = LoopingFiles.Contains(file);

            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;

            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) clips = mi.clipAnimations;
            foreach (var c in clips)
            {
                c.name = file;
                c.loopTime = loop;
                c.loopPose = loop;
                // Play in place: the CharacterController moves the player, not the animation
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = true;
                c.keepOriginalPositionY = false;
                c.heightFromFeet = true;           // keep the feet on the ground (kneeling/crouching would otherwise sink into the floor)
                c.keepOriginalPositionXZ = true;
            }
            mi.clipAnimations = clips;
            mi.userData = Marker;
            mi.SaveAndReimport();
            n++;
        }
        return n;
    }

    static AnimationClip Clip(string file)
    {
        string path = Folder + "/" + file + ".fbx";
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    // ------------------------------------------------------------------ controllers

    static AnimatorState FindState(AnimatorController ac, string name)
    {
        foreach (var cs in ac.layers[0].stateMachine.states)
            if (cs.state.name == name) return cs.state;
        return null;
    }

    static int SetupPlayer()
    {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerControllerPath);
        if (ac == null) { Debug.LogWarning("[Farm] Player controller not found at " + PlayerControllerPath); return 0; }

        var sm = ac.layers[0].stateMachine;
        var idle = FindState(ac, "Idle");
        int added = 0;

        for (int i = 0; i < PlayerActions.GetLength(0); i++)
        {
            string stateName = PlayerActions[i, 0];
            var clip = Clip(PlayerActions[i, 1]);
            if (clip == null) continue;

            var st = FindState(ac, stateName);
            if (st == null)
            {
                st = sm.AddState(stateName, new Vector3(650f, -120f + i * 60f, 0f));
                added++;
            }
            st.motion = clip;
            st.writeDefaultValues = true;
            st.iKOnFeet = true;
            foreach (var t in st.transitions.ToArray()) st.RemoveTransition(t);
        }

        // Exit transitions: one-shot actions return to Idle (walking takes over from there); the cast flows into the fishing loop
        var fishIdle = FindState(ac, "FishIdle");
        for (int i = 0; i < PlayerActions.GetLength(0); i++)
        {
            var st = FindState(ac, PlayerActions[i, 0]);
            if (st == null || PlayerActions[i, 2] == "1") continue;
            var dst = PlayerActions[i, 0] == "FishCast" && fishIdle != null ? fishIdle : idle;
            if (dst == null) continue;
            var tr = st.AddTransition(dst);
            tr.hasExitTime = true;
            tr.exitTime = 0.92f;
            tr.duration = 0.2f;
            tr.hasFixedDuration = true;
        }

        EditorUtility.SetDirty(ac);
        return added;
    }

    static bool SetupNpc()
    {
        var idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        var wave = Clip("Waving");
        var talk = Clip("Talking");
        if (idleClip == null && wave == null && talk == null) return false;

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Animation")) AssetDatabase.CreateFolder("Assets/Resources", "Animation");

        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(NpcControllerPath);
        if (ac == null) ac = AnimatorController.CreateAnimatorControllerAtPath(NpcControllerPath);

        var sm = ac.layers[0].stateMachine;
        var idle = FindState(ac, "Idle") ?? sm.AddState("Idle", new Vector3(300f, 100f, 0f));
        idle.motion = idleClip;
        sm.defaultState = idle;

        if (wave != null)
        {
            var w = FindState(ac, "Wave") ?? sm.AddState("Wave", new Vector3(550f, 40f, 0f));
            w.motion = wave;
            w.iKOnFeet = true;
            foreach (var t in w.transitions.ToArray()) w.RemoveTransition(t);
            var tr = w.AddTransition(idle);
            tr.hasExitTime = true; tr.exitTime = 0.9f; tr.duration = 0.25f; tr.hasFixedDuration = true;
        }
        if (talk != null)
        {
            var t = FindState(ac, "Talk") ?? sm.AddState("Talk", new Vector3(550f, 160f, 0f));
            t.iKOnFeet = true;
            t.motion = talk;   // looping; the game cross-fades back to Idle when the conversation ends
        }

        EditorUtility.SetDirty(ac);
        return true;
    }
}
#endif
