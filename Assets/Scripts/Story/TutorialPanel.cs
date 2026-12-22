using System;
using UnityEngine;
using UnityEngine.UI;

public class TutorialPanel : MonoBehaviour
{
    private const float StripHeight = 32f;
    private static TutorialPanel current;
    internal static float BottomInset => current != null && !current.closed && current.isActiveAndEnabled ? StripHeight : 0f;
    internal static bool IsCardVisible => current != null && !current.closed && current.canvas != null &&
        current.canvas.enabled && current.card != null && current.card.gameObject.activeSelf;

    private static readonly Color DoneColor = new Color32(150, 222, 128, 255);

    private Canvas canvas;
    private RectTransform card, strip, arrow;
    private GameObject finishButton;
    internal void ShowFinish(bool visible) => finishButton.SetActive(visible);
    private GameObject skipButton;
    private Text progress, title, detail, stripText;
    private Transform target;
    private bool closed;

    internal static TutorialPanel Create(Transform owner, Action skip)
    {
        var root = new GameObject("TutorialCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(owner, false);
        var panel = root.AddComponent<TutorialPanel>();
        panel.Build(skip);
        current = panel;
        return panel;
    }

    internal void Show(string progressText, string titleText, string detailText, Transform newTarget)
    {
        progress.gameObject.SetActive(!finishButton.activeSelf);
        progress.text = progressText ?? string.Empty;
        skipButton.SetActive(progressText != null);
        title.text = titleText;
        title.color = TavernUiTheme.Gold;
        detail.text = detailText;
        stripText.text = $"<color=#F4C274>{titleText}</color>   {detailText}";
        target = newTarget;
        FitText();
    }

    internal void ShowDone(string titleText)
    {
        ShowFinish(false);
        title.text = $"완료!  {titleText}";
        title.color = DoneColor;
        detail.text = string.Empty;
        stripText.text = $"<color=#96DE80>완료!  {titleText}</color>";
        target = null;
        FitText();
    }

    internal void Close()
    {
        if (closed) return;
        closed = true;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    private void LateUpdate()
    {
        Manager manager = Manager.Instance;
        bool blocked = GameSaveManager.BlocksGameplayInput ||
            manager?.Vitality?.IsDead == true ||
            (DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing) ||
            StoreExpansionManager.Instance?.PlacementMode?.IsOpen == true;
        // 다른 창이 열려 있으면 아래쪽 한 줄로 줄인다.
        bool windowOpen = manager != null && (manager.isInteracting || Time.timeScale <= 0f);
        canvas.enabled = !blocked;
        card.gameObject.SetActive(!windowOpen);
        strip.gameObject.SetActive(windowOpen);
        UpdateArrow(!blocked && !windowOpen);
        FitText();
    }

    private void UpdateArrow(bool allowed)
    {
        Camera view = Camera.main;
        bool visible = allowed && target != null && view != null;
        arrow.gameObject.SetActive(visible);
        if (!visible) return;

        Vector2 point = view.WorldToScreenPoint(target.position + Vector3.up * 0.9f);
        float margin = 60f * canvas.scaleFactor;
        var inside = new Rect(margin, margin, Screen.width - margin * 2f, Screen.height - margin * 3f);
        Vector2 clamped = new Vector2(
            Mathf.Clamp(point.x, inside.xMin, inside.xMax), Mathf.Clamp(point.y, inside.yMin, inside.yMax));
        bool offScreen = clamped != point;
        Vector2 direction = offScreen
            ? (point - new Vector2(Screen.width, Screen.height) * 0.5f).normalized
            : Vector2.down;

        float bob = Mathf.Sin(Time.unscaledTime * 6f) * 6f * canvas.scaleFactor;
        arrow.position = clamped + direction * bob;
        arrow.rotation = Quaternion.FromToRotation(Vector3.down, direction);
    }

    private void Build(Action skip)
    {
        canvas = GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;
        // 픽셀 글꼴을 소수 배율로 축소하거나 Best Fit으로 줄이지 않는다.
        var scaler = GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        canvas.pixelPerfect = true;

        arrow = Box("Arrow", transform, new Vector2(40f, 40f)).rectTransform;
        var arrowImage = arrow.GetComponent<Image>();
        arrowImage.sprite = Resources.Load<Sprite>("Tutorial/Arrow");
        arrowImage.preserveAspect = true;
        arrowImage.raycastTarget = false;

        Image cardImage = Box("Card", transform, new Vector2(440f, 138f));
        card = cardImage.rectTransform;
        card.anchorMin = card.anchorMax = card.pivot = Vector2.zero;
        card.anchoredPosition = new Vector2(16f, 16f);
        cardImage.raycastTarget = false;
        if (!TavernUiTheme.SkinDark(cardImage)) cardImage.color = TavernUiTheme.Shade;

        progress = Label("Progress", card, 22, 18f, -12f, 280f, 28f);
        progress.color = TavernUiTheme.Cream;
        title = Label("Title", card, 22, 18f, -34f, 404f, 30f);
        detail = Label("Detail", card, 22, 18f, -76f, 404f, 62f);
        detail.alignment = TextAnchor.UpperLeft;

        Image buttonImage = Box("Skip", card, new Vector2(120f, 32f));
        skipButton = buttonImage.gameObject;
        RectTransform buttonRect = buttonImage.rectTransform;
        buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = Vector2.one;
        buttonRect.anchoredPosition = new Vector2(-12f, -10f);
        var button = buttonImage.gameObject.AddComponent<Button>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => skip());
        Text skipLabel = Label("Label", buttonRect, 22, 0f, 0f, 120f, 32f);
        skipLabel.alignment = TextAnchor.MiddleCenter;
        skipLabel.text = "건너뛰기";
        TavernUiTheme.SkinButton(button);

        var finish = Box("FinishDinner", card, new Vector2(120, 32));
        finishButton = finish.gameObject;
        var finishRect = finish.rectTransform;
        finishRect.anchorMin = finishRect.anchorMax = finishRect.pivot = new Vector2(0, 1);
        finishRect.anchoredPosition = new Vector2(18, -10);
        var close = finishButton.AddComponent<Button>();
        close.navigation = new Navigation { mode = Navigation.Mode.None };
        close.onClick.AddListener(() => StoreManager.Instance?.FinishFirstDinner());
        var caption = Label("Label", finishRect, 20, 0, 0, 120, 32);
        caption.text = "정상 마감";
        caption.alignment = TextAnchor.MiddleCenter;
        TavernUiTheme.SkinButton(close);
        ShowFinish(false);

        Image stripImage = Box("Strip", transform, new Vector2(0f, StripHeight));
        strip = stripImage.rectTransform;
        strip.anchorMin = Vector2.zero;
        strip.anchorMax = Vector2.right;
        strip.pivot = new Vector2(0.5f, 0f);
        strip.anchoredPosition = Vector2.zero;
        stripImage.color = new Color(0.1f, 0.06f, 0.07f, 0.9f);
        stripImage.raycastTarget = false;
        stripText = Label("Text", strip, 22, 0f, 0f, 0f, 0f);
        stripText.rectTransform.anchorMin = Vector2.zero;
        stripText.rectTransform.anchorMax = Vector2.one;
        stripText.rectTransform.offsetMin = new Vector2(12f, 12f);
        stripText.rectTransform.offsetMax = new Vector2(-12f, -12f);
        stripText.alignment = TextAnchor.MiddleCenter;
        FitText();
    }

    private void FitText()
    {
        if (detail == null || stripText == null) return;
        float scale = Mathf.Max(1, Mathf.Floor(Screen.height / 800f));
        GetComponent<CanvasScaler>().scaleFactor = scale;
        float screenWidth = Screen.width / scale;
        float width = Mathf.Min(560, Mathf.Max(200, screenWidth - 32));
        float textWidth = width - 36;
        title.rectTransform.sizeDelta = new Vector2(textWidth, 30);
        float titleHeight = Mathf.Ceil(title.preferredHeight);
        title.rectTransform.anchoredPosition = new Vector2(18, -48);
        title.rectTransform.sizeDelta = new Vector2(textWidth, titleHeight);
        detail.rectTransform.sizeDelta = new Vector2(textWidth, 0);
        float detailHeight = Mathf.Ceil(detail.preferredHeight);
        detail.rectTransform.anchoredPosition = new Vector2(18, -56 - titleHeight);
        detail.rectTransform.sizeDelta = new Vector2(textWidth, detailHeight);
        card.sizeDelta = new Vector2(width, 72 + titleHeight + detailHeight);
        strip.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Ceil(stripText.preferredHeight) + 24);
    }

    private static Image Box(string boxName, Transform parent, Vector2 size)
    {
        var image = new GameObject(boxName, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.rectTransform.sizeDelta = size;
        return image;
    }

    private static Text Label(string labelName, Transform parent, int size, float x, float y, float width, float height)
    {
        var label = new GameObject(labelName, typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        RectTransform rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        label.font = GameFonts.Regular;
        label.fontSize = size;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = TavernUiTheme.Cream;
        label.raycastTarget = false;
        return label;
    }
}
