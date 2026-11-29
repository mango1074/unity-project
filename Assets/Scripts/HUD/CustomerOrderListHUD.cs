using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;


[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class CustomerOrderListHUD : MonoBehaviour
{
    [Header("배치")]
    [Tooltip("화면 왼쪽 위 모서리에서 패널까지의 거리 (x: 오른쪽, y: 아래쪽은 음수)")]
    [SerializeField] private Vector2 screenOffset = new Vector2(20f, -90f);
    [Min(80f)]
    [SerializeField] private float panelWidth = 230f;
    [Min(24f)]
    [SerializeField] private float rowHeight = 68f;
    [Min(0f)]
    [SerializeField] private float rowSpacing = 6f;
    [Tooltip("한 번에 화면에 표시할 최대 주문 줄 수입니다. 더 많은 주문은 스크롤해서 볼 수 있습니다.")]
    [Min(1)]
    [SerializeField] private int maximumRows = 8;
    [Tooltip("기다리는 손님이 없으면 패널을 숨김")]
    [SerializeField] private bool hideWhenEmpty = true;

    [Header("글씨체")]
    [Tooltip("한글 글씨체 자동 찾기")]
    [SerializeField] private TMP_FontAsset fontOverride;

    [Header("색")]
    [SerializeField] private Color panelColor = new Color(0.08f, 0.07f, 0.06f, 0.72f);
    [SerializeField] private Color rowColor = new Color(1f, 1f, 1f, 0.08f);
    [SerializeField] private Color textColor = new Color(0.94f, 0.91f, 0.84f);
    [SerializeField] private Color barBackgroundColor = new Color(0.12f, 0.12f, 0.14f, 0.85f);
    [Tooltip("시간이 넉넉할 때의 색입니다. 손님 머리 위 막대와 같은 색을 기본값")]
    [SerializeField] private Color fullColor = new Color(0.35f, 0.82f, 0.38f);
    [SerializeField] private Color middleColor = new Color(0.95f, 0.83f, 0.3f);
    [SerializeField] private Color emptyColor = new Color(0.9f, 0.3f, 0.3f);

    [Header("경고 연출")]
    [Tooltip("남은 인내심이 이 비율 아래로 내려가면 줄이 빨갛게 깜빡임")]
    [Range(0f, 1f)]
    [SerializeField] private float urgentThreshold = 0.25f;
    [SerializeField] private Color urgentColor = new Color(0.9f, 0.25f, 0.25f, 0.45f);
    [Min(0.1f)]
    [SerializeField] private float urgentPulseSpeed = 6f;
    [Tooltip("주문과 다른 음식을 올렸을 때 아이콘을 빨갛게 물들이는 시간")]
    [Min(0f)]
    [SerializeField] private float rejectFlashDuration = 0.45f;
    [SerializeField] private Color rejectColor = new Color(1f, 0.35f, 0.35f);

    private const float HeaderHeight = 34f;
    private const float Padding = 8f;

    private class Row
    {
        public RectTransform Root;
        public Image Background;
        public Image Icon;
        public RectTransform Fill;
        public Image FillImage;
        public TMP_Text TableName;
        public TMP_Text DishName;
        public TMP_Text RemainingTime;
        public TMP_Text SeatName;
        public CustomerNPC Customer;
    }

    private RectTransform panel;
    private Image panelImage;
    private RectTransform orderContent;
    private ScrollRect orderScroll;
    private TMP_Text headerText, serviceStatus, stationStatus;
    private TMP_Text overflowText;
    private readonly List<Row> rows = new List<Row>();
    private TMP_FontAsset font;
    private TableSlot highlightedTable;
    private int lastShownCount = -1;
    private int lastOverflowCount = -1;
    private int lastStationCount = -1;
    private bool usesServiceStatus;
    private int serviceLines;
    private float nextStationRefresh;
    private readonly List<CustomerNPC> visibleOrders = new List<CustomerNPC>();
    private readonly List<CookingStationIndicator> stationIndicators = new List<CookingStationIndicator>();
    private readonly StringBuilder stationText = new StringBuilder();

    /// 씬에 주문 목록이 없으면 캔버스 아래에 하나 만듭니다.
    public static CustomerOrderListHUD EnsureExists()
    {
        CustomerOrderListHUD existing = FindAnyObjectByType<CustomerOrderListHUD>(FindObjectsInactive.Include);

        if (existing != null)
        {
            return existing;
        }

        Canvas canvas = DailyReportLayoutBuilder.ResolveCanvas(null);
        var hudObject = new GameObject("CustomerOrderListHUD", typeof(RectTransform));
        hudObject.transform.SetParent(canvas.transform, false);
        return hudObject.AddComponent<CustomerOrderListHUD>();
    }

    private void Awake()
    {
        // 캔버스 밖에 붙어 있으면 그려지지 않으므로 캔버스 아래로 옮깁니다.
        if (GetComponentInParent<Canvas>() == null)
        {
            transform.SetParent(DailyReportLayoutBuilder.ResolveCanvas(null).transform, false);
        }

        Build();
    }

    private void LateUpdate()
    {
        var store = StoreManager.Instance;
        bool daily = store?.UsesDailyMenu == true;
        bool inside = !daily || store.IsPlayerInServiceArea;
        visibleOrders.Clear();
        int waiting = 0;
        foreach (var customer in CustomerNPC.OrderingCustomers)
        {
            if (customer == null || !customer.HasOrder) continue;
            waiting++;
            if (inside) visibleOrders.Add(customer);
        }
        visibleOrders.Sort(CompareUrgency);

        if (Time.unscaledTime >= nextStationRefresh)
        {
            nextStationRefresh = Time.unscaledTime + 0.2f;
            serviceLines = RefreshStationStatus(daily && inside, store);
        }
        int stationCount = daily && inside ? serviceLines : 0;
        int orderCount = visibleOrders.Count;
        int shownCount = Mathf.Min(orderCount, daily ? Mathf.Min(maximumRows, 4) : maximumRows);
        int overflowCount = orderCount - shownCount;
        bool showServiceStatus = daily && store.IsStoreOpen;
        bool visible = waiting > 0 || stationCount > 0 || !hideWhenEmpty || (showServiceStatus && inside);
        panel.gameObject.SetActive(visible);
        if (!visible)
        {
            lastShownCount = -1;
            return;
        }

        if (shownCount != lastShownCount || overflowCount != lastOverflowCount || stationCount != lastStationCount ||
            showServiceStatus != usesServiceStatus)
        {
            usesServiceStatus = showServiceStatus;
            ResizePanel(shownCount, overflowCount, stationCount);
            lastShownCount = shownCount;
            lastOverflowCount = overflowCount;
            lastStationCount = stationCount;
        }

        headerText.SetText("주문 {0}건", waiting);
        serviceStatus.gameObject.SetActive(showServiceStatus);
        if (showServiceStatus)
            serviceStatus.text = !inside ? "외출 중 · 신규 접수 중지" : store.IsOrderIntakePaused
                ? "접수 중지 · P 다시 받기" : "접수 중 · P 잠시 멈추기";

        for (int i = 0; i < orderCount; i++) ApplyRow(GetRow(i), visibleOrders[i]);
        for (int i = 0; i < rows.Count; i++) rows[i].Root.gameObject.SetActive(i < orderCount);
    }

    private static int CompareUrgency(CustomerNPC first, CustomerNPC second)
    {
        int urgency = first.OrderSecondsRemaining.CompareTo(second.OrderSecondsRemaining);
        return urgency != 0 ? urgency : first.CurrentOrder.OrderedTime.CompareTo(second.CurrentOrder.OrderedTime);
    }

    private int RefreshStationStatus(bool show, StoreManager store)
    {
        if (!show) { stationIndicators.Clear(); return 0; }
        CookingStationIndicator.ReadActive(stationIndicators);
        stationText.Clear();
        foreach (var station in stationIndicators)
        {
            if (stationText.Length > 0) stationText.AppendLine();
            stationText.Append(station.StationName).Append(" · ").Append(StationPhaseText(station.Phase));
            if (station.Phase == CookingStationPhase.Baking)
                stationText.Append(' ').Append(Mathf.RoundToInt(station.Progress * 100f)).Append('%');
        }
        string counter = store?.Staff?.CounterStatus;
        if (!string.IsNullOrEmpty(counter))
        {
            if (stationText.Length > 0) stationText.AppendLine();
            stationText.Append("전달대 · ").Append(counter);
        }
        stationStatus.text = stationText.ToString();
        return stationIndicators.Count + (string.IsNullOrEmpty(counter) ? 0 : 1);
    }

    private static string StationPhaseText(CookingStationPhase phase) => phase switch
    {
        CookingStationPhase.Preparing => "준비 중",
        CookingStationPhase.Paused => "이어서 조리",
        CookingStationPhase.ReadySoon => "곧 완성",
        CookingStationPhase.Ready => "지금 조작",
        CookingStationPhase.Late => "시간 초과",
        CookingStationPhase.Complete => "완성 · 꺼내기",
        CookingStationPhase.LowerGrade => "등급 하락 · 꺼내기",
        CookingStationPhase.Failed => "실패 · 꺼내기",
        _ => "조리 중"
    };

    private void ApplyRow(Row row, CustomerNPC customer)
    {
        float ratio = customer.PatienceRatio;
        if (row.Customer != customer)
        {
            row.Customer = customer;
            var layout = StoreExpansionManager.Instance?.ActiveLayout;
            var table = customer.OrderTable;
            row.TableName.text = layout != null && table != null && layout.TryGetTableRoot(table, out _, out int index)
                ? $"{index + 1}번 테이블"
                : "테이블";
            row.DishName.text = customer.CurrentOrder.DisplayName;
            row.SeatName.text = table != null ? table.SeatLabel : string.Empty;
        }
        row.RemainingTime.SetText("{0}초", customer.OrderSecondsRemaining);
        row.RemainingTime.color = ratio < urgentThreshold ? new Color32(255, 156, 124, 255) : textColor;

        Sprite icon = customer.CurrentOrder.Icon;
        row.Icon.sprite = icon;
        row.Icon.enabled = icon != null;

        // 주문과 다른 음식을 건넸으면 잠깐 빨갛게 물듭니다.
        float sinceReject = Time.time - customer.LastRejectTime;
        float rejectStrength = customer.LastRejectTime >= 0f && rejectFlashDuration > 0f
            ? Mathf.Clamp01(1f - sinceReject / rejectFlashDuration)
            : 0f;
        row.Icon.color = Color.Lerp(Color.white, rejectColor, rejectStrength);

        row.Fill.anchorMax = new Vector2(ratio, 1f);
        row.FillImage.color = CustomerPatienceBar.EvaluateColor(ratio, fullColor, middleColor, emptyColor);

        // 곧 떠날 손님은 줄 전체가 깜빡여서 눈에 띄게 합니다.
        if (ratio < urgentThreshold)
        {
            float pulse = (Mathf.Sin(Time.time * urgentPulseSpeed) + 1f) * 0.5f;
            row.Background.color = Color.Lerp(rowColor, urgentColor, pulse);
        }
        else
        {
            row.Background.color = rowColor;
        }
    }

    private void LocateOrder(Row row)
    {
        if (row.Customer == null || Manager.Instance == null || !Manager.Instance.CanAct ||
            Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput) return;
        var table = row.Customer.OrderTable;
        if (table == null || table.ReservedCustomer != row.Customer) return;
        if (highlightedTable != null && highlightedTable != table) highlightedTable.ClearOrderHighlight();
        highlightedTable = table;
        table.HighlightOrder();
    }

    private void OnDisable()
    {
        if (highlightedTable != null) highlightedTable.ClearOrderHighlight();
        highlightedTable = null;
    }

    private void Build()
    {
        if (panel != null)
        {
            return;
        }

        font = fontOverride != null ? fontOverride : DailyReportLayoutBuilder.FindFont();

        var root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition = screenOffset;
        root.sizeDelta = new Vector2(panelWidth, 0f);

        panel = CreateRect("Panel", root);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0f, 1f);
        panel.anchoredPosition = Vector2.zero;
        panelImage = panel.gameObject.AddComponent<Image>();
        panelImage.color = panelColor;
        TavernUiTheme.SkinDark(panelImage);
        panelImage.raycastTarget = false;

        headerText = CreateText("Header", panel, 22f, TextAlignmentOptions.MidlineLeft);
        RectTransform headerRect = headerText.rectTransform;
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.sizeDelta = new Vector2(-Padding * 2f, HeaderHeight);
        headerRect.anchoredPosition = new Vector2(0f, -Padding * 0.5f);

        serviceStatus = CreateText("ServiceStatus", panel, 16f, TextAlignmentOptions.MidlineLeft);
        serviceStatus.color = TavernUiTheme.Gold;
        serviceStatus.rectTransform.anchorMin = new Vector2(0, 1);
        serviceStatus.rectTransform.anchorMax = Vector2.one;
        serviceStatus.rectTransform.pivot = new Vector2(0.5f, 1);
        serviceStatus.rectTransform.sizeDelta = new Vector2(-Padding * 2, 22);
        serviceStatus.rectTransform.anchoredPosition = new Vector2(0, -HeaderHeight);
        stationStatus = CreateText("StationStatus", panel, 16f, TextAlignmentOptions.MidlineLeft);
        stationStatus.rectTransform.anchorMin = Vector2.zero;
        stationStatus.rectTransform.anchorMax = new Vector2(1, 0);
        stationStatus.rectTransform.pivot = new Vector2(0.5f, 0);
        stationStatus.rectTransform.anchoredPosition = new Vector2(0, Padding * 0.5f);

        var view = CreateRect("OrderViewport", panel);
        view.anchorMin = new Vector2(0f, 1f);
        view.anchorMax = Vector2.one;
        view.pivot = new Vector2(0.5f, 1f);
        view.anchoredPosition = new Vector2(0f, -(HeaderHeight + Padding * 0.5f));
        view.gameObject.AddComponent<RectMask2D>();
        orderScroll = view.gameObject.AddComponent<ScrollRect>();
        orderScroll.viewport = view;
        orderScroll.horizontal = false;
        orderScroll.movementType = ScrollRect.MovementType.Clamped;
        orderScroll.scrollSensitivity = rowHeight;
        orderContent = CreateRect("Orders", view);
        orderContent.anchorMin = new Vector2(0f, 1f);
        orderContent.anchorMax = Vector2.one;
        orderContent.pivot = new Vector2(0.5f, 1f);
        orderContent.anchoredPosition = Vector2.zero;
        orderScroll.content = orderContent;

        overflowText = CreateText("Overflow", panel, 15f, TextAlignmentOptions.Center);
        RectTransform overflowRect = overflowText.rectTransform;
        overflowRect.anchorMin = new Vector2(0f, 0f);
        overflowRect.anchorMax = new Vector2(1f, 0f);
        overflowRect.pivot = new Vector2(0.5f, 0f);
        overflowRect.sizeDelta = new Vector2(-Padding * 2f, 28f);
        overflowRect.anchoredPosition = new Vector2(0f, Padding * 0.5f);

        panel.gameObject.SetActive(!hideWhenEmpty);
    }

    private void ResizePanel(int shownCount, int overflowCount, int stationCount)
    {
        float rowsHeight = shownCount > 0
            ? shownCount * rowHeight + (shownCount - 1) * rowSpacing
            : 0f;
        float overflowHeight = overflowCount > 0 ? 28f + Padding * 0.5f : 0f;

        float serviceHeight = usesServiceStatus ? 22f : 0f;
        float stationHeight = stationCount * 22f;
        stationStatus.gameObject.SetActive(stationCount > 0);
        stationStatus.rectTransform.sizeDelta = new Vector2(-Padding * 2, stationHeight);
        overflowText.rectTransform.anchoredPosition = new Vector2(0, stationHeight + Padding * 0.5f);
        ((RectTransform)orderScroll.transform).anchoredPosition = new Vector2(0, -(HeaderHeight + serviceHeight + Padding * 0.5f));
        panel.sizeDelta = new Vector2(
            panelWidth,
            HeaderHeight + serviceHeight + rowsHeight + overflowHeight + stationHeight + Padding * 1.5f);

        overflowText.gameObject.SetActive(overflowCount > 0);
        overflowText.text = "휠로 주문 목록 더 보기";
        ((RectTransform)orderScroll.transform).sizeDelta = new Vector2(-Padding * 2f, rowsHeight);
        orderContent.sizeDelta = new Vector2(0f, rowsHeight + overflowCount * (rowHeight + rowSpacing));
        orderScroll.vertical = overflowCount > 0;
        if (overflowCount == 0) orderContent.anchoredPosition = Vector2.zero;
    }

    private Row GetRow(int index)
    {
        while (rows.Count <= index)
        {
            rows.Add(CreateRow(rows.Count));
        }

        return rows[index];
    }

    private Row CreateRow(int index)
    {
        var row = new Row();

        row.Root = CreateRect($"Row{index}", orderContent);
        row.Root.anchorMin = new Vector2(0f, 1f);
        row.Root.anchorMax = new Vector2(1f, 1f);
        row.Root.pivot = new Vector2(0.5f, 1f);
        row.Root.sizeDelta = new Vector2(0f, rowHeight);
        row.Root.anchoredPosition = new Vector2(
            0f, -index * (rowHeight + rowSpacing));
        row.Background = row.Root.gameObject.AddComponent<Image>();
        row.Background.color = rowColor;
        row.Background.raycastTarget = true;
        var button = row.Root.gameObject.AddComponent<Button>();
        button.targetGraphic = row.Background;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => LocateOrder(row));

        float iconSize = Mathf.Min(rowHeight - 8f, 42f);
        RectTransform iconRect = CreateRect("Icon", row.Root);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        iconRect.anchoredPosition = new Vector2(4f, 0f);
        row.Icon = iconRect.gameObject.AddComponent<Image>();
        row.Icon.preserveAspect = true;
        row.Icon.raycastTarget = false;

        float textLeft = iconSize + 10f;
        row.TableName = CreateText("TableName", row.Root, 15f, TextAlignmentOptions.MidlineLeft);
        PositionRowText(row.TableName, textLeft, -58f, 0.69f, 1f);
        row.RemainingTime = CreateText("RemainingTime", row.Root, 17f, TextAlignmentOptions.MidlineRight);
        PositionRowText(row.RemainingTime, textLeft, -8f, 0.69f, 1f);
        row.SeatName = CreateText("SeatName", row.Root, 14f, TextAlignmentOptions.MidlineLeft);
        row.SeatName.color = TavernUiTheme.Gold;
        PositionRowText(row.SeatName, textLeft, -8f, 0.44f, 0.72f);
        row.DishName = CreateText("DishName", row.Root, 18f, TextAlignmentOptions.MidlineLeft);
        PositionRowText(row.DishName, textLeft, -8f, 0.13f, 0.47f);

        RectTransform barRect = CreateRect("PatienceBar", row.Root);
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(1f, 0f);
        barRect.offsetMin = new Vector2(textLeft, 4f);
        barRect.offsetMax = new Vector2(-8f, 8f);
        Image barBackground = barRect.gameObject.AddComponent<Image>();
        barBackground.color = barBackgroundColor;
        barBackground.raycastTarget = false;

        row.Fill = CreateRect("Fill", barRect);
        row.Fill.anchorMin = Vector2.zero;
        row.Fill.anchorMax = Vector2.one;
        row.Fill.pivot = new Vector2(0f, 0.5f);
        row.Fill.offsetMin = Vector2.zero;
        row.Fill.offsetMax = Vector2.zero;
        row.FillImage = row.Fill.gameObject.AddComponent<Image>();
        row.FillImage.raycastTarget = false;

        return row;
    }

    private static void PositionRowText(TMP_Text text, float left, float right, float bottom, float top)
    {
        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, bottom);
        rect.anchorMax = new Vector2(1f, top);
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(right, 0f);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
    }

    private static RectTransform CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private TMP_Text CreateText(string name, Transform parent, float fontSize, TextAlignmentOptions alignment)
    {
        RectTransform rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();

        if (font != null)
        {
            text.font = font;
        }

        text.fontSize = fontSize;
        text.color = textColor;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }
}
