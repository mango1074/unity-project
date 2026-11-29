using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// 정산표에 표시할 하루치 영업 실적입니다.
public readonly struct DailyReport
{
    public readonly int Day;
    public readonly int Revenue;
    public readonly int ServedCount;
    public readonly int LeftWithoutFoodCount;
    public readonly int TurnedAwayCount;
    public readonly float AverageGrade;
    public readonly float RatingBefore;
    public readonly float RatingAfter;
    public readonly StorePeriodReport[] Periods;
    public readonly int StaffServed, StaffWagesPaid, StaffWagesUnpaid;

    public DailyReport(
        int day,
        int revenue,
        int servedCount,
        int leftWithoutFoodCount,
        int turnedAwayCount,
        float averageGrade,
        float ratingBefore,
        float ratingAfter,
        StorePeriodReport[] periods = null, int staffServed = 0, int staffWagesPaid = 0, int staffWagesUnpaid = 0
    )
    {
        Day = day;
        Revenue = revenue;
        ServedCount = servedCount;
        LeftWithoutFoodCount = leftWithoutFoodCount;
        TurnedAwayCount = turnedAwayCount;
        AverageGrade = averageGrade;
        RatingBefore = ratingBefore;
        RatingAfter = ratingAfter;
        Periods = periods;
        StaffServed = staffServed;
        StaffWagesPaid = staffWagesPaid;
        StaffWagesUnpaid = staffWagesUnpaid;
    }

    /// 오늘 가게에 들어온 손님 수입니다.
    public int TotalCustomerCount => ServedCount + LeftWithoutFoodCount + TurnedAwayCount;
    public bool HasServedDish => ServedCount > 0;
    public float RatingDelta => RatingAfter - RatingBefore;
}

/// 영업 실적을 모아 정산표를 띄웁니다.
public partial class DailyReportManager : MonoBehaviour
{
    public static DailyReportManager Instance { get; private set; }

    [Header("References")]
    [Tooltip("비워 두면 실행할 때 씬에서 찾습니다.")]
    [SerializeField] private DailyReportUI reportUI;
    [Tooltip("씬에 정산표 UI가 없으면 이 오브젝트에 하나 만들어 붙입니다.")]
    [SerializeField] private bool createReportUIIfMissing = true;

    [Header("마감 처리")]
    [Tooltip("마감 후 남은 손님이 모두 나갈 때까지 기다렸다가 정산표를 띄웁니다.")]
    [SerializeField] private bool waitForRemainingCustomers = true;
    [Tooltip("손님이 끼어서 나가지 못하더라도 이 시간이 지나면 정산표를 띄웁니다.")]
    [Min(1f)]
    [SerializeField] private float maximumWaitSeconds = 60f;
    [Tooltip("정산표가 떠 있는 동안 게임 시간을 멈춥니다.")]
    [SerializeField] private bool pauseTimeWhileShown = true;

    private StoreManager storeManager;
    private TimeManager midnightClock;
    private Coroutine closeOutRoutine;
    private bool dayInProgress;
    private bool subscribedToStoreHours;
    private bool subscribedToReportUI;
    private bool gameFrozen, previousInteracting;
    private float previousTimeScale;

    private int revenue;
    private int servedCount;
    private int leftWithoutFoodCount;
    private int turnedAwayCount;
    private int gradeSum;
    private int staffServed, shiftStaff;
    private int shiftDay, shiftMonth, shiftYear;
    private Season shiftSeason;
    internal int ShiftStaff => shiftStaff;

    internal void RecordStaffDelivery()
    {
        if (dayInProgress) staffServed++;
    }
    private float ratingAtDayStart;
    private StorePeriodReport[] periods;

    private readonly List<SavedDailyReport> history = new List<SavedDailyReport>();

