using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StoreManager : MonoBehaviour
{
    public static StoreManager Instance { get; private set; }

    [Header("영업 시간 설정")]
    [SerializeField] private int openHour = 6;   //오픈시간
    [SerializeField] private int closeHour = 20; //마감시간
    [Tooltip("자동화가 갖춰진 뒤 선택적으로 점심 영업을 켤 수 있습니다.")]
    [SerializeField] private bool enableLunchService;
    [Range(0, 23)] [SerializeField] private int lunchOpenHour = 11;
    [Range(1, 24)] [SerializeField] private int lunchCloseHour = 14;
    public int OpenHour => openHour;
    public int CloseHour => closeHour;
    public string ServiceHours => enableLunchService && !scheduledOpenHour.HasValue
        ? $"점심 {lunchOpenHour}~{lunchCloseHour}시 · 저녁 {PlannedOpenHour}~{PlannedCloseHour}시"
        : $"영업 {PlannedOpenHour}~{PlannedCloseHour}시";

    public const int DailyMenuLimit = 7;
    private readonly List<CookingRecipe> dailyMenu = new List<CookingRecipe>(DailyMenuLimit);

    public bool UsesDailyMenu => TavernUiTheme.Supports(gameObject.scene.path);
    public IReadOnlyList<CookingRecipe> DailyMenu => dailyMenu;
    public bool DailyMenuConfirmed { get; private set; }
    public bool IsStoreOpen { get; private set; }
    private int? scheduledOpenHour, scheduledCloseHour;
    private int lastServiceDate;
    internal int PlannedOpenHour => FirstDayTutorial.FirstService ? 17 : scheduledOpenHour ?? openHour;
    internal int PlannedCloseHour => FirstDayTutorial.FirstService ? 20 : scheduledCloseHour ?? closeHour;
    internal bool ServiceEndedToday => !IsStoreOpen && ((lastServiceDate > 0 && lastServiceDate == CurrentServiceDate) ||
        DailyReportManager.Instance?.HasFinishedToday == true);
    internal bool CanEditDailyMenu => UsesDailyMenu && !IsStoreOpen && !ServiceEndedToday &&
        DailyReportManager.Instance?.IsDayInProgress != true;
    public event Action<bool> OnStoreOpenStateChanged;
    internal StoreStaff Staff { get; private set; }

    private void Awake()
    {
        if (Instance!=null && Instance!=this) { Destroy(gameObject); return; }
        Instance = this;
        if (UsesDailyMenu) Staff = gameObject.AddComponent<StoreStaff>();
    }

    private void Start()
    {
        if (TimeManager.Instance == null) return;
        TimeManager.Instance.OnHourChanged += HandleHourChanged;
        TimeManager.Instance.OnMidnight += ResetMenuSales;
        // 간판이 먼저 Start되어도 초기 영업 상태를 전달합니다.
        UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true);
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnHourChanged -= HandleHourChanged;
            TimeManager.Instance.OnMidnight -= ResetMenuSales;
        }
    }

    internal void ToggleDailyMenuRecipe(CookingRecipe recipe)
    {
        if (!CanEditDailyMenu || !IsMenuRecipe(recipe)) return;
        if (!dailyMenu.Remove(recipe))
        {
            if (dailyMenu.Count >= DailyMenuLimit) return;
            dailyMenu.Add(recipe);
        }
        DailyMenuConfirmed = false;
    }

    internal void ConfirmDailyMenu()
    {
        if (!CanEditDailyMenu || DailyMenuConfirmed || dailyMenu.Count == 0) return;
        string issue = DailyMenuConfirmationIssue(GetMenuSupply());
        if (issue != null)
        {
            GameSaveManager.Instance?.SetNotice(issue);
            return;
        }
        DailyMenuConfirmed = true;
        if (TimeManager.Instance != null) HandleHourChanged();
    }

    internal string DailyMenuConfirmationIssue(IReadOnlyDictionary<CookingRecipe, MenuSupply> supply)
    {
        if (ServiceEndedToday) return "오늘 영업은 끝났어요.";
        if (!IsStoreOpen && DailyReportManager.Instance?.IsDayInProgress == true) return "남은 손님을 응대 중이에요.";
        if (TimeManager.Instance?.CurrentHour >= PlannedCloseHour) return "오늘 마감 시각이 지났어요.";
        if (dailyMenu.Count == 0) return "배운 요리를 오늘의 메뉴에 등록하세요.";
        string missingStation = null;
        foreach (var recipe in dailyMenu)
        {
            var portions = supply[recipe];
            if (portions.Available > 0) return null;
            missingStation ??= portions.Blocker;
        }
        return "판매 가능 0접시 · " + (missingStation ?? "재료를 챙기거나 완성 요리를 준비하세요.");
    }

    internal CookingRecipe PickDailyMenuRecipe(out bool soldOut)
    {
        soldOut = false;
        if (!UsesDailyMenu || !IsTakingOrders || dailyMenu.Count == 0) return null;
        var supply = GetMenuSupply();
        var candidates = new List<CookingRecipe>(DailyMenuLimit);
        bool hasPending = false;
        foreach (var recipe in dailyMenu)
        {
            var stock = supply[recipe];
            if (stock.Available > 0) candidates.Add(recipe);
            hasPending |= stock.Pending > 0;
        }
        soldOut = candidates.Count == 0 && !hasPending;
        return candidates.Count == 0 ? null : candidates[UnityEngine.Random.Range(0, candidates.Count)];
    }

    internal List<string> CaptureDailyMenu()
    {
        return dailyMenu.ConvertAll(recipe => recipe.RecipeId);
    }

    internal void RestoreDailyMenu(List<string> recipeIds, bool confirmed, StoreMenuServiceSave service)
    {
        if (!UsesDailyMenu) return;
        dailyMenu.Clear();
        var database = RecipeBookManager.Instance?.Database;
        if (recipeIds != null && database != null)
        {
            foreach (string id in recipeIds)
            {
                if (dailyMenu.Count >= DailyMenuLimit) break;
                if (string.IsNullOrWhiteSpace(id) || !database.TryGetRecipe(id, out var recipe)
                    || !IsMenuRecipe(recipe) || dailyMenu.Contains(recipe)) continue;
                dailyMenu.Add(recipe);
            }
        }
        RestoreMenuService(service);
        DailyMenuConfirmed = confirmed && dailyMenu.Count > 0;
        if (TimeManager.Instance != null)
            UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true, restoringSession: true);
    }

    internal bool IsBusinessHour(int hour)
    {
        int start = UsesDailyMenu ? PlannedOpenHour : openHour;
        int end = UsesDailyMenu ? PlannedCloseHour : closeHour;
        return (hour >= start && hour < end) ||
            (enableLunchService && !scheduledOpenHour.HasValue && hour >= lunchOpenHour && hour < lunchCloseHour);
    }

    internal static bool IsMenuRecipe(CookingRecipe recipe)
    {
        return recipe != null && recipe.IsValid && recipe.ResultItem.itemType == ItemType.Dish
            && RecipeBookManager.Instance != null && RecipeBookManager.Instance.IsUnlocked(recipe);
    }

    internal void ChangeServiceHour(bool opening, int change)
    {
        if (FirstDayTutorial.FirstService || !CanEditDailyMenu) return;
        int start = opening ? Mathf.Clamp(PlannedOpenHour + change, 0, PlannedCloseHour - 1) : PlannedOpenHour;
        int end = opening ? PlannedCloseHour : Mathf.Clamp(PlannedCloseHour + change, start + 1, 24);
        if (start == PlannedOpenHour && end == PlannedCloseHour) return;
        scheduledOpenHour = start;
        scheduledCloseHour = end;
        DailyMenuConfirmed = false;
    }

    internal int FirstDinnerOrders
    {
        get
        {
            int pending = 0;
            foreach (var batch in menuBatches.Values) pending += batch.Pending;
            return pending;
        }
    }

    internal bool MayFinishFirstDinner()
    {
        if (!FirstDayTutorial.FirstService || !IsStoreOpen || FirstDinnerOrders != 0 ||
            CustomerNPC.HasUnfinishedService()) return false;
        if (DailyReportManager.Instance.LifetimeSales >= 3) return true;
        foreach (var stock in GetMenuSupply().Values)
            if (stock.Available > 0 || stock.InProgress > 0) return false;
        return true;
    }

    internal void FinishFirstDinner()
    {
        if (MayFinishFirstDinner()) ClearMenuConfirmation();
    }

    internal bool CloseEarlyForSleep()
    {
        if (!UsesDailyMenu || !IsStoreOpen) return false;
        if (MayFinishFirstDinner()) { ClearMenuConfirmation(); return false; }
        StoreRatingManager.Instance?.ApplyEarlyClosePenalty();
        ClearMenuConfirmation();
        return true;
    }

    internal void ClearMenuConfirmation()
    {
        if (!UsesDailyMenu) return;
        DailyMenuConfirmed = false;
        if (TimeManager.Instance != null) UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true);
    }

    private void HandleHourChanged()
    {
        UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true);
    }

    private void UpdateOpenState(int hour, bool invokeEvent, bool restoringSession = false)
    {
        bool withinHours = (hour >= (UsesDailyMenu ? PlannedOpenHour : openHour) &&
            hour < (UsesDailyMenu ? PlannedCloseHour : closeHour)) ||
            (enableLunchService && hour >= lunchOpenHour && hour < lunchCloseHour);
        if (UsesDailyMenu && !withinHours && (IsStoreOpen || hour >= PlannedCloseHour))
            DailyMenuConfirmed = false;
        bool shouldBeOpen = withinHours && (!UsesDailyMenu || (DailyMenuConfirmed && dailyMenu.Count > 0));
        if (shouldBeOpen == IsStoreOpen) return;
        // A confirmed morning menu may lose its last portion before service starts.
        if (shouldBeOpen && UsesDailyMenu && !restoringSession)
        {
            string issue = DailyMenuConfirmationIssue(GetMenuSupply());
            if (issue != null)
            {
                DailyMenuConfirmed = false;
                GameSaveManager.Instance?.SetNotice(issue);
                return;
            }
        } 
        IsStoreOpen = shouldBeOpen;
        if (IsStoreOpen && UsesDailyMenu) lastServiceDate = CurrentServiceDate;

        if (invokeEvent)
            OnStoreOpenStateChanged?.Invoke(IsStoreOpen);

        Debug.Log(IsStoreOpen ? "[StoreManager] 가게 개장" : "[StoreManager] 가게 마감");
    }
}
