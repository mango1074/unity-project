using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal enum StorePlacementCategory { Tables, Tools, Floors, Walls, Doors }

internal sealed class StorePlacementPanel
{
    internal sealed class Row
    {
        internal string Name;
        internal string Key;
        internal Sprite Icon;
        internal Action Select;
        internal int Quantity = 1;
        internal int PricePerCell;
        internal string ToolName;
    }

    private static readonly string[] CategoryNames = { "테이블", "조리 도구", "바닥", "벽", "문" };
    private readonly RectTransform root;
    private readonly RectTransform list;
    private readonly ScrollRect scroll;
    private readonly InputField search;
    private readonly Text quantitySummary, balance;
    private int displayedBalance = -1;
    private readonly Font font;
    private readonly Button eraseButton, tableStyleButton, chairStyleButton, chairCountButton, backButton;
    private readonly Button testToolsButton, removeToolButton;
    private readonly RectTransform routeOptions;
    private readonly Text routeLabel;
    private readonly Button[] routeButtons = new Button[4];
    private readonly Button crossingButton;
    private readonly Action<bool> openStyles;
    private readonly Action closeStyles;
    private Func<IEnumerable<Row>> styleRows;
    private string styleTitle;
    private bool tableSelected;
    private bool testToolSelected;
    internal bool IsChoosingStyle => styleTitle != null;
    private readonly string[] queries = new string[CategoryNames.Length];
    private readonly Dictionary<string, Outline> highlights = new Dictionary<string, Outline>();
    private string selection;
    private readonly Button[] tabs = new Button[CategoryNames.Length];
    private readonly Func<StorePlacementCategory, IEnumerable<Row>> getRows;
    private readonly Action<StorePlacementCategory> onCategory;
    private StorePlacementCategory category;

    internal StorePlacementPanel(Transform parent, Font font, Func<StorePlacementCategory, IEnumerable<Row>> getRows,
        Action<StorePlacementCategory> onCategory, Action erase, Action close,
        Action<bool> openStyles, Action openChairCounts, Action closeStyles,
        Action openTestTools, Action removeTestTool, Action<StoreRouteView> showRoute, Action toggleCrossings)
    {
        this.font = font;
        this.getRows = getRows;
        this.onCategory = onCategory;
        this.openStyles = openStyles;
        this.closeStyles = closeStyles;
        root = StoreEditorControls.Rect(parent, "StorePlacementPanel", 0, 0, 310, 0);
        root.anchorMin = new Vector2(0, 0);
        root.anchorMax = new Vector2(0, 1);
        root.offsetMin = new Vector2(16, 18);
        root.offsetMax = new Vector2(326, -18);
        var frame = root.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinDark(frame);

        var paper = StoreEditorControls.Rect(root, "Paper", 9, 55, 292, 0);
        paper.anchorMin = new Vector2(0, 0);
        paper.anchorMax = new Vector2(0, 1);
        paper.offsetMin = new Vector2(9, 9);
        paper.offsetMax = new Vector2(301, -55);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());

        StoreEditorControls.Label(root, "Title", "인테리어", font, 19, 8, 105, 42, 23, TavernUiTheme.Cream);
        var routeButton = StoreEditorControls.Button(root, "RouteView", "동선 보기", font, 124, 12, 100, 32,
            ToggleRouteOptions);
        routeLabel = routeButton.GetComponentInChildren<Text>();
        routeLabel.fontSize = 15;
        StoreEditorControls.Button(root, "Close", "닫기", font, 230, 12, 63, 32, close);
        for (int i = 0; i < tabs.Length; i++)
        {
            var tab = (StorePlacementCategory)i;
            tabs[i] = StoreEditorControls.Button(root, tab.ToString(), CategoryNames[i], font,
                14 + 57 * i, 67, 54, 35, () => SelectCategory(tab));
            tabs[i].GetComponentInChildren<Text>().fontSize = 13;
        }

