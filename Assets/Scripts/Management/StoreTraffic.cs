using System;
using UnityEngine;

public enum StoreTrafficPeriod { Morning, Lunch, Afternoon, Dinner }

[Serializable]
public struct StorePeriodReport
{
    public int arrivals, served, left, turnedAway, revenue, peakQueue;
    public int full, soldOut, reputationTips;
    public bool recordsAdmission;
}

internal static class StoreTraffic
{
    internal const int PeriodCount = 4;
    internal const int MinimumRatingSamples = 5;
    internal const float ReputationTipThreshold = 8f;
    internal const float ReputationTipRate = 0.05f;
    private const int LunchStart = 11, LunchEnd = 14, DinnerStart = 17, DinnerEnd = 20;
    private static readonly string[] Names = { "오전", "점심", "오후", "저녁" };

    internal static string DinnerRushHours => $"저녁 혼잡 {DinnerStart:00}:00~{DinnerEnd:00}:00";

    internal static string RushHours =>
        $"혼잡 시간 · 점심 {LunchStart:00}:00~{LunchEnd:00}:00 / 저녁 {DinnerStart:00}:00~{DinnerEnd:00}:00";

    internal static StoreTrafficPeriod PeriodAt(int hour)
    {
        if (hour < LunchStart) return StoreTrafficPeriod.Morning;
        if (hour < LunchEnd) return StoreTrafficPeriod.Lunch;
        return hour < DinnerStart ? StoreTrafficPeriod.Afternoon : StoreTrafficPeriod.Dinner;
    }

    internal static StoreTrafficPeriod? RushPeriodAt(int hour)
    {
        if (hour >= LunchStart && hour < LunchEnd) return StoreTrafficPeriod.Lunch;
        if (hour >= DinnerStart && hour < DinnerEnd) return StoreTrafficPeriod.Dinner;
        return null;
    }

    internal static string Name(int index) => Names[index];

    internal static float IntervalMultiplier(float rating) => Mathf.Lerp(1.2f, 0.8f, Mathf.Clamp01(rating / 10f));

    // Preserve the original pace for scenes without restaurant progression.
    internal static int ServiceRank => GameplayTestSettings.UsesRestaurantProgression &&
        DailyReportManager.Instance?.RankCatalog != null ? DailyReportManager.Instance.RankIndex : -1;

    internal static float BasePatience(float fallback) => ServiceRank switch
    {
        0 => 60f, 1 => 55f, 2 => 50f, >= 3 => 45f, _ => fallback
    };

    internal static Vector2 VisitRange(int hour, float rating)
    {
        bool rush = RushPeriodAt(hour).HasValue;
        var seconds = ServiceRank switch
        {
            0 => rush ? new Vector2(8f, 12f) : new Vector2(12f, 16f),
            1 => rush ? new Vector2(6f, 9f) : new Vector2(10f, 14f),
            2 => rush ? new Vector2(4f, 7f) : new Vector2(8f, 11f),
            _ => rush ? new Vector2(3f, 5f) : new Vector2(7f, 10f)
        };
        return seconds * IntervalMultiplier(rating);
    }

    internal static int SpecialtyBonusFor(string scenePath, CookingRecipe recipe, DishGrade grade)
    {
        int rank = DailyReportManager.Instance?.RankIndex ?? 0;
        if (!TavernUiTheme.IsMainScene(scenePath) || rank < 2 || recipe?.ResultItem == null ||
            StoreExpansionManager.Instance?.IsRankMonsterDish(recipe.ResultItem.itemId) != true) return 0;
        return CalculateSpecialtyBonus(recipe, grade);
    }

    private static int CalculateSpecialtyBonus(CookingRecipe recipe, DishGrade grade)
    {
        if (grade < DishGrade.Medium || recipe == null || !recipe.IsValid) return 0;
        int steps = recipe.Steps.Length;
        return steps < 2 ? 0 : Mathf.RoundToInt(recipe.ResultItem.price * (steps >= 3 ? 0.2f : 0.1f));
    }

    internal static StorePeriodReport[] StartDay()
    {
        var records = new StorePeriodReport[PeriodCount];
        for (int i = 0; i < records.Length; i++) records[i].recordsAdmission = true;
        return records;
    }

    internal static int CalculateReputationTip(int menuPrice, float appliedRating, float waitedFraction) =>
        appliedRating >= ReputationTipThreshold && waitedFraction <= 0.5f
            ? Mathf.RoundToInt(Mathf.Max(0, menuPrice) * ReputationTipRate)
            : 0;

    internal static bool IsValid(StorePeriodReport[] periods)
    {
        if (periods == null || periods.Length == 0) return true;
        if (periods.Length != PeriodCount) return false;
        foreach (var record in periods)
            if (record.arrivals < 0 || record.served < 0 || record.left < 0 || record.turnedAway < 0 ||
                record.revenue < 0 || record.peakQueue < 0 || record.full < 0 || record.soldOut < 0 ||
                record.reputationTips < 0 || record.reputationTips > record.revenue) return false;
        return true;
    }
}
