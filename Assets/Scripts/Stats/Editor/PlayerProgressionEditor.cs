using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(PlayerProgression))]
public class PlayerProgressionEditor : Editor
{
    private int pointsToAdd = 50;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        var progression = (PlayerProgression)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("스탯 포인트 테스트", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.IntField("현재 포인트", progression.AvailablePoints);

        pointsToAdd = Mathf.Max(0, EditorGUILayout.IntField("추가할 포인트", pointsToAdd));
        using (new EditorGUI.DisabledScope(!Application.isPlaying || pointsToAdd <= 0))
        {
            if (GUILayout.Button("스탯 포인트 추가"))
            {
                progression.AddPoints(pointsToAdd);
                Repaint();
            }
        }

        EditorGUILayout.HelpBox(
            "Play 중 추가할 숫자를 입력하고 버튼을 누르세요. L 스탯창에도 바로 반영됩니다. " +
            "추가 포인트는 이번 Play에서만 유지됩니다. 시작할 때부터 포인트를 주려면 위의 Starting Points를 설정하세요.",
            MessageType.Info);
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
