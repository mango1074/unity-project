using UnityEngine;
using UnityEngine.UI;

internal sealed class StoreTrafficReportView
{
    private static readonly string[] Headings = { "시간대", "방문", "서빙", "이탈", "마감", "최대 줄", "매출" };
    private static readonly float[] Edges = { 0, 0.15f, 0.25f, 0.35f, 0.45f, 0.55f, 0.70f, 1f };
    internal const int Height = 203;
    private static readonly string[] MetricSprites = { "ReportSeat", "ReportWait", "ReportBasket", "ReportTip" };
    private readonly RectTransform root;
    private readonly Text unavailable, nextStep;
    private readonly Text[] metrics = new Text[4];
    private readonly GameObject diagnosis;
    private readonly Text[,] cells = new Text[StoreTraffic.PeriodCount, Headings.Length];
    private readonly GameObject grid;

    internal StoreTrafficReportView(RectTransform parent, Font font, float x, float y, float width)
    {
        root = StoreEditorControls.Rect(parent, "TrafficReport", x, y, width, Height);
        var background = root.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(background, TavernUiTheme.SlotPaper);
        background.raycastTarget = false;
        StoreEditorControls.Label(root, "Title", "시간대별 실적 · 미접수는 방문 시도 기준", font, 9, 0, width - 18, 25, 17, TavernUiTheme.Ink);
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
        var diagnosisRect = StoreEditorControls.Rect(root, "ServiceDiagnosis", 9, 135, innerWidth, 59);
        diagnosis = diagnosisRect.gameObject;
        var metricIcons = Resources.LoadAll<Sprite>("StoreService/ReportMetrics");
        float metricWidth = innerWidth / metrics.Length;
        for (int i = 0; i < metrics.Length; i++)
        {
            var icon = System.Array.Find(metricIcons, sprite => sprite.name == MetricSprites[i]);
            if (icon != null) StoreRankArt.Icon(diagnosisRect, MetricSprites[i], icon, i * metricWidth, 3, 17);
            float inset = icon == null ? 0f : 21f;
            var metric = StoreEditorControls.Label(diagnosisRect, "Metric" + i, "", font,
                i * metricWidth + inset, 0, metricWidth - inset - 3, 22, 15, TavernUiTheme.Ink);
            metric.resizeTextForBestFit = true;
            metric.resizeTextMinSize = 11;
            metric.resizeTextMaxSize = 15;
            metric.fontStyle = FontStyle.Bold;
            metrics[i] = metric;
        }
        nextStep = StoreEditorControls.Label(diagnosisRect, "NextAction", "", font, 0, 28, innerWidth, 29, 15, TavernUiTheme.Ink);
        nextStep.resizeTextForBestFit = true;
        nextStep.resizeTextMinSize = 12;
        nextStep.resizeTextMaxSize = 15;
    }

    internal void Show(StorePeriodReport[] periods)
    {
        bool hasData = periods != null && periods.Length == StoreTraffic.PeriodCount;
        grid.SetActive(hasData);
        unavailable.gameObject.SetActive(!hasData);
        diagnosis.SetActive(hasData);
        if (!hasData) return;

        bool recorded = false;
        long full = 0, left = 0, soldOut = 0, tips = 0;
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
            recorded |= band.recordsAdmission;
            full += band.full;
            left += band.left;
            soldOut += band.soldOut;
            tips += band.reputationTips;
        }
        metrics[0].text = recorded ? $"만석 {full:N0}건" : "만석 —";
        metrics[1].text = $"서빙 이탈 {left:N0}건";
        metrics[2].text = recorded ? $"품절 {soldOut:N0}건" : "품절 —";
        metrics[3].text = recorded ? $"팁 {tips:N0}원" : "팁 —";
        nextStep.text = recorded ? RecommendAction(full, left, soldOut) : "이 영업일에는 만석·품절과 평점 팁 기록이 없어요.";
    }

    private static string RecommendAction(long full, long left, long soldOut)
    {
        if (full == 0 && left == 0 && soldOut == 0)
            return "다음 운영 · 기록된 미접수나 서빙 이탈이 없어요.";
        if (left >= full && left >= soldOut)
            return "다음 운영 · 서빙이 지연됐어요. 메뉴 수를 줄이거나 조리 도구와 동선을 개선하세요.";
        if (soldOut >= full)
            return "다음 운영 · 메뉴가 소진됐어요. 재료 재고와 하루 판매량 한도를 확인하세요.";
        return "다음 운영 · 자리가 부족했어요. 좌석 추가나 증축을 검토하세요.";
    }
}
