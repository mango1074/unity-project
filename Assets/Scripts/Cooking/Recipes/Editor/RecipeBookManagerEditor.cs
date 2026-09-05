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
        EditorGUILayout.HelpBox(
            "Play 중에 아래 버튼을 누르세요. 테스트 해금은 저장되지 않으며 Play 종료 시 해제됩니다. " +
            "요리로 얻은 숙련도는 기존 자동 저장 설정을 따릅니다.", MessageType.Info);

        var manager = (RecipeBookManager)target;
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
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
