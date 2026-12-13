using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// 정은기 씬과 통합씬에서 레시피북을 다시 배치하는 에디터 전용 도구입니다.
public static class RecipeBookLayoutUtility
{
    private static readonly Color Paper = new Color(0.96f, 0.93f, 0.85f);
    private static readonly Color Ink = new Color(0.025f, 0.02f, 0.015f);
    private static readonly Color Brown = new Color(0.065f, 0.04f, 0.025f);
    private static Font font;

    [MenuItem("Tools/Cooking/정은기 레시피북 UI 정리")]
    public static void Rebuild()
    {
        var scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || !TavernUiTheme.IsMainScene(scene.path))
            throw new System.InvalidOperationException("정은기 씬 또는 통합씬의 편집 모드에서 실행하세요.");

        var ui = Object.FindFirstObjectByType<RecipeBookUI>();
        if (ui == null) throw new System.InvalidOperationException("RecipeBookUI가 없습니다.");
        var serialized = new SerializedObject(ui);
        var oldPanel = serialized.FindProperty("panel").objectReferenceValue as GameObject;
        var oldText = serialized.FindProperty("detailName").objectReferenceValue as Text;
        font = oldText != null ? oldText.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Undo.RecordObject(ui, "Refine Recipe Book");
        if (oldPanel != null) Undo.DestroyObjectImmediate(oldPanel);

        RectTransform overlay = ImageRect("RecipeBookPanel", ui.transform, new Color(0.03f, 0.025f, 0.02f, 0.82f));
        Stretch(overlay);
        Undo.RegisterCreatedObjectUndo(overlay.gameObject, "Create Recipe Book Layout");
        RectTransform window = ImageRect("BookWindow", overlay, new Color(0.86f, 0.81f, 0.7f));
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.sizeDelta = new Vector2(1080f, 720f);
        var shadow = window.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(8f, -8f);

        var header = ImageRect("Header", window, Brown);
        Place(header, 0, 0, 1080, 80);
        var title = Label("Title", header, "요리 레시피북", 32);
        title.color = Paper; title.fontStyle = FontStyle.Bold;
        Place(title.rectTransform, 28, 13, 800, 54);
        var closeRect = ImageRect("CloseButton", header, new Color(0.5f, 0.28f, 0.2f));
        Place(closeRect, 1000, 16, 56, 48);
        var close = closeRect.gameObject.AddComponent<Button>();
        close.targetGraphic = closeRect.GetComponent<Image>();
        var x = Label("Label", closeRect, "닫기", 18);
        Stretch(x.rectTransform); x.alignment = TextAnchor.MiddleCenter; x.color = Paper;

        var listTitle = Label("ListTitle", window, "요리 목록", 22);
        Place(listTitle.rectTransform, 24, 96, 328, 32);
        listTitle.fontStyle = FontStyle.Bold;
        RectTransform listContent;
        var list = Scroll("RecipeScrollView", window, out listContent);
        Place(list.transform as RectTransform, 20, 140, 340, 524);
        var templateRect = ImageRect("EntryTemplate", listContent, Paper);
        templateRect.sizeDelta = new Vector2(300, 94);
        var templateHeight = templateRect.gameObject.AddComponent<LayoutElement>();
        templateHeight.preferredHeight = 94;
        var template = templateRect.gameObject.AddComponent<Button>();
        template.targetGraphic = templateRect.GetComponent<Image>();
        var colors = template.colors;
        colors.highlightedColor = new Color(0.92f, 0.85f, 0.69f);
        colors.pressedColor = new Color(0.78f, 0.68f, 0.49f);
        template.colors = colors;
        var icon = ImageRect("Icon", templateRect, Color.white);
        Place(icon, 12, 13, 64, 64);
        icon.GetComponent<Image>().preserveAspect = true;
        icon.GetComponent<Image>().raycastTarget = false;
        var entryName = Label("NameText", templateRect, "요리 이름", 22);
        Place(entryName.rectTransform, 90, 10, 202, 46);
        entryName.resizeTextForBestFit = true; entryName.resizeTextMinSize = 16; entryName.resizeTextMaxSize = 22;
        entryName.fontStyle = FontStyle.Bold;
        var lockText = Label("LockText", templateRect, "미획득", 18);
        Place(lockText.rectTransform, 90, 57, 202, 28);
        template.gameObject.SetActive(false);
        var empty = Label("EmptyText", list.viewport, "표시할 레시피가 없습니다", 20);
        Stretch(empty.rectTransform); empty.alignment = TextAnchor.MiddleCenter;
        empty.gameObject.SetActive(false);

