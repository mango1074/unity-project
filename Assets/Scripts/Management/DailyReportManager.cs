using System.Collections;
using UnityEngine;

/// 하루치 영업 실적입니다. 마감 시점에 DailyReportManager가 만들어 정산표 UI로 넘깁니다.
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

    public DailyReport(
        int day,
        int revenue,
        int servedCount,
        int leftWithoutFoodCount,
        int turnedAwayCount,
        float averageGrade,
        float ratingBefore,
        float ratingAfter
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
    }

    /// 오늘 가게에 들어온 손님 수입니다.
    public int TotalCustomerCount => ServedCount + LeftWithoutFoodCount + TurnedAwayCount;
    public bool HasServedDish => ServedCount > 0;
    public float RatingDelta => RatingAfter - RatingBefore;
}

/// 영업 중 실적을 모아 두었다가, 마감하고 손님이 모두 나가면 정산표를 띄웁니다.
public class DailyReportManager : MonoBehaviour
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
    private Coroutine closeOutRoutine;
    private bool dayInProgress;
    private bool subscribedToStoreHours;
    private bool subscribedToReportUI;

    private int revenue;
    private int servedCount;
    private int leftWithoutFoodCount;
    private int turnedAwayCount;
    private int gradeSum;
    private float ratingAtDayStart;

    public bool IsDayInProgress => dayInProgress;

    public bool IsClosingOrShowing => closeOutRoutine != null || (reportUI != null && reportUI.IsShowing);

    public DailyReportSaveData CaptureState() => new DailyReportSaveData
    {
        dayInProgress = dayInProgress, revenue = revenue, servedCount = servedCount,
        leftCount = leftWithoutFoodCount, turnedAwayCount = turnedAwayCount,
        gradeSum = gradeSum, ratingAtDayStart = ratingAtDayStart
    };

    public void RestoreState(DailyReportSaveData data)
    {
        if (closeOutRoutine != null) StopCoroutine(closeOutRoutine);
        closeOutRoutine = null;
        dayInProgress = data.dayInProgress; revenue = data.revenue; servedCount = data.servedCount;
        leftWithoutFoodCount = data.leftCount; turnedAwayCount = data.turnedAwayCount;
        gradeSum = data.gradeSum; ratingAtDayStart = data.ratingAtDayStart;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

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

        // 이미 영업 중에 시작했다면 오늘 장사를 시작한 것으로 칩니다.
        if (storeManager.IsStoreOpen)
        {
            BeginDay();
        }
    }

    /// 손님이 요리를 먹고 값을 치렀을 때 CustomerNPC가 호출합니다.
    public void RecordServedDish(int payment, DishGrade grade)
    {
        revenue += Mathf.Max(0, payment);
        servedCount++;

        // None(요리가 아닌 아이템)은 평균 등급 계산에서 제외합니다.
        if (grade != DishGrade.None)
        {
            gradeSum += (int)grade;
        }
    }

    /// 인내심이 다해 음식을 못 받고 떠난 손님을 기록합니다.
    public void RecordCustomerLeftWithoutFood()
    {
        leftWithoutFoodCount++;
    }

    /// 마감으로 줄에서 돌려보낸 손님을 기록합니다.
    public void RecordCustomersTurnedAway(int count)
    {
        turnedAwayCount += Mathf.Max(0, count);
    }

    private void HandleStoreOpenStateChanged(bool isOpen)
    {
        if (isOpen)
        {
            BeginDay();
            return;
        }

        // 한 번도 영업하지 않은 채로 맞은 마감은 정산하지 않습니다.
        if (!dayInProgress || closeOutRoutine != null)
        {
            return;
        }

        closeOutRoutine = StartCoroutine(CloseOutDayRoutine());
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
        ratingAtDayStart = StoreRatingManager.Instance != null
            ? StoreRatingManager.Instance.CurrentRating
            : 0f;
        dayInProgress = true;
    }

    /// 마감 후 남은 손님이 식사와 계산을 마칠 때까지 기다렸다가 정산합니다.
    private IEnumerator CloseOutDayRoutine()
    {
        if (waitForRemainingCustomers)
        {
            float deadline = Time.time + maximumWaitSeconds;

            while (Time.time < deadline && AnyCustomerRemaining())
            {
                yield return new WaitForSeconds(0.5f);
            }
        }

        dayInProgress = false;
        closeOutRoutine = null;
        ShowReport(BuildReport());
    }

    private static bool AnyCustomerRemaining()
    {
        return FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude).Length > 0;
    }

    private DailyReport BuildReport()
    {
        int day = TimeManager.Instance != null ? TimeManager.Instance.CurrentDay : 0;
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
            ratingAfter
        );
    }

    private void ShowReport(DailyReport report)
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

        reportUI.Show(report);
    }

    private void HandleReportConfirmed()
    {
        if (pauseTimeWhileShown && TimeManager.Instance != null)
        {
            TimeManager.Instance.SetPaused(false);
        }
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
