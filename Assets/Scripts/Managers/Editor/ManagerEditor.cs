using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(Manager))]
public sealed class ManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        if (TavernUiTheme.Active)
        {
            var manager = (Manager)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("조명 테스트", EditorStyles.boldLabel);
            EditorGUI.BeginChangeCheck();
            bool darkening = EditorGUILayout.Toggle("시간대 어두워짐", !manager.DisableDayNightOverlayForTesting);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(manager, "시간대 어두워짐 변경");
                manager.SetDayNightOverlayDisabledForTesting(!darkening);
            }
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("도감 테스트", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("플레이 모드에서 도감 항목을 모두 표시합니다. 테스트 해금은 저장되지 않습니다.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!Application.isPlaying || target != Manager.Instance || GameSaveManager.Instance == null))
        {
            if (GUILayout.Button("모든 도감 해금"))
                UnlockEncyclopedia();
        }
    }

    private static void UnlockEncyclopedia()
    {
        GameSaveManager.Instance.Discoveries.RevealAllForTesting();
        Object.FindAnyObjectByType<JournalMenu>()?.RefreshEncyclopediaForTesting();
    }
}
