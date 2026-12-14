using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class StoreRankSaveData
{
    public int rankIndex, sales;
    public List<int> dishes, highMonsterDishes;
    public int bestRush, lunchToday, dinnerToday, newMonsterDishesToday;
    public List<int> bonusDishIds;
    public bool hasReportedRank;
    public int reportedRank;

    internal static bool IsValid(StoreRankSaveData data)
    {
        if (data == null) return true;
        if (data.rankIndex < 0 || data.sales < 0 || (data.dishes?.Count ?? 0) > data.sales) return false;
        if (data.bestRush < 0 || data.lunchToday < 0 || data.dinnerToday < 0 || data.newMonsterDishesToday < 0 ||
            (data.hasReportedRank && (data.reportedRank < 0 || data.reportedRank > data.rankIndex))) return false;
        if (data.bonusDishIds != null)
        {
            if (data.bonusDishIds.Count > 3L * data.rankIndex) return false;
            var counts = new Dictionary<int, int>();
            foreach (int id in data.bonusDishIds)
            {
                counts.TryGetValue(id, out int used);
                if (id <= 0 || used >= 3) return false;
                counts[id] = used + 1;
            }
        }
        var ids = new HashSet<int>();
        if (data.dishes != null)
            foreach (int id in data.dishes)
                if (id <= 0 || !ids.Add(id)) return false;
        if (data.highMonsterDishes == null) return true;
        foreach (int id in data.highMonsterDishes)
            if (!ids.Remove(id)) return false;
        return data.newMonsterDishesToday <= data.highMonsterDishes.Count;
    }
}

public partial class DailyReportManager
{
    // 한 장당 한 접시에만 적용한다. 승급 시점에 이미 알고 있던 메뉴만 대상이다.
    private readonly List<int> bonusDishIds = new List<int>();
    internal int RemainingRankSales(Item item) => item == null ? 0 : bonusDishIds.FindAll(id => id == item.itemId).Count;

    internal int RedeemRankSale(Item item)
    {
        if (item == null || !bonusDishIds.Remove(item.itemId)) return 0;
        return Mathf.RoundToInt(item.price * 0.2f);
    }

    internal bool EarnedMenu(CookingRecipe recipe)
    {
        if (recipe == null || rankCatalog == null) return false;
        for (int i = 1; i <= rankIndex && i < rankCatalog.Ranks.Count; i++)
            if (Array.IndexOf(rankCatalog.Ranks[i].recipes, recipe) >= 0) return true;
        return false;
    }

    private StoreRankCatalog rankCatalog;
    private int rankIndex, lifetimeSales;
    private readonly HashSet<int> soldDishes = new HashSet<int>();
    private readonly HashSet<int> highMonsterDishes = new HashSet<int>();
    private int bestRush, lunchToday, dinnerToday, newMonsterDishesToday, reportedRank;

    internal StoreRankCatalog RankCatalog => rankCatalog;
    internal int RankIndex => rankIndex;
    internal int LifetimeSales => lifetimeSales;
    internal int SoldDishVarieties => soldDishes.Count;
    internal int CompletedServiceDays => history.Count;
    internal int BestRush => bestRush;
    internal int BossDishVarieties => (soldDishes.Contains(3045) ? 1 : 0) + (soldDishes.Contains(3046) ? 1 : 0);
    internal int HighMonsterVarieties => highMonsterDishes.Count;
    internal bool HasSoldDish(Item dish) => dish != null && soldDishes.Contains(dish.itemId);
    internal bool HasSoldHighMonsterDish(Item dish) => dish != null && highMonsterDishes.Contains(dish.itemId);

    internal string RankTitle(int index) =>
        rankCatalog != null && index >= 0 && index < rankCatalog.Ranks.Count ? rankCatalog.Ranks[index].title : "새내기 식당";

    private void InitializeRank()
    {
        if (TavernUiTheme.Supports(gameObject.scene.path)) rankCatalog = StoreRankCatalog.Load();
    }

    private StoreRankSaveData CaptureRank() => rankCatalog == null ? null : new StoreRankSaveData
    {
        rankIndex = rankIndex, sales = lifetimeSales, dishes = new List<int>(soldDishes),
        highMonsterDishes = new List<int>(highMonsterDishes), bestRush = bestRush,
        lunchToday = lunchToday, dinnerToday = dinnerToday, newMonsterDishesToday = newMonsterDishesToday,
        bonusDishIds = new List<int>(bonusDishIds),
        hasReportedRank = true, reportedRank = reportedRank
    };