    internal IReadOnlyList<SavedDailyReport> History => history;
    internal float PreviousServiceRating
    {
        get
        {
            if (history.Count == 0) return 5f;
            var previous = history[history.Count - 1];
            if (previous.ratingSampleCountKnown)
                return previous.ratingSamples >= StoreTraffic.MinimumRatingSamples ? previous.ratingAfter : 5f;

            long samples = 0;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                samples += (long)history[i].servedCount + history[i].leftCount;
                if (samples >= StoreTraffic.MinimumRatingSamples) return previous.ratingAfter;
            }
            return 5f;
        }
    }
    public bool IsDayInProgress => dayInProgress;
    internal bool HasFinishedToday
    {
        get
        {
            var clock = TimeManager.Instance;
            if (clock == null || history.Count == 0) return false;
            var last = history[history.Count - 1];
            return last.day == clock.CurrentDay && last.month == clock.CurrentMonth &&
                last.season == clock.CurrentSeason && last.year == clock.CurrentYear;
        }
    }

    // 오늘의 메뉴를 쓰는 가게는 남은 손님을 기다리는 동안에도 조리와 저장을 할 수 있다.
    public bool IsClosingOrShowing => (closeOutRoutine != null && midnightClock == null) || (reportUI != null && reportUI.IsShowing);

    public DailyReportSaveData CaptureState() => new DailyReportSaveData
    {
        dayInProgress = dayInProgress, revenue = revenue, servedCount = servedCount,
        leftCount = leftWithoutFoodCount, turnedAwayCount = turnedAwayCount,
        gradeSum = gradeSum, ratingAtDayStart = ratingAtDayStart,
        staffServed = staffServed, shiftStaff = shiftStaff,
        shiftDay = shiftDay, shiftMonth = shiftMonth, shiftYear = shiftYear, shiftSeason = shiftSeason,
        history = new List<SavedDailyReport>(history), periods = CopyPeriods(), rankProgress = CaptureRank()
    };

    public void RestoreState(DailyReportSaveData data)
    {
        if (closeOutRoutine != null) StopCoroutine(closeOutRoutine);
        closeOutRoutine = null;
        dayInProgress = data.dayInProgress; revenue = data.revenue; servedCount = data.servedCount;
        leftWithoutFoodCount = data.leftCount; turnedAwayCount = data.turnedAwayCount;
        gradeSum = data.gradeSum; ratingAtDayStart = data.ratingAtDayStart;
        staffServed = data.staffServed; shiftStaff = data.dayInProgress ? data.shiftStaff : 0;
        shiftDay = data.shiftDay; shiftMonth = data.shiftMonth; shiftYear = data.shiftYear; shiftSeason = data.shiftSeason;
        if (shiftDay == 0 && dayInProgress) RecordShiftDate();
        periods = data.periods != null && data.periods.Length == StoreTraffic.PeriodCount
            ? (StorePeriodReport[])data.periods.Clone() : null;
        history.Clear();
        if (data.history != null) history.AddRange(data.history);
        RestoreRank(data.rankProgress);
        if (midnightClock != null && !storeManager.IsStoreOpen) StartCloseOut();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        InitializeRank();

        if (reportUI == null)
        {
            reportUI = FindAnyObjectByType<DailyReportUI>();
        }

        // 씬에 정산표가 없으면 직접 만들어 씁니다.
        // DailyReportUI가 Awake에서 패널까지 스스로 구성합니다.
        if (reportUI == null && createReportUIIfMissing)
        {
            reportUI = gameObject.AddComponent<DailyReportUI>();
        }
    }

    private void Start()
    {
        if (reportUI != null)
        {
            reportUI.Confirmed += HandleReportConfirmed;
            subscribedToReportUI = true;
        }
        else
        {
            Debug.LogWarning(
                "[DailyReportManager] DailyReportUI를 찾지 못했습니다. 정산 결과를 Console에만 남깁니다.",
                this
            );
        }

        storeManager = StoreManager.Instance;

        if (storeManager == null)
        {
            Debug.LogWarning(
                "[DailyReportManager] StoreManager를 찾지 못해 마감 정산을 건너뜁니다.",
                this
            );
            return;
        }

        storeManager.OnStoreOpenStateChanged += HandleStoreOpenStateChanged;
        subscribedToStoreHours = true;

        if (storeManager.UsesDailyMenu)
        {
            midnightClock = TimeManager.Instance;
            if (midnightClock != null)
            {
                midnightClock.OnMidnight += HandleMidnight;
                midnightClock.OnHourChanged += RecordQueueAtHourChange;
            }
        }

        if (storeManager.IsStoreOpen && !dayInProgress)
        {
            BeginDay();
        }
    }

    /// 손님이 요리를 먹고 값을 치렀을 때 CustomerNPC가 호출합니다.
    public void RecordServedDish(int payment, DishGrade grade, StoreTrafficPeriod? period = null, int dishId = 0,
        StoreTrafficPeriod? promptRushPeriod = null, int reputationTip = 0)
    {
        payment = Mathf.Max(0, payment);
        revenue += payment;
        servedCount++;
        if (HasPeriod(period))
        {
            periods[(int)period.Value].served++;
            periods[(int)period.Value].revenue += payment;
            periods[(int)period.Value].reputationTips += Mathf.Clamp(reputationTip, 0, payment);
            if (reputationTip > 0) periods[(int)period.Value].recordsAdmission = true;
        }

        // None(요리가 아닌 아이템)은 평균 등급 계산에서 제외합니다.
        if (grade != DishGrade.None)
        {
            gradeSum += (int)grade;
        }
        if (dayInProgress) RecordRankSale(dishId, grade, promptRushPeriod);
    }

    /// 인내심이 다해 음식을 못 받고 떠난 손님을 기록합니다.
    public void RecordCustomerLeftWithoutFood(StoreTrafficPeriod? period = null)
    {
        leftWithoutFoodCount++;
        if (HasPeriod(period)) periods[(int)period.Value].left++;
    }

    /// 마감으로 줄에서 돌려보낸 손님을 기록합니다.
    internal void RecordCustomerTurnedAway(StoreTrafficPeriod? period)
    {
        turnedAwayCount++;
        if (HasPeriod(period)) periods[(int)period.Value].turnedAway++;
    }

    internal void RecordDeclinedVisit(StoreTrafficPeriod period, bool soldOut)
    {
        if (!HasPeriod(period)) return;
        var i = (int)period;
        periods[i].recordsAdmission = true;
        if (soldOut) periods[i].soldOut++;
        else periods[i].full++;
    }

    internal void RecordArrival(StoreTrafficPeriod period)
    {
        if (HasPeriod(period)) periods[(int)period].arrivals++;
    }

    private bool HasPeriod(StoreTrafficPeriod? period) => dayInProgress && periods != null && period.HasValue;

    private StorePeriodReport[] CopyPeriods() => periods == null ? null : (StorePeriodReport[])periods.Clone();

    internal void RecordQueuePeak(int count)
    {
        if (!dayInProgress || periods == null || midnightClock == null || !storeManager.IsStoreOpen) return;
        int index = (int)StoreTraffic.PeriodAt(midnightClock.CurrentHour);
        periods[index].peakQueue = Mathf.Max(periods[index].peakQueue, count);
    }

    private void RecordQueueAtHourChange() => RecordQueuePeak(CustomerNPC.WaitingCustomerCount);

    private void HandleStoreOpenStateChanged(bool isOpen)
    {
        if (isOpen)
        {
            if (midnightClock == null || !dayInProgress) BeginDay();
            return;
        }

        StartCloseOut();
    }

    private void StartCloseOut()
    {
        if (!dayInProgress || closeOutRoutine != null) return;
        closeOutRoutine = StartCoroutine(CloseOutDayRoutine());
    }

    // 자정에 주문이나 식사가 남았으면 기존 영업일의 정산을 미룹니다.
    private void HandleMidnight(int completedDay, int completedMonth, Season completedSeason, int completedYear)
    {
        if (!dayInProgress) return;
        if (CustomerNPC.HasUnfinishedService())
        {
            StartCloseOut();
            return;
        }
        if (closeOutRoutine != null) StopCoroutine(closeOutRoutine);
        closeOutRoutine = null;
        FinishDay(shiftDay, shiftMonth, shiftSeason, shiftYear);
    }

    private void FinishDay(int day, int month, Season season, int year)
    {
        if (!dayInProgress) return;

        dayInProgress = false;
        storeManager?.ClearPreviousDaySales();
        var staff = storeManager?.Staff;
        int staffWages = staff?.SettleWages(shiftStaff) ?? 0;
        shiftStaff = 0;
        DailyReport report = BuildReport(day, staffWages, staff?.UnpaidWages ?? 0);
        history.Add(new SavedDailyReport(report, month, season, year)
        {
            ratingSampleCountKnown = true,
            ratingSamples = StoreRatingManager.Instance?.RatedDishCount ?? 0
        });
        EvaluateRank();
        var record = history[history.Count - 1];
        record.rankRecap = CloseRankDay();
        history[history.Count - 1] = record;
        ShowReport(report, record.rankRecap);
    }

    private void BeginDay()
    {
        if (closeOutRoutine != null)
        {
            StopCoroutine(closeOutRoutine);
            closeOutRoutine = null;
        }

        revenue = 0;
        servedCount = 0;
        leftWithoutFoodCount = 0;
        turnedAwayCount = 0;
        gradeSum = 0;
        staffServed = 0;
        shiftStaff = storeManager?.Staff?.BeginShift() ?? 0;
        ResetRankDay();
        periods = midnightClock != null ? StoreTraffic.StartDay() : null;
        ratingAtDayStart = StoreRatingManager.Instance != null
            ? StoreRatingManager.Instance.CurrentRating
            : 0f;
        RecordShiftDate();
        dayInProgress = true;
    }

    private void RecordShiftDate()
    {
        var clock = TimeManager.Instance;
        if (clock == null) return;
        shiftDay = clock.CurrentDay;
        shiftMonth = clock.CurrentMonth;
        shiftSeason = clock.CurrentSeason;
        shiftYear = clock.CurrentYear;
    }

    /// 마감 후 남은 손님이 식사와 계산을 마칠 때까지 기다렸다가 정산합니다.
    private IEnumerator CloseOutDayRoutine()
    {
        // 마감으로 돌려보낸 손님까지 집계된 뒤에 시작한다.
        yield return null;

        if (midnightClock != null)
        {
            while (CustomerNPC.HasUnfinishedService()) yield return new WaitForSeconds(0.5f);
            // 조리 화면이나 대화창 위에 겹쳐 뜨지 않게 한다.
            while (Manager.Instance != null && Manager.Instance.isInteracting) yield return null;
            closeOutRoutine = null;
            FinishDay(shiftDay, shiftMonth, shiftSeason, shiftYear);
            yield break;
        }

        if (waitForRemainingCustomers)
        {
            float deadline = Time.time + maximumWaitSeconds;
            while (Time.time < deadline && AnyCustomerRemaining())
                yield return new WaitForSeconds(0.5f);
        }

        dayInProgress = false;
        closeOutRoutine = null;
        ShowReport(BuildReport(TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 0));
    }

    private static bool AnyCustomerRemaining()
    {
        return FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude).Length > 0;
    }

    private DailyReport BuildReport(int day, int staffWagesPaid = 0, int staffWagesUnpaid = 0)
    {
        float averageGrade = servedCount > 0 ? (float)gradeSum / servedCount : 0f;
        float ratingAfter = StoreRatingManager.Instance != null
            ? StoreRatingManager.Instance.CurrentRating
            : ratingAtDayStart;

        return new DailyReport(
            day,
            revenue,
            servedCount,
            leftWithoutFoodCount,
            turnedAwayCount,
            averageGrade,
            ratingAtDayStart,
            ratingAfter,
            CopyPeriods(), staffServed, staffWagesPaid, staffWagesUnpaid
        );
    }

    private void ShowReport(DailyReport report, StoreRankRecap rankRecap = null)
    {
        if (reportUI == null)
        {
            Debug.Log(
                $"[DailyReportManager] {report.Day}일차 마감 · 매출 {report.Revenue:N0}원 · "
                + $"손님 {report.TotalCustomerCount}명(서빙 {report.ServedCount} / 이탈 {report.LeftWithoutFoodCount})",
                this
            );
            return;
        }

        if (pauseTimeWhileShown && TimeManager.Instance != null)
        {
            TimeManager.Instance.SetPaused(true);
        }

        FreezeGame();
        reportUI.Show(report, rankRecap);
        Sfx.Play(SfxId.ReportOpen);
    }

    // 사냥 중에 정산표가 떠도 공격받지 않게 한다.
    private void FreezeGame()
    {
        if (!pauseTimeWhileShown || gameFrozen || Manager.Instance == null) return;
        gameFrozen = true;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        previousInteracting = Manager.Instance.isInteracting;
        Time.timeScale = 0f;
        Manager.Instance.isInteracting = true;
    }

    private void UnfreezeGame()
    {
        if (!gameFrozen) return;
        gameFrozen = false;
        if (GameSaveManager.BlocksGameplayInput) return;
        Time.timeScale = previousTimeScale;
        if (Manager.Instance != null) Manager.Instance.isInteracting = previousInteracting;
    }

    private void HandleReportConfirmed()
    {
        if (pauseTimeWhileShown && TimeManager.Instance != null)
        {
            TimeManager.Instance.SetPaused(false);
        }

        UnfreezeGame();
    }

    [ContextMenu("Test/정산표 미리보기")]
    private void ShowSampleReport()
    {
        if (reportUI == null)
        {
            reportUI = FindAnyObjectByType<DailyReportUI>();
        }

        if (reportUI == null)
        {
            Debug.LogWarning("[DailyReportManager] DailyReportUI가 없어 미리보기를 띄울 수 없습니다.", this);
            return;
        }

        ShowReport(new DailyReport(3, 12400, 15, 2, 1, 3.7f, 7.2f, 7.6f));
    }

    private void OnDestroy()
    {
        UnfreezeGame();

        if (midnightClock != null)
        {
            midnightClock.OnMidnight -= HandleMidnight;
            midnightClock.OnHourChanged -= RecordQueueAtHourChange;
        }

        if (subscribedToStoreHours && storeManager != null)
        {
            storeManager.OnStoreOpenStateChanged -= HandleStoreOpenStateChanged;
        }

        if (subscribedToReportUI && reportUI != null)
        {
            reportUI.Confirmed -= HandleReportConfirmed;
        }

        subscribedToStoreHours = false;
        subscribedToReportUI = false;

        if (Instance == this)
        {
            Instance = null;
        }
    }
}
