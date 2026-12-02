#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Giao diện StageData: bảng spawn với mỗi cột là một loại quái trong roster, mỗi hàng là một mốc thời gian.
[CustomEditor(typeof(StageData))]
public class StageDataEditor : Editor
{
    private const float TimeWidth = 60f;
    private const float CellWidth = 62f;
    private const float ButtonWidth = 22f;

    private bool showFull;

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        DrawPropertiesExcluding(serializedObject, "m_Script", "phases");     // Mọi thứ khác như mặc định (kể cả roster)
        EditorGUILayout.Space();
        DrawTable();

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawTable()
    {
        SerializedProperty roster = serializedObject.FindProperty("roster");
        SerializedProperty phases = serializedObject.FindProperty("phases");
        int cols = roster.arraySize;

        EditorGUILayout.LabelField("Bảng spawn (số quái mỗi chu kỳ theo từng mốc thời gian)", EditorStyles.boldLabel);

        if (cols == 0)
        {
            EditorGUILayout.HelpBox(
                "Roster trống: màn này dùng 5 cột cũ (Cận chiến/Xạ thủ/Đỡ đòn/Pháp sư/Sát thủ) và EnemySpawner.enemyByType.\n" +
                "Thêm loại quái vào Roster (hoặc chạy Tools > Astral Sphere > Stage > Migrate Selected Stage To Roster) để dùng bảng mới.",
                MessageType.Info);
            EditorGUILayout.PropertyField(phases, true);
            return;
        }

        int deleteColumn = -1, deleteRow = -1;

        // ---- Tiêu đề cột: tên quái + nút xóa cột ----
        EditorGUILayout.BeginHorizontal();
        GUILayout.Label("Giây", EditorStyles.miniBoldLabel, GUILayout.Width(TimeWidth + 44f));

        for (int c = 0; c < cols; c++)
        {
            SerializedProperty enemyProp = roster.GetArrayElementAtIndex(c).FindPropertyRelative("enemy");
            string fullName = enemyProp.objectReferenceValue != null ? enemyProp.objectReferenceValue.name : "(trống)";

            EditorGUILayout.BeginVertical(GUILayout.Width(CellWidth));
            GUILayout.Label(new GUIContent(Short(fullName), fullName), EditorStyles.miniBoldLabel, GUILayout.Width(CellWidth));
            if (GUILayout.Button(new GUIContent("x", "Xóa cột này (và số lượng của nó ở mọi mốc)"), EditorStyles.miniButton, GUILayout.Width(CellWidth)))
                deleteColumn = c;
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndHorizontal();

        // ---- Các hàng: mỗi mốc thời gian ----
        for (int r = 0; r < phases.arraySize; r++)
        {
            SerializedProperty row = phases.GetArrayElementAtIndex(r);
            SerializedProperty start = row.FindPropertyRelative("startTime");
            SerializedProperty counts = row.FindPropertyRelative("counts");
            if (counts.arraySize != cols) counts.arraySize = cols;

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(start, GUIContent.none, GUILayout.Width(TimeWidth));
            GUILayout.Label(FormatTime(start.floatValue), GUILayout.Width(44f));

            for (int c = 0; c < cols; c++)
                EditorGUILayout.PropertyField(counts.GetArrayElementAtIndex(c), GUIContent.none, GUILayout.Width(CellWidth));

            if (GUILayout.Button(new GUIContent("x", "Xóa mốc này"), EditorStyles.miniButton, GUILayout.Width(ButtonWidth)))
                deleteRow = r;
            EditorGUILayout.EndHorizontal();
        }

        // ---- Thao tác sau khi vẽ xong (không đổi mảng giữa lúc đang duyệt) ----
        if (deleteColumn >= 0)
        {
            roster.DeleteArrayElementAtIndex(deleteColumn);
            for (int r = 0; r < phases.arraySize; r++)
            {
                SerializedProperty counts = phases.GetArrayElementAtIndex(r).FindPropertyRelative("counts");
                if (deleteColumn < counts.arraySize) counts.DeleteArrayElementAtIndex(deleteColumn);
            }
        }

        if (deleteRow >= 0) phases.DeleteArrayElementAtIndex(deleteRow);

        EditorGUILayout.BeginHorizontal();

        if (GUILayout.Button("+ Thêm mốc"))
        {
            float last = phases.arraySize > 0
                ? phases.GetArrayElementAtIndex(phases.arraySize - 1).FindPropertyRelative("startTime").floatValue
                : 0f;

            phases.arraySize++;                                                    // Mốc mới sao chép số lượng của mốc cuối
            phases.GetArrayElementAtIndex(phases.arraySize - 1).FindPropertyRelative("startTime").floatValue = last + 60f;
        }

        if (GUILayout.Button("+ Thêm loại quái"))
        {
            roster.arraySize++;
            roster.GetArrayElementAtIndex(roster.arraySize - 1).FindPropertyRelative("enemy").objectReferenceValue = null;
        }

        EditorGUILayout.EndHorizontal();

        EditorGUILayout.Space(4);
        showFull = EditorGUILayout.Foldout(showFull, "Chi tiết từng mốc (quái thêm lẻ Extra, cột cũ)", true);
        if (showFull) EditorGUILayout.PropertyField(phases, true);
    }

    private static string Short(string name)
    {
        // Bỏ tiền tố "EnemyData_" cho gọn
        if (name.StartsWith("EnemyData_")) name = name.Substring("EnemyData_".Length);
        return name.Length > 9 ? name.Substring(0, 9) : name;
    }

    private static string FormatTime(float seconds)
    {
        int s = Mathf.RoundToInt(seconds);
        return $"{s / 60:00}:{s % 60:00}";
    }
}
#endif