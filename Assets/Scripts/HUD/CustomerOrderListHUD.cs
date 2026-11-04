using System.Collections.Generic;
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
    [SerializeField] private float rowHeight = 56f;
    [Min(0f)]
    [SerializeField] private float rowSpacing = 6f;
    [Tooltip("이보다 주문이 많으면 나머지는 '+N'으로 줄여 표시")]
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
    }

    private RectTransform panel;
    private Image panelImage;
    private TMP_Text headerText;
    private TMP_Text overflowText;
    private readonly List<Row> rows = new List<Row>();
    private TMP_FontAsset font;
    private int lastShownCount = -1;
    private int lastOverflowCount = -1;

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
        IReadOnlyList<CustomerNPC> customers = CustomerNPC.OrderingCustomers;
        int totalCount = CountValidCustomers(customers);
        int shownCount = Mathf.Min(totalCount, maximumRows);
        int overflowCount = totalCount - shownCount;

        bool visible = totalCount > 0 || !hideWhenEmpty;
        panel.gameObject.SetActive(visible);

        if (!visible)
        {
            lastShownCount = -1;
            return;
        }

        if (shownCount != lastShownCount || overflowCount != lastOverflowCount)
        {
            ResizePanel(shownCount, overflowCount);
            headerText.text = $"주문 {totalCount}";
            lastShownCount = shownCount;
            lastOverflowCount = overflowCount;
        }

        int rowIndex = 0;

        for (int i = 0; i < customers.Count && rowIndex < shownCount; i++)
        {
            CustomerNPC customer = customers[i];

            if (!IsValid(customer))
            {
                continue;
            }

            ApplyRow(GetRow(rowIndex), customer);
            rowIndex++;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].Root.gameObject.SetActive(i < shownCount);
        }
    }

    private static bool IsValid(CustomerNPC customer)
    {
        return customer != null && customer.HasOrder;
    }

    private static int CountValidCustomers(IReadOnlyList<CustomerNPC> customers)
    {
        int count = 0;

        for (int i = 0; i < customers.Count; i++)
        {
            if (IsValid(customers[i]))
            {
                count++;
            }
        }

        return count;
    }

    private void ApplyRow(Row row, CustomerNPC customer)
    {
        float ratio = customer.PatienceRatio;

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

        overflowText = CreateText("Overflow", panel, 20f, TextAlignmentOptions.Center);
        RectTransform overflowRect = overflowText.rectTransform;
        overflowRect.anchorMin = new Vector2(0f, 0f);
        overflowRect.anchorMax = new Vector2(1f, 0f);
        overflowRect.pivot = new Vector2(0.5f, 0f);
        overflowRect.sizeDelta = new Vector2(-Padding * 2f, 28f);
        overflowRect.anchoredPosition = new Vector2(0f, Padding * 0.5f);

        panel.gameObject.SetActive(!hideWhenEmpty);
    }

    private void ResizePanel(int shownCount, int overflowCount)
    {
        float rowsHeight = shownCount > 0
            ? shownCount * rowHeight + (shownCount - 1) * rowSpacing
            : 0f;
        float overflowHeight = overflowCount > 0 ? 28f + Padding * 0.5f : 0f;

        panel.sizeDelta = new Vector2(
            panelWidth,
            HeaderHeight + rowsHeight + overflowHeight + Padding * 1.5f);

        overflowText.gameObject.SetActive(overflowCount > 0);
        overflowText.text = $"+{overflowCount}명 더 기다리는 중";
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

        row.Root = CreateRect($"Row{index}", panel);
        row.Root.anchorMin = new Vector2(0f, 1f);
        row.Root.anchorMax = new Vector2(1f, 1f);
        row.Root.pivot = new Vector2(0.5f, 1f);
        row.Root.sizeDelta = new Vector2(-Padding * 2f, rowHeight);
        row.Root.anchoredPosition = new Vector2(
            0f, -(HeaderHeight + Padding * 0.5f + index * (rowHeight + rowSpacing)));
        row.Background = row.Root.gameObject.AddComponent<Image>();
        row.Background.color = rowColor;
        row.Background.raycastTarget = false;

        float iconSize = rowHeight - 8f;
        RectTransform iconRect = CreateRect("Icon", row.Root);
        iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.sizeDelta = new Vector2(iconSize, iconSize);
        iconRect.anchoredPosition = new Vector2(4f, 0f);
        row.Icon = iconRect.gameObject.AddComponent<Image>();
        row.Icon.preserveAspect = true;
        row.Icon.raycastTarget = false;

        // 아이콘 오른쪽 남은 폭을 인내심 막대로 채웁니다.
        float barLeft = iconSize + 14f;
        RectTransform barRect = CreateRect("PatienceBar", row.Root);
        barRect.anchorMin = new Vector2(0f, 0.5f);
        barRect.anchorMax = new Vector2(1f, 0.5f);
        barRect.pivot = new Vector2(0f, 0.5f);
        barRect.offsetMin = new Vector2(barLeft, -8f);
        barRect.offsetMax = new Vector2(-10f, 8f);
        Image barBackground = barRect.gameObject.AddComponent<Image>();
        barBackground.color = barBackgroundColor;
        barBackground.raycastTarget = false;

        row.Fill = CreateRect("Fill", barRect);
        row.Fill.anchorMin = Vector2.zero;
        row.Fill.anchorMax = Vector2.one;
        row.Fill.pivot = new Vector2(0f, 0.5f);
        row.Fill.offsetMin = new Vector2(2f, 2f);
        row.Fill.offsetMax = new Vector2(-2f, -2f);
        row.FillImage = row.Fill.gameObject.AddComponent<Image>();
        row.FillImage.raycastTarget = false;

        return row;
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
