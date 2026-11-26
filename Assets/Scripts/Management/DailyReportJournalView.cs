using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DailyReportJournalView
{
    private const int ReportsPerPage = 6;
    private readonly Font font;
    private readonly RectTransform panel;
    private readonly RectTransform details, historyRoot;
    private readonly StoreBusinessOverview business;
    private readonly Button[] sectionTabs = new Button[3];
    private int section;
    private readonly Text empty;
    private readonly Text pageLabel;
    private readonly Text date;
    private readonly Text revenue;
    private readonly Text guests;
    private readonly Text grade;
    private readonly Text rating;
    private readonly StoreTrafficReportView traffic;
    private readonly Button newer;
    private readonly Button older;
    private readonly Button[] rows = new Button[ReportsPerPage];
    private readonly Text[] rowLabels = new Text[ReportsPerPage];
    private IReadOnlyList<SavedDailyReport> history = Array.Empty<SavedDailyReport>();
    private int page;
    private int selectedRow;

    internal RectTransform Window { get; }
    internal bool IsOpen => panel.gameObject.activeSelf;

    internal DailyReportJournalView(Transform parent, Vector2 size, Font font, Action close)
    {
        this.font = font;
        panel = Rect(parent, "DailyReportJournalPanel", 0, 0, 0, 0);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        TavernUiTheme.SkinJournalBackdrop(panel.gameObject.AddComponent<Image>());

        Window = Rect(panel, "DailyReportJournalWindow", 0, 0, size.x, size.y);
        Window.anchorMin = Window.anchorMax = Window.pivot = new Vector2(0.5f, 0.5f);
        TavernUiTheme.SkinDark(Window.gameObject.AddComponent<Image>());
        var paper = Rect(Window, "LedgerPaper", 14, 14, size.x - 28, size.y - 28);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
        TavernUiTheme.AddCornerHerbs(Window);

        var header = Wood(Window, "Header", 14, 14, size.x - 28, 66);
        Label(header, "Title", "가게 경영", 19, 0, 500, 66, 30, TavernUiTheme.Cream);
        MakeButton(header, "Close", "닫기", size.x - 126, 15, 83, 36, close, out _);

        business = new StoreBusinessOverview(Window, size, font);
        sectionTabs[0] = MakeButton(Window, "OverviewTab", "경영 현황", 36, 91, 140, 36, () => SelectSection(0), out _);
        sectionTabs[1] = MakeButton(Window, "RanksTab", "가게 랭크", 186, 91, 140, 36, () => SelectSection(1), out _);
        sectionTabs[2] = MakeButton(Window, "HistoryTab", "정산 기록", 336, 91, 140, 36, () => SelectSection(2), out _);
        historyRoot = Rect(Window, "ReportHistory", 0, 0, size.x, size.y);
        var datesHeader = Wood(historyRoot, "DatesHeader", 36, 139, 360, 40);
        Label(datesHeader, "Title", "영업 날짜", 15, 0, 330, 40, 21, TavernUiTheme.Cream);
        for (int i = 0; i < rows.Length; i++)
        {
            int row = i;
            rows[i] = MakeButton(historyRoot, "Date" + (i + 1), "", 36, 190 + i * 68, 360, 57,
                () => SelectReport(row), out rowLabels[i]);
            rowLabels[i].fontSize = 20;
        }

        newer = MakeButton(historyRoot, "Newer", "이전", 36, 615, 95, 42, () => ChangePage(-1), out _);
        older = MakeButton(historyRoot, "Older", "다음", 301, 615, 95, 42, () => ChangePage(1), out _);
        pageLabel = Label(historyRoot, "PageNumber", "", 131, 615, 170, 42, 18, TavernUiTheme.Ink);
        pageLabel.alignment = TextAnchor.MiddleCenter;

        float detailWidth = size.x - 456;
        var detailsHeader = Wood(historyRoot, "DetailsHeader", 420, 139, detailWidth, 40);
        Label(detailsHeader, "Title", "영업 정산", 15, 0, detailWidth - 30, 40, 21, TavernUiTheme.Cream);
        details = Rect(historyRoot, "Details", 420, 190, detailWidth, 468);
        var background = details.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(background, TavernUiTheme.SlotPaper);
        background.raycastTarget = false;

        var dateHeader = Wood(details, "DateHeader", 16, 12, detailWidth - 32, 47);
        date = Label(dateHeader, "Date", "", 16, 0, detailWidth - 64, 47, 25, TavernUiTheme.Cream);
        revenue = DetailRow("Revenue", "매출", 68);
        guests = DetailRow("Guests", "손님", 115);
        grade = DetailRow("Grade", "평균 요리 등급", 162);
        rating = DetailRow("Rating", "가게 평점", 209);
        traffic = new StoreTrafficReportView(details, font, 16, 259, detailWidth - 32);
        empty = Label(historyRoot, "Empty", "아직 정산 기록이 없습니다.", 420, 190, detailWidth, 468,
            22, TavernUiTheme.Ink);
        empty.alignment = TextAnchor.MiddleCenter;
        SetVisible(false);
    }

    internal void SetVisible(bool visible)
    {
        panel.gameObject.SetActive(visible);
        if (!visible) return;

        history = DailyReportManager.Instance?.History ?? Array.Empty<SavedDailyReport>();
        page = 0;
        Fit();
        SelectSection(section);
    }

    private void SelectSection(int value)
    {
        section = value;
        for (int i = 0; i < sectionTabs.Length; i++) SetRowSelected(sectionTabs[i], i == value);
        historyRoot.gameObject.SetActive(value == 2);
        if (value == 1) business.BuildRanks(font);
        business.Show(value);
        if (value == 2) RefreshPage();
    }

    internal void Fit()
    {
        if (panel.rect.width > 0 && panel.rect.height > 0) JournalMenu.FitPage(Window, panel);
    }

    private int PageCount => (history.Count + ReportsPerPage - 1) / ReportsPerPage;

    private void ChangePage(int direction)
    {
        int nextPage = page + direction;
        if (nextPage < 0 || nextPage >= PageCount) return;
        page = nextPage;
        RefreshPage();
    }

    private int HistoryIndex(int row) => history.Count - 1 - page * ReportsPerPage - row;

    private void RefreshPage()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            int index = HistoryIndex(i);
            rows[i].gameObject.SetActive(index >= 0);
            if (index >= 0) rowLabels[i].text = history[index].DateLabel;
        }

        bool hasHistory = history.Count > 0;
        empty.gameObject.SetActive(!hasHistory);
        details.gameObject.SetActive(hasHistory);
        pageLabel.gameObject.SetActive(hasHistory);
        newer.gameObject.SetActive(hasHistory);
        older.gameObject.SetActive(hasHistory);
        if (!hasHistory) return;

        pageLabel.text = $"{page + 1} / {PageCount}";
        newer.interactable = page > 0;
        older.interactable = page + 1 < PageCount;
        SelectReport(0);
    }

    private void SelectReport(int row)
    {
        int index = HistoryIndex(row);
        if (index < 0 || index >= history.Count) return;
        SetRowSelected(rows[selectedRow], false);
        selectedRow = row;
        SetRowSelected(rows[selectedRow], true);

        SavedDailyReport record = history[index];
        DailyReport report = record.ToReport();
        date.text = record.DateLabel;
        revenue.text = $"{report.Revenue:N0}원" + DailyReportUI.FormatStaffWages(report);
        guests.text = $"{report.TotalCustomerCount}명  ·  서빙 {report.ServedCount}  ·  이탈 {report.LeftWithoutFoodCount}  ·  마감 {report.TurnedAwayCount}" +
            DailyReportUI.StaffPlates(report);
        grade.text = DailyReportUI.FormatAverageGrade(report);
        rating.text = DailyReportUI.FormatRating(report);
        traffic.Show(report.Periods);
    }

    private static void SetRowSelected(Button row, bool selected)
    {
        var colors = row.colors;
        colors.normalColor = selected ? Color.white : new Color32(205, 169, 132, 255);
        colors.selectedColor = colors.normalColor;
        row.colors = colors;
        row.image.CrossFadeColor(colors.normalColor, 0, true, true);
    }

    private Text DetailRow(string name, string caption, float y)
    {
        float width = details.sizeDelta.x - 40;
        Label(details, name + "Label", caption, 20, y, width, 19, 16, TavernUiTheme.Ink);
        var value = Label(details, name, "", 20, y + 19, width, 26, 19, TavernUiTheme.Ink);
        value.fontStyle = FontStyle.Bold;
        value.resizeTextForBestFit = true;
        value.resizeTextMinSize = 14;
        value.resizeTextMaxSize = 20;
        if (name != "Rating")
        {
            var line = Rect(details, name + "Divider", 20, y + 45, width, 1).gameObject.AddComponent<Image>();
            line.color = new Color32(155, 112, 75, 255);
            line.raycastTarget = false;
        }
        return value;
    }

    private Button MakeButton(RectTransform parent, string name, string caption, float x, float y, float width,
        float height, Action onClick, out Text label)
    {
        var rect = Rect(parent, name, x, y, width, height);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.gameObject.AddComponent<Image>();
        button.onClick.AddListener(() => onClick());
        label = Label(rect, "Label", caption, 0, 0, width, height, 17, TavernUiTheme.Ink);
        label.alignment = TextAnchor.MiddleCenter;
        TavernUiTheme.SkinButton(button);
        return button;
    }

    private Text Label(RectTransform parent, string name, string caption, float x, float y, float width, float height,
        int fontSize, Color color)
    {
        var label = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = fontSize;
        label.text = caption;
        label.color = color;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Wood(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = Rect(parent, name, x, y, width, height);
        TavernUiTheme.SkinDark(rect.gameObject.AddComponent<Image>());
        return rect;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
