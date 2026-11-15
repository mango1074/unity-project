using System;
using System.Collections.Generic;
using UnityEngine;

public partial class StoreManager : MonoBehaviour
{
    public static StoreManager Instance { get; private set; }

    [Header("영업 시간 설정")]
    [SerializeField] private int openHour = 6;   //오픈시간
    [SerializeField] private int closeHour = 20; //마감시간

    public const int DailyMenuLimit = 3;
    private readonly List<CookingRecipe> dailyMenu = new List<CookingRecipe>(DailyMenuLimit);

    public bool UsesDailyMenu => gameObject.scene.path == "Assets/Scenes/정은기.unity";
    public IReadOnlyList<CookingRecipe> DailyMenu => dailyMenu;
    public bool DailyMenuConfirmed { get; private set; }
    public bool IsStoreOpen { get; private set; }
    public event Action<bool> OnStoreOpenStateChanged;

    private void Awake()
    {
        if (Instance!=null && Instance!=this) { Destroy(gameObject); return; }
        Instance = this;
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
        if (!UsesDailyMenu || IsStoreOpen || !IsMenuRecipe(recipe)) return;
        if (!dailyMenu.Remove(recipe))
        {
            if (dailyMenu.Count >= DailyMenuLimit) return;
            dailyMenu.Add(recipe);
        }
        DailyMenuConfirmed = false;
    }

    internal void ConfirmDailyMenu()
    {
        if (!UsesDailyMenu || IsStoreOpen || DailyMenuConfirmed || dailyMenu.Count == 0) return;
        DailyMenuConfirmed = true;
        if (TimeManager.Instance != null) HandleHourChanged();
    }

    internal CookingRecipe PickDailyMenuRecipe()
    {
        if (!UsesDailyMenu || !IsTakingOrders || dailyMenu.Count == 0) return null;
        var supply = GetMenuSupply();
        var candidates = new List<CookingRecipe>(DailyMenuLimit);
        foreach (var recipe in dailyMenu)
            if (supply[recipe].Available > 0) candidates.Add(recipe);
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
        if (TimeManager.Instance != null) HandleHourChanged();
    }

    internal static bool IsMenuRecipe(CookingRecipe recipe)
    {
        return recipe != null && recipe.IsValid && recipe.ResultItem.itemType == ItemType.Dish
            && RecipeBookManager.Instance != null && RecipeBookManager.Instance.IsUnlocked(recipe);
    }

    private void HandleHourChanged()
    {
        UpdateOpenState(TimeManager.Instance.CurrentHour, invokeEvent: true);
    }

    private void UpdateOpenState(int hour, bool invokeEvent)
    {
        bool withinHours = hour >= openHour && hour < closeHour;
        if (UsesDailyMenu && IsStoreOpen && !withinHours) DailyMenuConfirmed = false;
        bool shouldBeOpen = withinHours && (!UsesDailyMenu || (DailyMenuConfirmed && dailyMenu.Count > 0));
        if (shouldBeOpen == IsStoreOpen) return; 
        IsStoreOpen = shouldBeOpen;

        if (invokeEvent)
            OnStoreOpenStateChanged?.Invoke(IsStoreOpen);

        Debug.Log(IsStoreOpen ? "[StoreManager] 가게 개장" : "[StoreManager] 가게 마감");
    }
}
