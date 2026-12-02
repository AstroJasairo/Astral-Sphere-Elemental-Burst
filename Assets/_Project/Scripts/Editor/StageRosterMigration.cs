#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Chuyển StageData cũ (5 cột cố định) sang roster. Cần MỞ scene Game (có EnemySpawner) để đọc 5 loại quái hiện tại.
public static class StageRosterMigration
{
    [MenuItem("Tools/Astral Sphere/Stage/Migrate Selected Stage To Roster")]
    private static void Migrate()
    {
        EnemySpawner spawner = Object.FindFirstObjectByType<EnemySpawner>();
        if (spawner == null)
        {
            Debug.LogWarning("Hãy mở scene Game (có EnemySpawner) trước, để công cụ đọc danh sách 5 loại quái của các cột cũ.");
            return;
        }

        SerializedProperty byType = new SerializedObject(spawner).FindProperty("enemyByType");

        int done = 0;
        foreach (Object o in Selection.objects)
            if (o is StageData stage && MigrateStage(stage, byType)) done++;

        AssetDatabase.SaveAssets();
        Debug.Log(done == 0
            ? "Chưa chọn StageData nào cần chuyển (hoặc đã có roster rồi)."
            : $"Đã chuyển {done} StageData sang roster. Các cột cũ vẫn còn trong dữ liệu nhưng không còn được dùng.");
    }

    private static bool MigrateStage(StageData stage, SerializedProperty byType)
    {
        if (stage.UsesRoster) { Debug.LogWarning($"{stage.name} đã có roster, bỏ qua.", stage); return false; }

        Undo.RecordObject(stage, "Migrate Stage To Roster");

        // Cột nào của EnemySpawner có quái thì thành một cột roster (giữ đúng thứ tự)
        var columnToType = new System.Collections.Generic.List<int>();
        for (int i = 0; i < byType.arraySize; i++)
        {
            EnemyData enemy = byType.GetArrayElementAtIndex(i).objectReferenceValue as EnemyData;
            if (enemy == null) continue;

            stage.roster.Add(new RosterEntry { enemy = enemy, everyNthWave = 1 });
            columnToType.Add(i);
        }

        foreach (SpawnPhase phase in stage.phases)
        {
            phase.counts = new int[columnToType.Count];
            for (int k = 0; k < columnToType.Count; k++)
                phase.counts[k] = phase.GetCount((EnemyType)columnToType[k]);
        }

        EditorUtility.SetDirty(stage);
        return true;
    }
}
#endif