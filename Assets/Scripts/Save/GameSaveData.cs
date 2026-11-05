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
    public Vector3 playerPosition;
    public float health;
    public ProgressionSaveData progression;
    public SkillEffectsSaveData skills;
    public List<SavedChest> chests;
    public List<SavedItem> inventory = new List<SavedItem>();
    public string[] equipment;
    public SavedItem heldItem;
    public List<SavedFoodBuff> foodBuffs = new List<SavedFoodBuff>();
    public string recipeBook;
    public List<int> discoveredItems;
    public List<int> discoveredMonsters;
    public int minute, hour, day, month, season, year;
    public DishGrade[] ratingHistory;
    public DailyReportSaveData dailyReport;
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
}

[Serializable]
public sealed class SavedTable { public string path; public SavedItem item; }
[Serializable]
public sealed class SavedDrop { public Vector3 position; public SavedItem item; }
[Serializable]
public sealed class SavedFoodBuff { public string itemId; public float remaining; }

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
    public float ratingAtDayStart;
}



