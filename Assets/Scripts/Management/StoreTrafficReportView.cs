using UnityEngine;
using UnityEngine.UI;

internal sealed class StoreTrafficReportView
{
    private static readonly string[] Headings = { "시간대", "방문", "서빙", "이탈", "마감", "최대 줄", "매출" };
    private static readonly float[] Edges = { 0, 0.15f, 0.25f, 0.35f, 0.45f, 0.55f, 0.70f, 1f };
    private readonly RectTransform root;
    private readonly Text unavailable;
    private readonly Text[,] cells = new Text[StoreTraffic.PeriodCount, Headings.Length];
    private readonly GameObject grid;

    internal StoreTrafficReportView(RectTransform parent, Font font, float x, float y, float width)
    {
        root = StoreEditorControls.Rect(parent, "TrafficReport", x, y, width, 156);
        var background = root.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(background, TavernUiTheme.SlotPaper);
        background.raycastTarget = false;
        StoreEditorControls.Label(root, "Title", "시간대별 실적", font, 9, 0, width - 18, 25, 17, TavernUiTheme.Ink);
        unavailable = StoreEditorControls.Label(root, "NoRecords", "시간대별 기록이 없습니다.", font,
            9, 38, width - 18, 35, 15, TavernUiTheme.Ink);

        var table = StoreEditorControls.Rect(root, "Periods", 9, 25, width - 18, 111);
        grid = table.gameObject;
        float innerWidth = width - 18;
        for (int col = 0; col < Headings.Length; col++)
        {
            float left = Edges[col] * innerWidth;
            float span = (Edges[col + 1] - Edges[col]) * innerWidth;
            var header = StoreEditorControls.Label(table, "Column" + col, Headings[col], font, left, 0, span, 22, 14, TavernUiTheme.Ink);
            header.fontStyle = FontStyle.Bold;
            if (col != 0) header.alignment = TextAnchor.MiddleCenter;
            for (int band = 0; band < StoreTraffic.PeriodCount; band++)
            {
                var label = StoreEditorControls.Label(table, $"Period{band}Column{col}", "", font,
                    left, 22 + band * 21, span, 21, 15, TavernUiTheme.Ink);
                if (col != 0) label.alignment = TextAnchor.MiddleCenter;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 15;
                cells[band, col] = label;
            }
        }
        StoreEditorControls.Label(table, "Legend", "방문 시간 기준 · 최대 줄은 해당 시간대의 대기 인원", font,
            0, 109, innerWidth, 19, 12, TavernUiTheme.Ink);
    }

    internal void Show(StorePeriodReport[] periods)
    {
        bool hasData = periods != null && periods.Length == StoreTraffic.PeriodCount;
        grid.SetActive(hasData);
        unavailable.gameObject.SetActive(!hasData);
        if (!hasData) return;
        for (int i = 0; i < periods.Length; i++)
        {
            var band = periods[i];
            cells[i, 0].text = StoreTraffic.Name(i);
            cells[i, 1].text = band.arrivals.ToString();
            cells[i, 2].text = band.served.ToString();
            cells[i, 3].text = band.left.ToString();
            cells[i, 4].text = band.turnedAway.ToString();
            cells[i, 5].text = $"{band.peakQueue}명";
            cells[i, 6].text = $"{band.revenue:N0}원";
        }
    }
}