        var searchRect = StoreEditorControls.Rect(root, "Search", 15, 112, 279, 36);
        var searchImage = searchRect.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(searchImage, TavernUiTheme.SlotPaper);
        search = searchRect.gameObject.AddComponent<InputField>();
        search.targetGraphic = searchImage;
        var typed = StoreEditorControls.Label(searchRect, "Text", "", font, 9, 0, 259, 36, 16, TavernUiTheme.Ink);
        var hint = StoreEditorControls.Label(searchRect, "Placeholder", "이름으로 찾기", font, 9, 0, 259, 36, 16,
            new Color32(125, 97, 74, 255));
        search.textComponent = typed;
        search.placeholder = hint;
        search.onValueChanged.AddListener(_ => Refresh());

        quantitySummary = StoreEditorControls.Label(root, "QuantitySummary", "", font, 18, 151, 222, 24, 14, TavernUiTheme.Ink);
        balance = StoreEditorControls.Label(root, "Balance", "", font, 140, 151, 152, 24, 14, TavernUiTheme.Ink);
        balance.alignment = TextAnchor.MiddleRight;
        var view = StoreEditorControls.Rect(root, "Items", 15, 181, 279, 0);
        view.anchorMin = new Vector2(0, 0);
        view.anchorMax = new Vector2(0, 1);
        view.offsetMin = new Vector2(15, 63);
        view.offsetMax = new Vector2(280, -181);
        scroll = StoreEditorControls.ScrollList(view, out list);
        AddScrollbar();

