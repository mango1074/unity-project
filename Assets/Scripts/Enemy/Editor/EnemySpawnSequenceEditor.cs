using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemySpawnSequence)), CanEditMultipleObjects]
public class EnemySpawnSequenceEditor : Editor
{
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        SerializedProperty selection = serializedObject.FindProperty("enemy");
        var oldData = selection.FindPropertyRelative("data").objectReferenceValue;
        int oldKind = selection.FindPropertyRelative("kind").enumValueIndex;
        DrawPropertiesExcluding(serializedObject, "m_Script", "enemyPoolIndex");
        // 사용자가 새 선택을 바꾸면 다른 씬에 남아 있던 이전 번호를 해제한다.
        if (oldData != selection.FindPropertyRelative("data").objectReferenceValue
            || oldKind != selection.FindPropertyRelative("kind").enumValueIndex)
            serializedObject.FindProperty("enemyPoolIndex").intValue = -1;
        var data = selection.FindPropertyRelative("data").objectReferenceValue as EnemyData;
        int legacy = serializedObject.FindProperty("enemyPoolIndex").intValue;
        PoolManager pool = FindAnyObjectByType<PoolManager>();
        if (legacy >= 0)
        {
            EditorGUILayout.HelpBox("이 오브젝트는 아직 이전 번호 설정을 우선 사용합니다. 아래 버튼으로 변환하거나 원하는 종류와 이름을 새로 선택하세요.", MessageType.Info);
            if (pool != null && pool.TryGetEnemyData(legacy, out EnemyData previous)
                && !serializedObject.isEditingMultipleObjects && GUILayout.Button($"기존 설정 변환: {previous.EnemyName} ({previous.name})"))
            {
                selection.FindPropertyRelative("kind").enumValueIndex = (int)previous.kind;
                selection.FindPropertyRelative("data").objectReferenceValue = previous;
                serializedObject.FindProperty("enemyPoolIndex").intValue = -1;
            }
        }
        else if (data != null && pool != null && !pool.TryGetEnemyPrefab(
            (EnemyKind)selection.FindPropertyRelative("kind").enumValueIndex, data, out _))
            EditorGUILayout.HelpBox("선택한 종류와 EnemyData에 맞는 프리팹을 PoolManager의 Prefabs에 하나만 등록하세요.", MessageType.Warning);
        serializedObject.ApplyModifiedProperties();
    }
}
