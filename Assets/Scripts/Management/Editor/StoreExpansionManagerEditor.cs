using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(StoreExpansionManager))]
public sealed class StoreExpansionManagerEditor : Editor
{
    private string message;
    private MessageType messageType;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("가게 진행 테스트", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(Application.isPlaying
            ? "비용과 선행 조건을 건너뛰고 현재 플레이에 적용합니다. 플레이 중 저장하면 테스트 상태도 함께 저장됩니다."
            : "Play 모드에서 증축과 조리 도구 구매를 즉시 시험할 수 있습니다.", MessageType.Info);

        var manager = (StoreExpansionManager)target;
        bool ready = Application.isPlaying && manager.isActiveAndEnabled && StoreExpansionManager.Instance == manager;
        if (ready)
        {
            EditorGUILayout.LabelField("가게 단계", $"{manager.CurrentStage}단계");
            EditorGUILayout.LabelField("구매한 조리 도구", $"{manager.PurchasedCookingToolCount} / {manager.CookingToolCount}");
        }

        using (new EditorGUI.DisabledScope(!ready || manager.IsMaxStage))
        {
            string label = ready ? $"다음 증축 즉시 적용 ({manager.CurrentStage + 1}단계)" : "다음 증축 즉시 적용";
            if (manager.IsMaxStage) label = "가게 최대 단계 도달";
            if (GUILayout.Button(label))
                messageType = manager.TryExpandImmediatelyForTest(out message) ? MessageType.Info : MessageType.Warning;
        }

        var next = ready ? manager.GetCookingTool(manager.PurchasedCookingToolCount) : null;
        using (new EditorGUI.DisabledScope(!ready || next == null))
        {
            string label = next != null ? $"{next.DisplayName} 즉시 구매" : ready ? "구매할 다음 도구 없음" : "다음 조리 도구 즉시 구매";
            if (GUILayout.Button(label))
                messageType = manager.TryPurchaseToolImmediatelyForTest(out message) ? MessageType.Info : MessageType.Warning;
        }

        if (ready && !string.IsNullOrEmpty(message))
            EditorGUILayout.HelpBox(message, messageType);
    }
}
