using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(EnemySpawnSelection))]
public class EnemySpawnSelectionDrawer : PropertyDrawer
{
    private static EnemyData[] cachedData;

    static EnemySpawnSelectionDrawer()
    {
        EditorApplication.projectChanged += () => cachedData = null;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        Rect row = EditorGUI.PrefixLabel(position, label);
        int indent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;
        SerializedProperty kind = property.FindPropertyRelative("kind");
        SerializedProperty data = property.FindPropertyRelative("data");
        float kindWidth = Mathf.Min(75f, row.width * 0.32f);
        var kindRect = new Rect(row.x, row.y, kindWidth, EditorGUIUtility.singleLineHeight);
        var nameRect = new Rect(row.x + kindWidth + 4f, row.y,
            row.width - kindWidth - 4f, EditorGUIUtility.singleLineHeight);

        EditorGUI.BeginChangeCheck();
        EditorGUI.PropertyField(kindRect, kind, GUIContent.none);
        if (EditorGUI.EndChangeCheck()) data.objectReferenceValue = null;

        if (cachedData == null || cachedData.Any(item => item == null))
            cachedData = AssetDatabase.FindAssets("t:EnemyData")
                .Select(guid => AssetDatabase.LoadAssetAtPath<EnemyData>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(item => item != null).OrderBy(item => item.name).ToArray();

        var options = cachedData.Where(item => (int)item.kind == kind.enumValueIndex).ToList();
        var labels = new List<string> { "선택하세요" };
        labels.AddRange(options.Select(item => string.IsNullOrWhiteSpace(item.EnemyName)
            ? item.name : $"{item.EnemyName} ({item.name})"));
        var current = data.objectReferenceValue as EnemyData;
        int selected = current != null ? options.IndexOf(current) + 1 : 0;
        // 분류가 바뀐 데이터도 임의로 다른 적으로 바꾸지 않고 오류를 드러낸다.
        if (current != null && selected == 0)
        {
            options.Add(current);
            labels.Add($"종류 불일치: {current.name}");
            selected = labels.Count - 1;
        }
        EditorGUI.showMixedValue = data.hasMultipleDifferentValues;
        EditorGUI.BeginChangeCheck();
        int chosen = EditorGUI.Popup(nameRect, selected, labels.ToArray());
        if (EditorGUI.EndChangeCheck())
            data.objectReferenceValue = chosen == 0 ? null : options[chosen - 1];
        EditorGUI.showMixedValue = false;
        EditorGUI.indentLevel = indent;
        EditorGUI.EndProperty();
    }
}