    private void RestoreRank(StoreRankSaveData state)
    {
        if (rankCatalog == null || rankCatalog.Ranks.Count == 0) return;
        bonusDishIds.Clear();
        if (state?.bonusDishIds != null) bonusDishIds.AddRange(state.bonusDishIds);
        soldDishes.Clear();
        highMonsterDishes.Clear();
        bestRush = 0;
        ResetRankDay();
        if (state != null)
        {
            rankIndex = Mathf.Clamp(state.rankIndex, 0, rankCatalog.Ranks.Count - 1);
            lifetimeSales = state.sales;
            if (state.dishes != null) soldDishes.UnionWith(state.dishes);
            if (state.highMonsterDishes != null) highMonsterDishes.UnionWith(state.highMonsterDishes);
            lunchToday = state.lunchToday;
            dinnerToday = state.dinnerToday;
            bestRush = Mathf.Max(state.bestRush, lunchToday, dinnerToday);
            newMonsterDishesToday = state.newMonsterDishesToday;
        }
        else
        {
            rankIndex = 0;
            long sales = dayInProgress ? servedCount : 0;
            foreach (var day in history) sales += day.servedCount;
            lifetimeSales = (int)Math.Min(int.MaxValue, sales);
        }
        reportedRank = state != null && state.hasReportedRank ? Mathf.Min(rankIndex, state.reportedRank) : rankIndex;
        EvaluateRank();
        for (int i = 0; i <= rankIndex; i++) UnlockRankRecipes(i);
        RecipeBookManager.Instance?.RefreshKitchenUnlocks();
    }

    private void RecordRankSale(int dishId, DishGrade grade, StoreTrafficPeriod? promptRushPeriod)
    {
        if (rankCatalog == null) return;
        if (lifetimeSales < int.MaxValue) lifetimeSales++;
        if (dishId > 0) soldDishes.Add(dishId);
        if (dishId > 0 && grade >= DishGrade.High && grade <= DishGrade.Best &&
            StoreExpansionManager.Instance?.IsRankMonsterDish(dishId) == true && highMonsterDishes.Add(dishId))
            newMonsterDishesToday++;
        if (promptRushPeriod == StoreTrafficPeriod.Lunch) bestRush = Mathf.Max(bestRush, ++lunchToday);
        if (promptRushPeriod == StoreTrafficPeriod.Dinner) bestRush = Mathf.Max(bestRush, ++dinnerToday);
        EvaluateRank();
    }

    private void EvaluateRank()
    {
        if (rankCatalog == null) return;
        float rating = StoreRatingManager.Instance?.CurrentRating ?? 0f;
        while (rankIndex + 1 < rankCatalog.Ranks.Count)
        {
            var next = rankCatalog.Ranks[rankIndex + 1];
            if (lifetimeSales < next.sales || soldDishes.Count < next.varieties ||
                CompletedServiceDays < next.days || rating < next.rating || bestRush < next.rushServes ||
                HighMonsterVarieties < next.highMonsterVarieties || BossDishVarieties < next.bossDishVarieties) break;
            rankIndex++;
            UnlockRankRecipes(rankIndex, true);
            RecipeBookManager.Instance?.RefreshKitchenUnlocks();
        }
    }

    private void ResetRankDay()
    {
        lunchToday = 0;
        dinnerToday = 0;
        newMonsterDishesToday = 0;
    }

    private StoreRankRecap CloseRankDay()
    {
        if (rankCatalog == null) return null;
        int previous = reportedRank;
        reportedRank = rankIndex;
        int next = rankIndex + 1;
        var recap = new StoreRankRecap
        {
            fromRank = previous, toRank = rankIndex, lunch = lunchToday, dinner = dinnerToday,
            monsterToday = newMonsterDishesToday, bestRush = bestRush, monsterTotal = HighMonsterVarieties,
            nextRushTarget = next < rankCatalog.Ranks.Count ? rankCatalog.Ranks[next].rushServes : 0,
            nextMonsterTarget = next < rankCatalog.Ranks.Count ? rankCatalog.Ranks[next].highMonsterVarieties : 0
        };
        ResetRankDay();
        return recap;
    }

    private void UnlockRankRecipes(int index, bool promoted = false)
    {
        if (index >= rankCatalog.Ranks.Count) return;
        var book = RecipeBookManager.Instance;
        if (book == null) return;
        foreach (var recipe in rankCatalog.Ranks[index].recipes)
        {
            if (recipe == null || recipe.ResultItem == null) continue;
            if (book.IsUnlocked(recipe))
            {
                if (promoted)
                    for (int sale = 0; sale < 3; sale++) bonusDishIds.Add(recipe.ResultItem.itemId);
            }
            else if (!book.RequiresResearch(recipe) || book.HasResearchedIngredient(recipe))
                book.UnlockRecipe(recipe);
        }
    }
}