        var detailTitle = Label("DetailsTitle", window, "레시피 안내", 22);
        Place(detailTitle.rectTransform, 392, 96, 630, 32);
        detailTitle.fontStyle = FontStyle.Bold;
        RectTransform detailContent;
        var details = Scroll("DetailScrollView", window, out detailContent);
        Place(details.transform as RectTransform, 384, 140, 676, 524);
        details.GetComponent<Image>().color = Paper;
        var detailLayout = detailContent.GetComponent<VerticalLayoutGroup>();
        detailLayout.padding = new RectOffset(22, 22, 20, 24);
        detailLayout.spacing = 22;
        var intro = Rect("DishHeader", detailContent);
        intro.gameObject.AddComponent<LayoutElement>().preferredHeight = 132;
        var frame = ImageRect("DetailIconFrame", intro, new Color(0.88f, 0.85f, 0.75f));
        Place(frame, 0, 0, 132, 132);
        var detailIcon = ImageRect("DetailIcon", frame, Color.white).GetComponent<Image>();
        Stretch(detailIcon.rectTransform, 12); detailIcon.preserveAspect = true;
        detailIcon.raycastTarget = false; detailIcon.enabled = false;
        var name = Label("DetailName", intro, "아직 획득하지 않은 레시피", 28);
        name.rectTransform.anchorMin = new Vector2(0, 0);
        name.rectTransform.anchorMax = Vector2.one;
        name.rectTransform.offsetMin = new Vector2(154, 0);
        name.rectTransform.offsetMax = Vector2.zero;
        name.alignment = TextAnchor.MiddleLeft;
        name.fontStyle = FontStyle.Bold;
        name.resizeTextForBestFit = true; name.resizeTextMinSize = 20; name.resizeTextMaxSize = 28;

        var description = Body("DetailDescription", detailContent,
            "레시피를 획득하면 재료와 조리 순서를 확인할 수 있습니다.");
        var mastery = Body("DetailMastery", detailContent, "숙련도\n???");
        mastery.color = new Color(0.035f, 0.10f, 0.05f);
        var ingredients = Body("DetailIngredients", detailContent, "필요 재료\n???");
        var steps = Body("DetailSteps", detailContent, "조리 순서\n???");
        var footer = Label("Footer", window, "마우스 휠: 목록 / 상세 스크롤     ·     R / ESC: 닫기", 18);
        Place(footer.rectTransform, 24, 676, 1032, 28);
        footer.alignment = TextAnchor.MiddleCenter;

        serialized.Update();
        Set(serialized, "panel", overlay.gameObject);
        Set(serialized, "bookWindow", window);
        Set(serialized, "detailScroll", details);
        Set(serialized, "listTitle", listTitle);
        Set(serialized, "contentRoot", listContent);
        Set(serialized, "entryTemplate", template);
        Set(serialized, "closeButton", close);
        Set(serialized, "emptyText", empty);
        Set(serialized, "detailIcon", detailIcon);
        Set(serialized, "detailName", name);
        Set(serialized, "detailDescription", description);
        Set(serialized, "detailMastery", mastery);
        Set(serialized, "detailIngredients", ingredients);
        Set(serialized, "detailSteps", steps);
        serialized.ApplyModifiedProperties();
        overlay.gameObject.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = LayerMask.NameToLayer("UI");
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static RectTransform ImageRect(string name, Transform parent, Color color)
    {
        var rect = Rect(name, parent);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    private static Text Label(string name, Transform parent, string value, int size)
    {
        var label = Rect(name, parent).gameObject.AddComponent<Text>();
        label.font = font; label.text = value; label.fontSize = size; label.color = Ink;
        label.raycastTarget = false; label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private static Text Body(string name, Transform parent, string value)
    {
        var label = Label(name, parent, value, 22);
        label.alignment = TextAnchor.UpperLeft;
        label.lineSpacing = 1.15f;
        return label;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect, float inset = 0)
    {
        rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.one * inset; rect.offsetMax = Vector2.one * -inset;
    }

    private static ScrollRect Scroll(string name, Transform parent, out RectTransform content)
    {
        var rect = ImageRect(name, parent, new Color(0.81f, 0.77f, 0.67f));
        var scroll = rect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35;
        var viewport = Rect("Viewport", rect);
        Stretch(viewport, 6); viewport.offsetMax = new Vector2(-20, -6);
        viewport.gameObject.AddComponent<RectMask2D>();
        content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1); content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandHeight = false; layout.childForceExpandWidth = true;
        layout.spacing = 8; layout.padding = new RectOffset(4, 4, 4, 4);
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport; scroll.content = content;

        var track = ImageRect("Scrollbar", rect, new Color(0.76f, 0.71f, 0.61f));
        track.anchorMin = new Vector2(1, 0); track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-13, 6); track.offsetMax = new Vector2(-5, -6);
        var handle = ImageRect("Handle", track, Brown); Stretch(handle);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle; bar.targetGraphic = handle.GetComponent<Image>();
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return scroll;
    }

    private static void Set(SerializedObject target, string field, Object value)
    {
        target.FindProperty(field).objectReferenceValue = value;
    }
}