        eraseButton = FooterButton("Erase", "타일 지우기", 16, 278, erase);
        tableStyleButton = FooterButton("TableAppearance", "테이블 외형", 16, 92, () => this.openStyles(false));
        chairStyleButton = FooterButton("ChairAppearance", "의자 외형", 112, 90, () => this.openStyles(true));
        chairCountButton = FooterButton("ChairCount", "의자 수", 206, 88, openChairCounts);
        tableStyleButton.GetComponentInChildren<Text>().fontSize = 14;
        chairStyleButton.GetComponentInChildren<Text>().fontSize = 14;
        chairCountButton.GetComponentInChildren<Text>().fontSize = 14;
        backButton = FooterButton("BackToPlacement", "배치 목록으로", 16, 278, this.closeStyles);
        testToolsButton = FooterButton("TestTools", "테스트 배치", 16, 136, openTestTools);
        removeToolButton = FooterButton("RemoveTestTool", "테스트 도구 회수", 158, 136, removeTestTool);
        testToolsButton.GetComponentInChildren<Text>().fontSize = 15;
        removeToolButton.GetComponentInChildren<Text>().fontSize = 15;
        routeOptions = StoreEditorControls.Rect(root, "RouteOptions", 15, 53, 279, 91);
        TavernUiTheme.SkinLedgerPaper(routeOptions.gameObject.AddComponent<Image>());
        var labels = new[] { "숨김", "손님", "서빙", "이동" };
        for (int i = 0; i < routeButtons.Length; i++)
        {
            var route = (StoreRouteView)i;
            routeButtons[i] = StoreEditorControls.Button(routeOptions, route.ToString(), labels[i], font, 10 + i * 65, 9, 61, 32,
                () => { CloseRouteOptions(); showRoute(route); });
        }
        crossingButton = StoreEditorControls.Button(routeOptions, "Crossings", "겹침 표시 꺼짐", font, 10, 49, 128, 32,
            toggleCrossings);
        crossingButton.GetComponentInChildren<Text>().fontSize = 14;
        StoreEditorControls.Label(routeOptions, "CrossingLegend", "분홍색 · 손님과 서빙", font, 146, 49, 123, 32, 13, TavernUiTheme.Ink);
        routeOptions.gameObject.SetActive(false);
        highlights.Add("erase", SelectionOutline(eraseButton));
        root.gameObject.SetActive(false);
    }

    private void ToggleRouteOptions() => routeOptions.gameObject.SetActive(!routeOptions.gameObject.activeSelf);

    internal bool CloseRouteOptions()
    {
        if (!routeOptions.gameObject.activeSelf) return false;
        routeOptions.gameObject.SetActive(false);
        return true;
    }

    internal void SetRouteOptions(StoreRouteView view, bool crossings)
    {
        routeLabel.text = view == StoreRouteView.Hidden ? "동선 보기" :
            "동선 " + routeButtons[(int)view].GetComponentInChildren<Text>().text;
        crossingButton.GetComponentInChildren<Text>().text = crossings ? "겹침 표시 켜짐" : "겹침 표시 꺼짐";
        for (int i = 0; i < routeButtons.Length; i++) TintRouteButton(routeButtons[i], i == (int)view);
        TintRouteButton(crossingButton, crossings);
    }

    private static void TintRouteButton(Button button, bool active)
    {
        var colors = button.colors;
        colors.normalColor = active ? Color.white : new Color32(205, 169, 134, 255);
        button.colors = colors;
        button.image.CrossFadeColor(colors.normalColor, 0, true, true);
    }

    private Button FooterButton(string name, string title, int left, int width, Action onClick)
    {
        var button = StoreEditorControls.Button(root, name, title, font, left, 0, width, 40, onClick);
        var rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        rect.anchoredPosition = new Vector2(left, 17);
        return button;
    }

    internal void SetTableSelected(bool value)
    {
        tableSelected = value;
        UpdateFooter();
    }

    internal void SetTestToolSelected(bool value)
    {
        testToolSelected = value;
        UpdateFooter();
    }

    internal void ShowStyles(string title, Func<IEnumerable<Row>> rows)
    {
        CloseRouteOptions();
        queries[(int)category] = search.text;
        styleRows = rows;
        styleTitle = title;
        search.SetTextWithoutNotify(string.Empty);
        Refresh();
    }

    internal void ShowTools() => SelectCategory(StorePlacementCategory.Tools);

    internal void ShowPlacementList()
    {
        if (!IsChoosingStyle) return;
        LeaveStyleList();
        Refresh();
    }

    private void LeaveStyleList()
    {
        styleTitle = null;
        styleRows = null;
        search.SetTextWithoutNotify(queries[(int)category] ?? string.Empty);
    }

    private void UpdateFooter()
    {
        bool tables = category == StorePlacementCategory.Tables && !IsChoosingStyle;
        eraseButton.gameObject.SetActive(category >= StorePlacementCategory.Floors && !IsChoosingStyle);
        tableStyleButton.gameObject.SetActive(tables);
        chairStyleButton.gameObject.SetActive(tables);
        chairCountButton.gameObject.SetActive(tables);
        tableStyleButton.interactable = chairStyleButton.interactable = chairCountButton.interactable = tableSelected;
        backButton.gameObject.SetActive(IsChoosingStyle);
        bool tools = category == StorePlacementCategory.Tools && !IsChoosingStyle;
        testToolsButton.gameObject.SetActive(tools && (StoreExpansionManager.Instance?.CanPlaceTestCookingTools ?? false));
        removeToolButton.gameObject.SetActive(tools && testToolSelected);
    }

    private void AddScrollbar()
    {
        var rail = StoreEditorControls.Rect(root, "Scrollbar", 283, 181, 11, 0);
        rail.anchorMin = Vector2.zero;
        rail.anchorMax = Vector2.up;
        rail.offsetMin = new Vector2(283, 63);
        rail.offsetMax = new Vector2(294, -181);
        TavernUiTheme.SkinSolidInset(rail.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);

        var area = StoreEditorControls.Rect(rail, "SlidingArea", 0, 0, 0, 0);
        area.anchorMin = Vector2.zero;
        area.anchorMax = Vector2.one;
        area.offsetMin = Vector2.one * 2;
        area.offsetMax = -Vector2.one * 2;

        var handle = StoreEditorControls.Rect(area, "Handle", 0, 0, 0, 0);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.one;
        handle.offsetMin = handle.offsetMax = Vector2.zero;
        var image = handle.gameObject.AddComponent<Image>();
        image.color = new Color32(119, 72, 40, 255);
        var bar = rail.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle;
        bar.targetGraphic = image;
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    internal void Show()
    {
        root.gameObject.SetActive(true);
        CloseRouteOptions();
        SetRouteOptions(StoreRouteView.Hidden, false);
        styleTitle = null;
        styleRows = null;
        tableSelected = false;
        testToolSelected = false;
        Array.Clear(queries, 0, queries.Length);
        search.SetTextWithoutNotify("");
        SelectCategory(StorePlacementCategory.Tables);
    }

    internal void Hide()
    {
        var events = UnityEngine.EventSystems.EventSystem.current;
        var selected = events?.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(root))
            events.SetSelectedGameObject(null);
        root.gameObject.SetActive(false);
    }

    internal void SetBalance(int amount)
    {
        if (displayedBalance == amount) return;
        displayedBalance = amount;
        balance.text = $"소지금 {amount:N0}원";
    }

    internal void Refresh(bool keepScroll = false)
    {
        float scrollPosition = keepScroll ? scroll.verticalNormalizedPosition : 1f;
        var eraseHighlight = highlights["erase"];
        highlights.Clear();
        highlights.Add("erase", eraseHighlight);
        foreach (Transform child in list)
        {
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
        UpdateFooter();
        var rows = new List<Row>(IsChoosingStyle ? styleRows() : getRows(category));
        var toolTotals = new Dictionary<string, int>();
        int total = 0;
        foreach (var row in rows)
        {
            total += row.Quantity;
            if (row.ToolName == null) continue;
            toolTotals.TryGetValue(row.ToolName, out int count);
            toolTotals[row.ToolName] = count + 1;
        }

        balance.gameObject.SetActive(!IsChoosingStyle &&
            (category == StorePlacementCategory.Floors || category == StorePlacementCategory.Walls));
        bool tiles = category >= StorePlacementCategory.Floors;
        string unit = tiles ? "칸" : "개";
        string heading = tiles ? "편집한 " + CategoryNames[(int)category] : CategoryNames[(int)category];
        quantitySummary.text = IsChoosingStyle ? styleTitle : $"{heading} · {total}{unit}";
        var toolOrdinals = new Dictionary<string, int>();
        bool any = false;
        foreach (var row in rows)
        {
            string quantity = $"{row.Quantity}{unit}";
            if (row.ToolName != null && toolTotals[row.ToolName] > 1)
            {
                toolOrdinals.TryGetValue(row.ToolName, out int previous);
                int ordinal = previous + 1;
                toolOrdinals[row.ToolName] = ordinal;
                quantity = $"{ordinal} / {toolTotals[row.ToolName]}";
            }
            if (search.text.Length > 0 && row.Name.IndexOf(search.text, StringComparison.CurrentCultureIgnoreCase) < 0)
                continue;
            any = true;
            var button = StoreEditorControls.ListButton(list, row.Name, row.Icon, font, row.Select);
            if (!IsChoosingStyle) AddQuantity(button, quantity, row.PricePerCell);
            if (row.Key != null) highlights.Add(row.Key, SelectionOutline(button));
            if (row.Select == null) button.interactable = false;
        }
        if (!any)
        {
            var empty = StoreEditorControls.ListButton(list, search.text.Length > 0 ? "검색 결과 없음" : "배치할 항목 없음", null, font, null);
            empty.interactable = false;
        }
        SetSelection(selection);
        LayoutRebuilder.ForceRebuildLayoutImmediate(list);
        scroll.verticalNormalizedPosition = scrollPosition;
    }

    private void AddQuantity(Button button, string value, int price)
    {
        const int badgeWidth = 66;
        var name = button.GetComponentInChildren<Text>();
        float left = name.rectTransform.anchoredPosition.x;
        name.rectTransform.anchorMin = Vector2.zero;
        name.rectTransform.anchorMax = Vector2.one;
        name.rectTransform.offsetMin = new Vector2(left, 0);
        name.rectTransform.offsetMax = new Vector2(-badgeWidth - 19, 0);
        name.horizontalOverflow = HorizontalWrapMode.Wrap;

        var badge = StoreEditorControls.Label(button.transform, "Quantity", value, font, 0, 0, badgeWidth, 24, 14, TavernUiTheme.Ink);
        badge.alignment = TextAnchor.MiddleCenter;
        badge.fontStyle = FontStyle.Bold;
        var rect = badge.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0.5f);
        rect.anchoredPosition = new Vector2(-9, price > 0 ? 8 : 0);
        if (price <= 0) return;

        var priceLabel = StoreEditorControls.Label(button.transform, "Price", $"{price:N0}원/칸",
            font, 0, 0, badgeWidth + 14, 17, 13, new Color32(118, 73, 37, 255));
        priceLabel.alignment = TextAnchor.MiddleCenter;
        var priceRect = priceLabel.rectTransform;
        priceRect.anchorMin = priceRect.anchorMax = priceRect.pivot = new Vector2(1, 0.5f);
        priceRect.anchoredPosition = new Vector2(-2, -11);
    }

    internal void SetSelection(string key)
    {
        selection = key;
        foreach (var entry in highlights)
        {
            bool selected = entry.Key == selection;
            entry.Value.enabled = selected;
            var image = entry.Value.GetComponent<Image>();
            image.color = selected ? new Color32(255, 221, 154, 255) : Color.white;
        }
    }

    private static Outline SelectionOutline(Button button)
    {
        var outline = button.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color32(255, 191, 74, 255);
        outline.effectDistance = new Vector2(2, -2);
        outline.enabled = false;
        return outline;
    }

    private void SelectCategory(StorePlacementCategory value)
    {
        CloseRouteOptions();
        if (IsChoosingStyle) LeaveStyleList();
        queries[(int)category] = search.text;
        category = value;
        search.SetTextWithoutNotify(queries[(int)category] ?? string.Empty);
        for (int i = 0; i < tabs.Length; i++)
        {
            var colors = tabs[i].colors;
            colors.normalColor = i == (int)category ? Color.white : new Color32(204, 169, 134, 255);
            tabs[i].colors = colors;
            tabs[i].image.CrossFadeColor(colors.normalColor, 0, true, true);
        }
        onCategory(category);
        Refresh();
    }
}

