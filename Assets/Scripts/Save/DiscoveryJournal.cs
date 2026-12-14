using System.Collections.Generic;

public sealed class DiscoveryJournal
{
    private readonly HashSet<int> items = new HashSet<int>();
    private readonly HashSet<int> monsters = new HashSet<int>();
    private readonly HashSet<string> locations = new HashSet<string>(System.StringComparer.Ordinal);
    // 적을 보는 것만으로도 도감이 열리므로 실제 처치 보상은 별도로 기록한다.
    internal bool WoreHunterChest { get; private set; }
    internal bool DefeatedShield => firstShieldDrop;
    internal void RecordEquipment(Item item)
    {
        if (item?.itemId == 4001) WoreHunterChest = true;
    }
    internal bool FirstBossCleared { get; private set; }
    internal int CrimsonSalesRemaining { get; private set; }

    internal int CrimsonBonus(Item dish)
    {
        if (CrimsonSalesRemaining <= 0 || dish == null || dish.price <= 0 ||
            (dish.itemId != 3014 && dish.itemId != 3015 && dish.itemId != 1050)) return 0;
        // Round half a won up consistently in the menu and at checkout.
        return (int)((dish.price * 15L + 50) / 100);
    }

    internal int RedeemCrimsonSale(Item dish)
    {
        int bonus = CrimsonBonus(dish);
        if (bonus > 0) CrimsonSalesRemaining--;
        return bonus;
    }

    internal bool FirstHuntCompleted { get; set; }
    internal int GuidedGrills { get; private set; }
    internal void CountGuidedGrill() => GuidedGrills = System.Math.Min(3, GuidedGrills + 1);
    private int guidedZombieKills;
    private bool firstShieldDrop, firstDepthBossDrop;
    internal bool HasFoundItem(int id) => items.Contains(id);

    internal int BeginLoot(int enemyId, bool tutorialRunning)
    {
        if (enemyId == 1 && tutorialRunning && guidedZombieKills < 3) return ++guidedZombieKills;
        if (enemyId == 2 && !firstShieldDrop) { firstShieldDrop = true; return 1; }
        if (enemyId == 3 && !FirstBossCleared && GameplayTestSettings.UsesRestaurantProgression)
        {
            FirstBossCleared = true;
            CrimsonSalesRemaining = 3;
            return 1;
        }
        if (enemyId == 5 && !firstDepthBossDrop) { firstDepthBossDrop = true; return 1; }
        return 0;
    }

    private int regionalBossClears, epicCraftRewardsUsed;

    private static int CountRegionalBosses(int flags) => (flags & 1) + ((flags >> 1) & 1) + ((flags >> 2) & 1);

    internal static bool IsForgeProgressValid(int clears, int used) =>
        clears >= 0 && clears <= 7 && used >= 0 && used <= CountRegionalBosses(clears);

    internal int RegionalClearCount => CountRegionalBosses(regionalBossClears);

    internal bool IsFirstRegionalClear(int id)
    {
        int flag = id switch { 104 => 1, 105 => 2, 107 => 4, _ => 0 };
        return flag != 0 && (regionalBossClears & flag) == 0;
    }

    internal bool DefeatRegionalBoss(EnemyData enemy)
    {
        int flag = enemy?.EnemyId switch { 104 => 1, 105 => 2, 107 => 4, _ => 0 };
        if (flag == 0 || (regionalBossClears & flag) != 0) return false;
        regionalBossClears |= flag;
        return true;
    }

#if UNITY_EDITOR
    private bool revealAllForTesting;

    public void RevealAllForTesting() => revealAllForTesting = true;
#endif

    public void Discover(Item item)
    {
        if (item != null && (item.itemType == ItemType.Dish || item.itemType == ItemType.Ingredient ||
                             item.itemType == ItemType.PreparedIngredient || item.itemType == ItemType.Equipment))
            items.Add(item.itemId);
    }

    public void Discover(EnemyData enemy)
    {
        if (enemy != null) monsters.Add(enemy.EnemyId);
    }

    public bool Knows(Item item)
    {
#if UNITY_EDITOR
        if (revealAllForTesting)
            return item != null && (item.itemType == ItemType.Dish || item.itemType == ItemType.Ingredient ||
                item.itemType == ItemType.PreparedIngredient || item.itemType == ItemType.Equipment);
#endif
        return item != null && items.Contains(item.itemId);
    }

    public bool Knows(EnemyData enemy)
    {
#if UNITY_EDITOR
        if (revealAllForTesting) return enemy != null;
#endif
        return enemy != null && monsters.Contains(enemy.EnemyId);
    }

    internal const string DepthCrossroads = "depth-crossroads";
    internal event System.Action LocationsChanged;

    internal bool HasVisitedLocation(string locationId) => locations.Contains(locationId);

    public void DiscoverLocation(string locationId)
    {
        if (!string.IsNullOrEmpty(locationId) && locations.Add(locationId))
            LocationsChanged?.Invoke();
    }

    public bool KnowsLocation(string locationId)
    {
#if UNITY_EDITOR
        if (revealAllForTesting) return !string.IsNullOrEmpty(locationId);
#endif
        return locations.Contains(locationId);
    }

    public void Capture(GameSaveData data)
    {
        data.discoveredItems = new List<int>(items);
        data.discoveredMonsters = new List<int>(monsters);
        data.discoveredLocations = new List<string>(locations);
        data.woreHunterChest = WoreHunterChest;
        data.firstBossCleared = FirstBossCleared;
        data.crimsonSalesRemaining = CrimsonSalesRemaining;
        data.firstHuntCompleted = FirstHuntCompleted;
        data.guidedGrills = GuidedGrills;
        data.guidedZombieKills = guidedZombieKills;
        data.firstShieldDrop = firstShieldDrop;
        data.firstDepthBossDrop = firstDepthBossDrop;
        data.regionalBossClears = regionalBossClears;
        data.epicCraftRewardsUsed = epicCraftRewardsUsed;
        data.discoveredItems.Sort();
        data.discoveredMonsters.Sort();
        data.discoveredLocations.Sort(System.StringComparer.Ordinal);
    }

    public void Restore(GameSaveData data)
    {
#if UNITY_EDITOR
        revealAllForTesting = false;
#endif
        items.Clear();
        monsters.Clear();
        locations.Clear();
        WoreHunterChest = data?.woreHunterChest ?? false;
        // Older saves recorded the first boss through its combat skill.
        FirstBossCleared = data?.firstBossCleared == true ||
            data?.combatSkills?.heavyAttack == true || data?.combatSkills?.slamWave == true;
        CrimsonSalesRemaining = FirstBossCleared ? System.Math.Clamp(data.crimsonSalesRemaining, 0, 3) : 0;
        FirstHuntCompleted = data?.firstHuntCompleted ?? false;
        GuidedGrills = System.Math.Clamp(data?.guidedGrills ?? 0, 0, 3);
        guidedZombieKills = data?.guidedZombieKills ?? 0;
        firstShieldDrop = data?.firstShieldDrop ?? false;
        firstDepthBossDrop = data?.firstDepthBossDrop ?? false;
        regionalBossClears = data?.regionalBossClears ?? 0;
        epicCraftRewardsUsed = data?.epicCraftRewardsUsed ?? 0;
        if (data?.discoveredItems != null) items.UnionWith(data.discoveredItems);
        if (data?.discoveredMonsters != null) monsters.UnionWith(data.discoveredMonsters);
        if (data?.discoveredLocations != null) locations.UnionWith(data.discoveredLocations);
        LocationsChanged?.Invoke();
    }
}
