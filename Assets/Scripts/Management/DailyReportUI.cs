using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// 하루 영업이 끝났을 때 실적을 보여 주는 정산표입니다.
/// 아래 칸을 비워 두면 실행할 때 패널을 코드로 만들어 붙입니다.
public class DailyReportUI : MonoBehaviour
{
    [Header("Panel")]
    [Tooltip("비워 두면 실행할 때 정산표 패널을 자동으로 만듭니다.")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text revenueText;
    [SerializeField] private TMP_Text customerText;
    [SerializeField] private TMP_Text gradeText;
    [SerializeField] private TMP_Text ratingText;
    [SerializeField] private Button confirmButton;

    /// 플레이어가 확인 버튼을 눌러 정산표를 닫았을 때 발생합니다.
    public event Action Confirmed;

    private bool listeningToConfirmButton;
    private StoreTrafficReportView trafficView;
    private StoreRankRecapView rankRecapView;
    private RectTransform trafficWindow;
    private Vector2 trafficWindowSize;

    public bool IsShowing => panel != null && panel.activeSelf;

    private void Awake()
    {
        EnsureBuilt();

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    /// 패널이 없으면 코드로 만들어 붙입니다. 이미 씬에 연결돼 있으면 그대로 씁니다.
    private void EnsureBuilt()
    {
        if (panel == null)
        {
            Canvas canvas = DailyReportLayoutBuilder.ResolveCanvas(this);
            DailyReportLayoutBuilder.EnsureEventSystem();

            DailyReportLayoutBuilder.Parts parts =
                DailyReportLayoutBuilder.Build(canvas.transform);

            panel = parts.Panel;
            titleText = parts.TitleText;
            revenueText = parts.RevenueText;
            customerText = parts.CustomerText;
            gradeText = parts.GradeText;
            ratingText = parts.RatingText;
            confirmButton = parts.ConfirmButton;
        }

        if (confirmButton != null && !listeningToConfirmButton)
        {
            confirmButton.onClick.AddListener(Confirm);
            listeningToConfirmButton = true;
        }
    }

    public void Show(DailyReport report, StoreRankRecap rankRecap = null)
    {
        EnsureBuilt();

        if (titleText != null)
        {
            titleText.text = $"{report.Day}일차 마감";
        }

        if (revenueText != null)
        {
            string revenue = $"매출 {report.Revenue:N0}원";
            revenueText.text = report.StaffWagesPaid == 0 && report.StaffWagesUnpaid == 0
                ? revenue
                : $"<size=15>{revenue} · 급여 차감 후 {report.Revenue - report.StaffWagesPaid:N0}원\n" +
                    $"지급 급여 {report.StaffWagesPaid:N0}원" +
                    (report.StaffWagesUnpaid > 0 ? $" · 미지급 {report.StaffWagesUnpaid:N0}원" : "") + "</size>";
        }

        if (customerText != null)
        {
            customerText.text =
                $"손님　　　{report.TotalCustomerCount}명"
                + $"　(서빙 {report.ServedCount} · 이탈 {report.LeftWithoutFoodCount}"
                + $" · 마감 {report.TurnedAwayCount})" + StaffPlates(report);
        }

        if (gradeText != null)
        {
            gradeText.text = $"평균 등급　{FormatAverageGrade(report)}";
        }

        if (ratingText != null)
        {
            ratingText.text = $"가게 평점　{FormatRating(report)}";
        }

        ShowTraffic(report.Periods, rankRecap);
        if (panel != null)
        {
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }
    }

    private void ShowTraffic(StorePeriodReport[] periods, StoreRankRecap rankRecap)
    {
        if (panel == null || confirmButton == null) return;
        if (trafficView == null)
        {
            if (periods == null || periods.Length == 0) return;
            trafficWindow = panel.transform.Find("Window") as RectTransform;
            if (trafficWindow == null) return;
            trafficWindowSize = trafficWindow.sizeDelta;
            var stats = FindAnyObjectByType<PlayerStatsWindow>(FindObjectsInactive.Include);
            var sample = stats != null ? stats.GetComponentInChildren<Text>(true) : null;
            Font font = GameFonts.Resolve(sample != null ? sample.font : null);
            trafficView = new StoreTrafficReportView(trafficWindow, font, 40, 312, trafficWindowSize.x - 80);
            rankRecapView = new StoreRankRecapView(trafficWindow, font, trafficWindowSize.x - 80, 322 + StoreTrafficReportView.Height);
        }
        trafficWindow.sizeDelta = trafficWindowSize + Vector2.up * (StoreTrafficReportView.Height + (rankRecap != null ? 141 : 2));
        rankRecapView.Show(rankRecap);
        trafficView.Show(periods);
        Canvas.ForceUpdateCanvases();
        if (panel.transform is RectTransform viewport && viewport.rect.width > 0 && viewport.rect.height > 0)
            JournalMenu.FitPage(trafficWindow, viewport);
    }

    public void Confirm()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }

        Confirmed?.Invoke();
    }

    internal static string FormatStaffWages(DailyReport report)
    {
        if (report.StaffWagesPaid == 0 && report.StaffWagesUnpaid == 0) return string.Empty;
        int afterWages = report.Revenue - report.StaffWagesPaid;
        return $" · 급여 {report.StaffWagesPaid:N0}원 · 차감 후 {afterWages:N0}원" +
            (report.StaffWagesUnpaid > 0 ? $" · 미지급 {report.StaffWagesUnpaid:N0}원" : "");
    }

    internal static string StaffPlates(DailyReport report) =>
        report.StaffServed > 0 || report.StaffWagesPaid > 0 || report.StaffWagesUnpaid > 0
            ? $"  ·  직원 서빙 {report.StaffServed}접시" : "";

    internal static string FormatAverageGrade(DailyReport report)
    {
        if (!report.HasServedDish)
        {
            return "판매한 요리 없음";
        }

        DishGrade grade = (DishGrade)Mathf.Clamp(Mathf.RoundToInt(report.AverageGrade), 1, 5);
        return $"{grade.ToDisplayString()}　({report.AverageGrade:F1})";
    }

    internal static string FormatRating(DailyReport report)
    {
        float delta = report.RatingDelta;
        string deltaText = Mathf.Abs(delta) < 0.05f
            ? "변동 없음"
            : $"{delta:+0.0;-0.0}";

        return $"{report.RatingBefore:F1} → {report.RatingAfter:F1}　({deltaText})";
    }

    private void OnDestroy()
    {
        if (confirmButton != null && listeningToConfirmButton)
        {
            confirmButton.onClick.RemoveListener(Confirm);
        }

        listeningToConfirmButton = false;
    }
}
