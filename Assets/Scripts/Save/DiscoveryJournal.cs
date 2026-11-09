using System.Collections.Generic;

public sealed class DiscoveryJournal
{
    private readonly HashSet<int> items = new HashSet<int>();
    private readonly HashSet<int> monsters = new HashSet<int>();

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

    public void Capture(GameSaveData data)
    {
        data.discoveredItems = new List<int>(items);
        data.discoveredMonsters = new List<int>(monsters);
        data.discoveredItems.Sort();
        data.discoveredMonsters.Sort();
    }

    public void Restore(GameSaveData data)
    {
#if UNITY_EDITOR
        revealAllForTesting = false;
#endif
        items.Clear();
        monsters.Clear();
        if (data?.discoveredItems != null) items.UnionWith(data.discoveredItems);
        if (data?.discoveredMonsters != null) monsters.UnionWith(data.discoveredMonsters);
    }
}
