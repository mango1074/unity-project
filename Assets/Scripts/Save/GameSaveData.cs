using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class GameSaveData
{
    public int version = 1;
    public string savedAtUtc;
    public string scenePath;
    public int money, stage, tables, tools;
    public ExpansionProgressSaveData expansionProgress;
    public int[] upgradeLevels;
    public int knifePouchLevel; // 필드가 없는 이전 저장은 0(미개조)으로 복원됩니다.
    public Vector3 playerPosition;
    public float health;
    public ProgressionSaveData progression;
    public SkillEffectsSaveData skills;
    public CombatSkillSaveData combatSkills; // 이전 저장의 null은 미해금 상태로 복원한다.
    public List<SavedChest> chests;
    public List<SavedCookingJob> cookingJobs;
    public List<SavedCookingJob> ovenJobs; // Legacy saves recorded oven jobs separately.
    public List<SavedItem> inventory = new List<SavedItem>();
    public string[] equipment;
    public SavedItem heldItem;
    public SavedItem trayItem;
    public float mealCooldown;
    public List<SavedFoodBuff> foodBuffs = new List<SavedFoodBuff>();
    public string recipeBook;
    public List<string> dailyMenuRecipeIds;
    public bool dailyMenuConfirmed;
    public bool woreHunterChest;
    public bool firstBossCleared;
    public int crimsonSalesRemaining;
    public bool firstHuntCompleted;
    public int guidedGrills;
    public int guidedZombieKills;
    public bool firstShieldDrop, firstDepthBossDrop;
    public bool firstDayGuideFinished;
    public StoreMenuServiceSave menuService;
    public List<SavedGuest> guests;
    public bool stovePurchasedFirst;
    public StoreStaffSaveData staff;
    public List<int> discoveredItems;
    public List<int> discoveredMonsters;
    public List<string> discoveredLocations;
    public int regionalBossClears, epicCraftRewardsUsed;
    public int minute, hour, day, month, season, year;
    public int sleepFatigueMinutes, sleepFatiguePercent;
    public int minutesAwake;
    public DishGrade[] ratingHistory;
    public float earlyClosePenalty;
    public DailyReportSaveData dailyReport;
    public List<SavedTablePlacement> tablePlacements;
    public List<SavedTableStyle> tableStyles;
    public List<SavedStoreTile> storeTileEdits;
    public List<SavedCookingToolPlacement> cookingToolPlacements;
    public List<SavedTestCookingTool> testCookingTools;
    public List<SavedStoreRelocation> storeRelocations;
    public int skippedExpansionTiles;
    public SavedItem servingCounterItem;
    public List<SavedTable> tableItems = new List<SavedTable>();
    public List<string> removedPickups = new List<string>();
    public List<SavedDrop> drops = new List<SavedDrop>();
}

[Serializable]
public sealed class SavedItem
{
    public bool hasItem;
    public string id;
    public int count = 1;
    public DishGrade grade;
    public int adjustment;
    public int inventoryPosition;
}

[Serializable]
public sealed class SavedTable { public string path; public SavedItem item; }
[Serializable]
public sealed class SavedDrop { public Vector3 position; public SavedItem item; }
[Serializable]
public sealed class SavedFoodBuff { public DishGrade grade; public string itemId; public float remaining; }

[Serializable]
public sealed class ProgressionSaveData
{
    public int availablePoints, consecutiveFailures;
    public int[] invested = new int[PlayerProgression.StatCount];
    public int[] choices = EmptyChoices();

    // The first six enum values retain their original indices.
    public bool HasSupportedLayout => invested != null && choices != null &&
        ((invested.Length == 6 && choices.Length == 30) ||
         (invested.Length == PlayerProgression.StatCount && choices.Length == PlayerProgression.StatCount * 5));

    private static int[] EmptyChoices()
    {
        var values = new int[PlayerProgression.StatCount * 5];
        for (int i = 0; i < values.Length; i++) values[i] = -1;
        return values;
    }
}

[Serializable]
public sealed class SkillEffectsSaveData
{
    public float shield, sinceLastHit, stationaryElapsed;
    public bool hasBeenHit, secondLifeUsed, previousLowGrade;
    public float[] remaining = new float[7];
    public string previousRecipe;
    public List<string> recipeRotation = new List<string>();
    public int repeatCount, cookingCount, tablePurchases, saleCount;
    public int expansionCredit, upgradeCredit, expansionInvestment;
}

[Serializable]
public sealed class DailyReportSaveData
{
    public bool dayInProgress;
    public int revenue, servedCount, leftCount, turnedAwayCount, gradeSum;
    public int staffServed, shiftStaff;
    public int shiftDay, shiftMonth, shiftYear;
    public Season shiftSeason;
    public float ratingAtDayStart;
    public StorePeriodReport[] periods;
    public StoreRankSaveData rankProgress;
    public List<SavedDailyReport> history;
}

[Serializable]
public struct SavedDailyReport
{
    public int day, month, year;
    public Season season;
    public int revenue, servedCount, leftCount, turnedAwayCount;
    public int staffServed, staffWagesPaid, staffWagesUnpaid;
    public bool ratingSampleCountKnown;
    public int ratingSamples;
    public float averageGrade, ratingBefore, ratingAfter;
    public StorePeriodReport[] periods;
    public StoreRankRecap rankRecap;

    internal SavedDailyReport(DailyReport report, int month, Season season, int year)
    {
        day = report.Day;
        this.month = month;
        this.season = season;
        this.year = year;
        revenue = report.Revenue;
        staffServed = report.StaffServed;
        staffWagesPaid = report.StaffWagesPaid;
        staffWagesUnpaid = report.StaffWagesUnpaid;
        servedCount = report.ServedCount;
        leftCount = report.LeftWithoutFoodCount;
        turnedAwayCount = report.TurnedAwayCount;
        ratingSampleCountKnown = false;
        ratingSamples = 0;
        averageGrade = report.AverageGrade;
        ratingBefore = report.RatingBefore;
        ratingAfter = report.RatingAfter;
        periods = report.Periods;
        rankRecap = null;
    }

    internal string DateLabel => $"{year}년 {TimeManager.FormatSeason(season)} {month}월 {day}일";

    internal DailyReport ToReport() =>
        new DailyReport(day, revenue, servedCount, leftCount, turnedAwayCount, averageGrade, ratingBefore, ratingAfter, periods,
            staffServed, staffWagesPaid, staffWagesUnpaid);
}
