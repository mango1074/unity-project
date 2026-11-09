using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// 마감 정산표 패널을 코드로 만들어 줍니다.
/// 실행 중에 DailyReportUI가 스스로 호출하고, 에디터 도구도 같은 배치를 씁니다.
public static class DailyReportLayoutBuilder
{
    public static readonly Color Dim = new Color(0.03f, 0.025f, 0.02f, 0.78f);
    public static readonly Color Paper = new Color(0.94f, 0.91f, 0.84f);
    public static readonly Color Ink = new Color(0.12f, 0.1f, 0.08f);
    public static readonly Color Brown = new Color(0.32f, 0.2f, 0.13f);

    /// 만들어진 조각들입니다. DailyReportUI가 이 참조를 그대로 들고 씁니다.
    public struct Parts
    {
        public GameObject Panel;
        public TMP_Text TitleText;
        public TMP_Text RevenueText;
        public TMP_Text CustomerText;
        public TMP_Text GradeText;
        public TMP_Text RatingText;
        public Button ConfirmButton;
    }

    /// parent 아래에 정산표 패널을 만듭니다. 만든 직후에는 꺼진 상태입니다.
    public static Parts Build(Transform parent)
    {
        TMP_FontAsset font = FindFont();

        RectTransform panel = CreateImage("DailyReportPanel", parent, Dim);
        Stretch(panel);
        panel.SetAsLastSibling();

        RectTransform window = CreateImage("Window", panel, Paper);
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        window.sizeDelta = new Vector2(640f, 440f);
        if (Application.isPlaying)
        {
            TavernUiTheme.SkinPanel(window.GetComponent<Image>());
            TavernUiTheme.AddCornerHerbs(window);
        }

        RectTransform header = CreateImage("Header", window, Brown);
        header.anchorMin = new Vector2(0f, 1f);
        header.anchorMax = new Vector2(1f, 1f);
        header.pivot = new Vector2(0.5f, 1f);
        header.anchoredPosition = Vector2.zero;
        header.sizeDelta = new Vector2(0f, 72f);

        TextMeshProUGUI title = CreateText(
            "TitleText", header, font, 32f, Paper, TextAlignmentOptions.Center);
        Stretch(title.rectTransform);
        title.text = "마감";
        if (Application.isPlaying)
        {
            TavernUiTheme.SkinDark(header.GetComponent<Image>());
        }

        TextMeshProUGUI revenue = CreateRow("RevenueText", window, font, -108f);
        TextMeshProUGUI customer = CreateRow("CustomerText", window, font, -160f);
        TextMeshProUGUI grade = CreateRow("GradeText", window, font, -212f);
        TextMeshProUGUI rating = CreateRow("RatingText", window, font, -264f);

        revenue.text = "매출";
        customer.text = "손님";
        grade.text = "평균 등급";
        rating.text = "가게 평점";

        RectTransform buttonRect = CreateImage("ConfirmButton", window, Brown);
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(0.5f, 0f);
        buttonRect.pivot = new Vector2(0.5f, 0f);
        buttonRect.anchoredPosition = new Vector2(0f, 34f);
        buttonRect.sizeDelta = new Vector2(220f, 58f);

        var confirmButton = buttonRect.gameObject.AddComponent<Button>();
        confirmButton.targetGraphic = buttonRect.GetComponent<Image>();

        TextMeshProUGUI buttonLabel = CreateText(
            "Label", buttonRect, font, 26f, Paper, TextAlignmentOptions.Center);
        Stretch(buttonLabel.rectTransform);
        buttonLabel.text = "확인";
        if (Application.isPlaying) TavernUiTheme.SkinButton(confirmButton);

        panel.gameObject.SetActive(false);

        return new Parts
        {
            Panel = panel.gameObject,
            TitleText = title,
            RevenueText = revenue,
            CustomerText = customer,
            GradeText = grade,
            RatingText = rating,
            ConfirmButton = confirmButton,
        };
    }

