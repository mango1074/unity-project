using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PoolManager))]
public class EnemyPoolManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var pool = (PoolManager)target;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("등록된 적 (프리팹의 EnemyData 기준)", EditorStyles.boldLabel);
        for (int i = 0; i < pool.prefabs.Length; i++)
        {
            if (!pool.TryGetEnemyData(i, out EnemyData data)) continue;
            EditorGUILayout.LabelField(data.kind.ToString(), $"{data.EnemyName} ({data.name})");
            if (!pool.TryGetEnemyPrefab(data.kind, data, out _))
                EditorGUILayout.HelpBox($"{data.name}: 같은 데이터가 중복 등록되어 있습니다.", MessageType.Warning);
        }
        EditorGUILayout.HelpBox("새 적 프리팹을 Prefabs에 추가하고 프리팹의 EnemyData를 연결하면, 스포너에서 종류와 이름으로 불러올 수 있습니다.", MessageType.Info);
    }
}
