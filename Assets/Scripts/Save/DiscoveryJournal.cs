using System.Collections.Generic;

public sealed class DiscoveryJournal
{
    private readonly HashSet<int> items = new HashSet<int>();
    private readonly HashSet<int> monsters = new HashSet<int>();
    private readonly HashSet<string> locations = new HashSet<string>(System.StringComparer.Ordinal);
    private int regionalBossClears, epicCraftRewardsUsed;

    private static int CountRegionalBosses(int flags) => (flags & 1) + ((flags >> 1) & 1) + ((flags >> 2) & 1);
    internal int RegionalBossCount => CountRegionalBosses(regionalBossClears);
    internal int EpicCraftRewards => RegionalBossCount - epicCraftRewardsUsed;

    internal static bool IsForgeProgressValid(int clears, int used) =>
        clears >= 0 && clears <= 7 && used >= 0 && used <= CountRegionalBosses(clears);

    internal bool DefeatRegionalBoss(EnemyData enemy)
    {
        int flag = enemy?.EnemyId switch { 104 => 1, 105 => 2, 107 => 4, _ => 0 };
        if (flag == 0 || (regionalBossClears & flag) != 0) return false;
        regionalBossClears |= flag;
        return true;
    }

    internal bool TryUseEpicCraftReward()
    {
        if (EpicCraftRewards <= 0) return false;
        epicCraftRewardsUsed++;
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
        regionalBossClears = data?.regionalBossClears ?? 0;
        epicCraftRewardsUsed = data?.epicCraftRewardsUsed ?? 0;
        if (data?.discoveredItems != null) items.UnionWith(data.discoveredItems);
        if (data?.discoveredMonsters != null) monsters.UnionWith(data.discoveredMonsters);
        if (data?.discoveredLocations != null) locations.UnionWith(data.discoveredLocations);
        LocationsChanged?.Invoke();
    }
}
