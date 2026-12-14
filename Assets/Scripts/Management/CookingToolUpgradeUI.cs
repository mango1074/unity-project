using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class CookingToolUpgradeUI : MonoBehaviour
{
    [SerializeField] private CookingToolUpgradeManager upgradeManager;
    [SerializeField] private StoreExpansionManager expansionManager;
    [SerializeField] private MoneyManager moneyManager;

    private GameObject overlay;
    private Text moneyText;
    private Text statusText;
    private Text[] toolTitles;
    private Text[] toolDetails;
    private Button[] upgradeButtons;
    private Text[] buttonTexts;
    private readonly NpcServicePause servicePause = new NpcServicePause();
    public bool IsOpen => overlay != null && overlay.activeSelf;

    private void Awake()
    {
        if (upgradeManager == null) upgradeManager = FindAnyObjectByType<CookingToolUpgradeManager>();
        if (expansionManager == null) expansionManager = FindAnyObjectByType<StoreExpansionManager>();
        if (moneyManager == null) moneyManager = FindAnyObjectByType<MoneyManager>();
        BuildUI();
    }

    private void OnEnable()
    {
        if (moneyManager != null) moneyManager.MoneyChanged += OnMoneyChanged;
        if (expansionManager != null) expansionManager.StateChanged += Refresh;
        if (upgradeManager != null) upgradeManager.Changed += Refresh;
    }

    private void OnDisable()
    {
        if (moneyManager != null) moneyManager.MoneyChanged -= OnMoneyChanged;
        if (expansionManager != null) expansionManager.StateChanged -= Refresh;
        if (upgradeManager != null) upgradeManager.Changed -= Refresh;
        Close();
    }

    private void Update()
    {
        servicePause.Maintain();
        if (overlay != null && overlay.activeSelf && Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame) Close();
    }

    public void Toggle()
    {
        if (overlay != null && overlay.activeSelf) Close();
        else Open();
    }

    public void Open()
    {
        if (overlay == null || upgradeManager == null || expansionManager == null || moneyManager == null)
            return;
        if (IsOpen || !servicePause.TryAcquire()) return;
        overlay.SetActive(true);
        statusText.text = "구매한 조리 도구를 선택해 강화하세요.";
        Refresh();
    }

    public void Close()
    {
        if (overlay != null) overlay.SetActive(false);
        servicePause.Release();
    }

    private void Upgrade(int index)
    {
        upgradeManager.TryUpgrade(index, out string message);
        statusText.text = message;
        Refresh();
    }

    private void OnMoneyChanged(int amount) => Refresh();

    private void Refresh()
    {
        if (overlay == null || moneyManager == null || expansionManager == null || upgradeManager == null)
            return;

        moneyText.text = $"보유 금액  {moneyManager.CurrentMoney:N0}원";
        for (int i = 0; i < toolTitles.Length; i++)
        {
            PurchasableCookingTool tool = expansionManager.GetCookingTool(i);
            if (tool == null)
            {
                toolTitles[i].transform.parent.gameObject.SetActive(false);
                continue;
            }

            int level = upgradeManager.GetLevel(i);
            bool purchased = expansionManager.IsCookingToolPurchased(i);
            toolTitles[i].text = $"{tool.DisplayName}  ·  강화 {level}/{CookingToolUpgradeManager.MaxLevel}";
            toolDetails[i].text = GetEffectDescription(tool, level);
            upgradeButtons[i].interactable = purchased && level < CookingToolUpgradeManager.MaxLevel && !FirstDayTutorial.BuyingBasics;
            if (FirstDayTutorial.BuyingBasics) buttonTexts[i].text = "기본 설비 우선";
            else if (!purchased) buttonTexts[i].text = "도구 미구매";
            else if (level >= CookingToolUpgradeManager.MaxLevel) buttonTexts[i].text = "최대 강화";
            else
            {
                upgradeManager.TryGetNextCost(i, out int cost);
                buttonTexts[i].text = $"강화 {cost:N0}원";
            }
        }
    }

    private static string GetEffectDescription(PurchasableCookingTool tool, int level)
    {
        if (tool.ToolRoot != null && tool.ToolRoot.GetComponentInChildren<SliceUI>(true) != null)
            return $"손질량 +{level * 20}%  ·  진행도 감소 -{level * 10}%";
        if (tool.ToolRoot != null && tool.ToolRoot.GetComponentInChildren<Stove>(true) != null)
            return $"성공 온도 범위 양쪽 +{level * 5}°";
        return $"타이밍 조리 시간 +{level * 20}%";
    }

    private void BuildUI()
    {
        var canvasObject = new GameObject("CookingToolUpgradeCanvas", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 330;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        TavernUiTheme.ConfigureCanvas(scaler);

        overlay = new GameObject("Overlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        overlay.transform.SetParent(canvasObject.transform, false);
        RectTransform overlayRect = (RectTransform)overlay.transform;
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = overlayRect.offsetMax = Vector2.zero;
        TavernUiTheme.SkinModalBackdrop(overlay.GetComponent<Image>(), new Color(0.02f, 0.04f, 0.05f, 0.74f));

        var window = CreateImage(overlay.transform, "Window", new Color(0.92f, 0.83f, 0.67f),
            0, 0, 760, 580, true);
        if (TavernUiTheme.Active)
        {
            var header = CreateImage(window.transform, "Header", TavernUiTheme.Shade, 12, -12, 736, 58);
            TavernUiTheme.SkinLedger((RectTransform)window.transform);
            header.GetComponent<Image>().raycastTarget = false;
        }
        Text title = CreateText(window.transform, "Title", "조리 도구 강화", 25, -19, 520, 45, 27);
        title.fontStyle = FontStyle.Bold;
        if (TavernUiTheme.Active) title.color = TavernUiTheme.Cream;
        TavernUiTheme.AddCornerHerbs((RectTransform)window.transform);
        CreateButton(window.transform, "Close", "닫기  [Esc]", 624, -28, 112, 36, Close);
        moneyText = CreateText(window.transform, "Money", "", 26, -77, 520, 30, 20);
        CreateText(window.transform, "Hint", "같은 종류의 모든 도구가 함께 강화됩니다. (최대 3단계)",
            26, -106, 700, 26, 16);

        int count = expansionManager != null ? expansionManager.CookingToolCount : 0;
        toolTitles = new Text[count];
        toolDetails = new Text[count];
        upgradeButtons = new Button[count];
        buttonTexts = new Text[count];
        for (int i = 0; i < count; i++)
        {
            var row = CreateImage(window.transform, "ToolRow" + i,
                i % 2 == 0 ? new Color(0.83f, 0.73f, 0.56f) : new Color(0.87f, 0.78f, 0.62f),
                26, -144 - i * 72, 708, 65);
            if (TavernUiTheme.Active)
                TavernUiTheme.SkinSolidInset(row.GetComponent<Image>(), i % 2 == 0 ? TavernUiTheme.SlotPaper : TavernUiTheme.PanelPaper);
            toolTitles[i] = CreateText(row.transform, "Name", "", 14, -6, 485, 28, 19);
            toolTitles[i].fontStyle = FontStyle.Bold;
            toolDetails[i] = CreateText(row.transform, "Effect", "", 14, -34, 485, 22, 15);
            int index = i;
            upgradeButtons[i] = CreateButton(row.transform, "Upgrade", "", 527, -14, 164, 38,
                () => Upgrade(index));
            buttonTexts[i] = upgradeButtons[i].GetComponentInChildren<Text>();
        }

        statusText = CreateText(window.transform, "Status", "", 26, -517, 700, 36, 18);
        overlay.SetActive(false);
    }

    private static GameObject CreateImage(Transform parent, string name, Color color,
        float x, float y, float width, float height, bool centered = false)
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        child.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)child.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = centered ? new Vector2(0.5f, 0.5f) : new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        child.GetComponent<Image>().color = color;
        return child;
    }

    private static Text CreateText(Transform parent, string name, string value,
        float x, float y, float width, float height, int fontSize)
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        child.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)child.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        Text text = child.GetComponent<Text>();
        text.text = value;
        text.font = GameFonts.Regular;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleLeft;
        text.color = TavernUiTheme.Active ? TavernUiTheme.Ink : new Color(0.13f, 0.09f, 0.05f);
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(Transform parent, string name, string value,
        float x, float y, float width, float height, UnityEngine.Events.UnityAction action)
    {
        GameObject child = CreateImage(parent, name, new Color(0.17f, 0.41f, 0.32f),
            x, y, width, height);
        Button button = child.AddComponent<Button>();
        button.onClick.AddListener(action);
        Text label = CreateText(child.transform, "Label", value, 0, 0, width, height, 16);
        label.alignment = TextAnchor.MiddleCenter;
        label.color = Color.white;
        TavernUiTheme.SkinButton(button);
        return button;
    }
}
