#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Farm > Prepare Build Resources copies the crop prefabs into Assets/Resources/Synty so standalone builds can load them at runtime.</summary>
public static class FarmBuildResources
{
    static readonly string[] Names =
    {
        "SM_Prop_Plant_Potato_01_S","SM_Prop_Plant_Potato_01_M","SM_Prop_Plant_Potato_01_L",
        "SM_Prop_Pumpkin_01_S","SM_Prop_Pumpkin_01_M","SM_Prop_Pumpkin_01_L",
        "SM_Prop_Eggplant_01_S","SM_Prop_Eggplant_01_M","SM_Prop_Eggplant_01_L",
        "SM_Prop_Plant_Corn_01_S","SM_Prop_Plant_Corn_01_M","SM_Prop_Plant_Corn_01_L",
        "SM_Prop_Beetroot_01_S","SM_Prop_Beetroot_01_M","SM_Prop_Beetroot_01_L",
        "SM_Prop_Plant_Bush_02_S","SM_Prop_Plant_Bush_02_M","SM_Prop_Plant_Bush_02_Tomato",
        "SM_Prop_Plant_Strawberry_01",
        "SM_Prop_Tool_Hoe_01","SM_Prop_SeedPacket_01"   // held in the player's hand (HeldItem.cs)
    };

    [MenuItem("Farm/Prepare Build Resources")]
    static void Prepare()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Synty")) AssetDatabase.CreateFolder("Assets/Resources", "Synty");
        int copied = 0, missing = 0;
        foreach (var n in Names)
        {
            string src = null;
            foreach (var guid in AssetDatabase.FindAssets(n + " t:Prefab", new[] { "Assets/PolygonFarm" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(p) == n) { src = p; break; }
            }
            if (src == null) { missing++; continue; }
            string dst = "Assets/Resources/Synty/" + n + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dst) != null) continue;
            if (AssetDatabase.CopyAsset(src, dst)) copied++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Farm] Build resources ready: " + copied + " copied, " + missing + " missing.");
    }
}
#endif