internal static class StoreEditorControls
{
    internal static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    internal static Text Label(Transform parent, string name, string value, Font font, float x, float y, float width,
        float height, int size, Color color)
    {
        var text = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        return text;
    }

    internal static Button Button(Transform parent, string name, string value, Font font, float x, float y,
        float width, float height, Action click)
    {
        var rect = Rect(parent, name, x, y, width, height);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.gameObject.AddComponent<Image>();
        if (click != null) button.onClick.AddListener(() => click());
        var label = Label(rect, "Label", value, font, 0, 0, width, height, 16, TavernUiTheme.Ink);
        label.alignment = TextAnchor.MiddleCenter;
        TavernUiTheme.SkinButton(button);
        return button;
    }

    internal static Button ListButton(Transform parent, string name, Sprite icon, Font font, Action click)
    {
        var button = Button(parent, "Entry", name, font, 0, 0, 265, 44, click);
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
        var label = button.GetComponentInChildren<Text>();
        label.alignment = TextAnchor.MiddleLeft;
        label.rectTransform.anchoredPosition = new Vector2(icon != null ? 44 : 12, 0);
        label.rectTransform.sizeDelta = new Vector2(icon != null ? 208 : 240, 44);
        if (icon != null)
        {
            var image = Rect(button.transform, "Icon", 10, 8, 28, 28).gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }
        return button;
    }

    internal static ScrollRect ScrollList(RectTransform view, out RectTransform content)
    {
        var background = view.gameObject.AddComponent<Image>();
        background.color = new Color(0, 0, 0, 0.03f);
        view.gameObject.AddComponent<RectMask2D>();
        var scroll = view.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.viewport = view;
        scroll.scrollSensitivity = 24;
        content = Rect(view, "Entries", 0, 0, 0, 0);
        content.anchorMax = new Vector2(1, 1);
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(3, 3, 3, 3);
        layout.spacing = 6;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        return scroll;
    }
}
