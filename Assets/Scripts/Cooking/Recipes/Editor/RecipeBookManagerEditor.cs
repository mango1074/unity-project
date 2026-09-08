using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RecipeBookManager))]
public class RecipeBookManagerEditor : Editor
{
    private CookingRecipe selectedRecipe;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("레시피 테스트", EditorStyles.boldLabel);
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("resetMasteryOnPlay"),
                new GUIContent("Play 시작 시 숙련도 초기화",
                    "켜면 매번 숙련도와 요리 횟수 0으로 시작합니다. 기존 저장된 숙련도는 유지됩니다."));
        }
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.HelpBox(
            "Play 중에 아래 버튼을 누르세요. 테스트 해금은 저장되지 않으며 Play 종료 시 해제됩니다. " +
            "숙련도 초기화 옵션을 켜거나 아래 초기화 버튼을 누르면 이번 Play의 숙련도와 요리 횟수는 저장되지 않습니다. " +
            "기존 저장 데이터는 삭제하지 않습니다.", MessageType.Info);

        var manager = (RecipeBookManager)target;
        if (Application.isPlaying && manager.IsTestMasterySession)
            EditorGUILayout.HelpBox("현재 숙련도 테스트 모드: 기존 저장 데이터와 분리하여 진행 중입니다.", MessageType.Info);
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            if (GUILayout.Button("숙련도 / 요리 횟수 초기화 (이번 Play만)"))
                manager.TestResetMastery();

            if (GUILayout.Button("전체 레시피 해금 (이번 Play만)"))
                manager.TestUnlockAllRecipes();

            selectedRecipe = (CookingRecipe)EditorGUILayout.ObjectField(
                "테스트할 레시피", selectedRecipe, typeof(CookingRecipe), false);
            using (new EditorGUI.DisabledScope(selectedRecipe == null))
            {
                if (GUILayout.Button("선택 레시피 해금 (이번 Play만)"))
                    manager.TestUnlockRecipe(selectedRecipe);
            }

            if (GUILayout.Button("테스트 해금 해제"))
                manager.TestClearRecipeUnlocks();
        }
    }
}