    /// 패널을 올릴 캔버스를 찾습니다. 없으면 전용 캔버스를 새로 만듭니다.
    public static Canvas ResolveCanvas(Component context)
    {
        if (context != null)
        {
            Canvas parentCanvas = context.GetComponentInParent<Canvas>();

            if (parentCanvas != null)
            {
                return parentCanvas.rootCanvas;
            }
        }

        // 경영 UI가 올라가 있는 캔버스를 우선 씁니다.
        var managementUI = Object.FindAnyObjectByType<StoreManagementUI>();

        if (managementUI != null)
        {
            Canvas managementCanvas = managementUI.GetComponentInParent<Canvas>();

            if (managementCanvas != null)
            {
                return managementCanvas.rootCanvas;
            }
        }

        Canvas anyCanvas = Object.FindAnyObjectByType<Canvas>();

        if (anyCanvas != null)
        {
            return anyCanvas.rootCanvas;
        }

        return CreateCanvas();
    }

    /// 버튼을 누르려면 EventSystem이 있어야 합니다. 없으면 만들어 둡니다.
    public static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        var eventSystemObject = new GameObject(
            "EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Debug.Log("[DailyReport] EventSystem이 없어 새로 만들었습니다.", eventSystemObject);
    }

    /// 씬에서 쓰고 있는 글씨체 중 한글을 표시할 수 있는 것을 고릅니다.
    /// 기본 글씨체(LiberationSans)에는 한글이 없어서 그대로 쓰면 글자가 네모로 깨집니다.
    public static TMP_FontAsset FindFont()
    {
        TMP_Text[] texts = Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include);
        TMP_FontAsset firstFont = null;

        foreach (TMP_Text text in texts)
        {
            if (text.font == null)
            {
                continue;
            }

            if (SupportsKorean(text.font))
            {
                return text.font;
            }

            if (firstFont == null)
            {
                firstFont = text.font;
            }
        }

        if (SupportsKorean(TMP_Settings.defaultFontAsset))
        {
            return TMP_Settings.defaultFontAsset;
        }

        Debug.LogWarning(
            "[UI] 씬에서 한글 글씨체를 찾지 못했습니다. "
            + "한글 TMP 글씨체(예: Assets/Fonts/NanumGothic SDF)를 쓰는 글자를 씬에 하나 이상 두세요.");
        return firstFont != null ? firstFont : TMP_Settings.defaultFontAsset;
    }

    private static bool SupportsKorean(TMP_FontAsset font)
    {
        // 동적 글씨체는 아직 아틀라스에 없는 글자도 원본 글꼴에서 바로 추가할 수 있습니다.
        return font != null && font.HasCharacter('가', true, true);
    }

    private static Canvas CreateCanvas()
    {
        var canvasObject = new GameObject(
            "DailyReportCanvas",
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );

        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        Debug.Log("[DailyReport] 씬에 Canvas가 없어 새로 만들었습니다.", canvasObject);
        if (Application.isPlaying) TavernUiTheme.ConfigureCanvas(scaler);
        return canvas;
    }

    private static RectTransform CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        go.AddComponent<Image>().color = color;
        return rect;
    }

    private static TextMeshProUGUI CreateText(
        string name,
        Transform parent,
        TMP_FontAsset font,
        float fontSize,
        Color color,
        TextAlignmentOptions alignment
    )
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        var text = go.AddComponent<TextMeshProUGUI>();

        if (font != null)
        {
            text.font = font;
        }

        text.fontSize = fontSize;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    /// 창 위쪽을 기준으로 y만큼 내려온 자리에 가로로 꽉 찬 한 줄을 만듭니다.
    private static TextMeshProUGUI CreateRow(
        string name, RectTransform window, TMP_FontAsset font, float y)
    {
        TextMeshProUGUI text = CreateText(
            name, window, font, 26f, Ink, TextAlignmentOptions.MidlineLeft);

        RectTransform rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = new Vector2(-80f, 40f); // 좌우 40px 여백
        rect.anchoredPosition = new Vector2(0f, y);
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
