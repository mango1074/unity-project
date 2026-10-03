using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 마감 정산표 UI를 씬에 미리 만들어 두는 에디터 전용 도구입니다.
// 실행 중에는 DailyReportUI가 알아서 패널을 만들기 때문에 필수는 아니고,
// 색이나 배치를 인스펙터에서 직접 손보고 싶을 때 쓰면 됩니다.
// 기존 오브젝트는 건드리지 않으므로 마음에 안 들면 Ctrl+Z 또는 삭제하면 됩니다.
public static class DailyReportLayoutUtility
{
    [MenuItem("Tools/Management/마감 정산표 UI 만들기")]
    public static void Build()
    {
        if (Application.isPlaying)
        {
            Debug.LogError("[DailyReportLayout] 편집 모드에서 실행하세요.");
            return;
        }

        if (Object.FindAnyObjectByType<DailyReportUI>() != null)
        {
            Debug.LogWarning(
                "[DailyReportLayout] 씬에 이미 DailyReportUI가 있습니다. "
                + "다시 만들려면 기존 것을 먼저 지우세요."
            );
            return;
        }

        // 새로 만든 캔버스만 Undo 대상으로 등록해야 기존 캔버스가 지워지지 않습니다.
        bool canvasAlreadyExisted = Object.FindAnyObjectByType<Canvas>() != null;
        Canvas canvas = DailyReportLayoutBuilder.ResolveCanvas(null);

        if (canvas == null)
        {
            Debug.LogError("[DailyReportLayout] 올릴 Canvas를 찾지 못했습니다.");
            return;
        }

        if (!canvasAlreadyExisted)
        {
            Undo.RegisterCreatedObjectUndo(canvas.gameObject, "Create Daily Report UI");
        }

        DailyReportLayoutBuilder.EnsureEventSystem();

        // 패널과 같은 오브젝트에 DailyReportUI를 붙이면 패널을 끌 때 컴포넌트도 같이 꺼집니다.
        // 그래서 부모 오브젝트를 하나 두고 그 아래에 패널을 만듭니다.
        var root = new GameObject("DailyReportUI", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Create Daily Report UI");
        var rootRect = (RectTransform)root.transform;
        rootRect.SetParent(canvas.transform, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;
        rootRect.SetAsLastSibling();

        DailyReportLayoutBuilder.Parts parts = DailyReportLayoutBuilder.Build(rootRect);

        var reportUI = root.AddComponent<DailyReportUI>();

        var uiFields = new SerializedObject(reportUI);
        uiFields.FindProperty("panel").objectReferenceValue = parts.Panel;
        uiFields.FindProperty("titleText").objectReferenceValue = parts.TitleText;
        uiFields.FindProperty("revenueText").objectReferenceValue = parts.RevenueText;
        uiFields.FindProperty("customerText").objectReferenceValue = parts.CustomerText;
        uiFields.FindProperty("gradeText").objectReferenceValue = parts.GradeText;
        uiFields.FindProperty("ratingText").objectReferenceValue = parts.RatingText;
        uiFields.FindProperty("confirmButton").objectReferenceValue = parts.ConfirmButton;
        uiFields.ApplyModifiedPropertiesWithoutUndo();

        // DailyReportManager가 없으면 만들어 연결합니다.
        var manager = Object.FindAnyObjectByType<DailyReportManager>();

        if (manager == null)
        {
            var managerObject = new GameObject("DailyReportManager");
            Undo.RegisterCreatedObjectUndo(managerObject, "Create Daily Report Manager");
            manager = Undo.AddComponent<DailyReportManager>(managerObject);
        }

        var managerFields = new SerializedObject(manager);
        managerFields.FindProperty("reportUI").objectReferenceValue = reportUI;
        managerFields.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = parts.Panel;

        Debug.Log(
            "[DailyReportLayout] 마감 정산표 UI를 만들었습니다. "
            + "DailyReportManager의 톱니바퀴 메뉴 > Test/정산표 미리보기로 확인해 보세요.",
            parts.Panel
        );
    }
}
