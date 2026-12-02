#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Menu tạo nhanh RangeGuide trong scene hiện tại và tự gán Mat_Telegraph
public static class RangeGuideTools
{
    [MenuItem("Tools/Astral Sphere/Range Guide/Create In Scene")]
    private static void Create()
    {
        var go = new GameObject("_RangeGuide");
        Undo.RegisterCreatedObjectUndo(go, "Create Range Guide");
        RangeGuide guide = go.AddComponent<RangeGuide>();

        // Tự tìm Mat_Telegraph để gán vào ô Material
        string[] guids = AssetDatabase.FindAssets("Mat_Telegraph t:Material");
        if (guids.Length > 0)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guids[0]));
            var so = new SerializedObject(guide);
            so.FindProperty("material").objectReferenceValue = material;
            so.ApplyModifiedProperties();
        }

        Selection.activeGameObject = go;
    }
}
#endif