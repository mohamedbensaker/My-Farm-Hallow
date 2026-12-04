#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Farm > Build Environment places the farmhouse, barn, shop, pond, trees and so on as real objects in the open scene,
/// so you can see them in the Scene view, move them by hand and save them. Run it again to rebuild from scratch.
/// </summary>
public static class FarmEnvironmentMenu
{
    [MenuItem("Farm/Build Environment")]
    static void BuildEnvironment()
    {
        if (Application.isPlaying)
        {
            EditorUtility.DisplayDialog("Farm", "Stop Play mode first, then run Farm > Build Environment.", "OK");
            return;
        }
        Clear();
        WorldBuilder.Build();
        var root = GameObject.Find("World Structures");
        if (root == null)
        {
            Debug.LogWarning("[Farm] Nothing was built: no Land or Player found in the open scene.");
            return;
        }
        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Farm] Environment built under 'World Structures'. Save the scene (Ctrl+S) to keep it.");
    }

    [MenuItem("Farm/Clear Environment")]
    static void ClearEnvironment()
    {
        if (!EditorUtility.DisplayDialog("Farm", "Delete everything under 'World Structures' (house, barn, pond, villagers...)?", "Delete", "Cancel")) return;
        Clear();
        var s = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(s);
    }

    static void Clear()
    {
        var root = GameObject.Find("World Structures");
        if (root != null) Object.DestroyImmediate(root);
    }
}
#endif
