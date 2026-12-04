using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class KnifePouchUpgrade
{
    public string title;
    [TextArea] public string description;
    [Min(1)] public int price;
    public BlacksmithMaterial[] materials = Array.Empty<BlacksmithMaterial>();
    public EncyclopediaLocation requiredLocation;

    public bool TryGetCosts(out Dictionary<Item, int> costs)
    {
        costs = new Dictionary<Item, int>();
        if (price <= 0 || materials == null || materials.Length == 0) return false;
        foreach (var entry in materials)
        {
            if (entry?.item == null || entry.item.itemType != ItemType.Ingredient || entry.count <= 0) return false;
            costs.TryGetValue(entry.item, out int count);
            if ((long)count + entry.count > int.MaxValue) return false;
            costs[entry.item] = count + entry.count;
        }
        return true;
    }
}

[CreateAssetMenu(menuName = "Equipment/Knife Pouch Upgrades")]
public sealed class KnifePouchUpgradeCatalog : ScriptableObject
{
    public const int MaxLevel = 2;
    [SerializeField] private KnifePouchUpgrade[] upgrades = Array.Empty<KnifePouchUpgrade>();
    public static KnifePouchUpgradeCatalog Load() => Resources.Load<KnifePouchUpgradeCatalog>("KnifePouchUpgrades");
    public KnifePouchUpgrade Get(int targetLevel) => targetLevel > 0 && targetLevel <= MaxLevel &&
        targetLevel <= upgrades.Length ? upgrades[targetLevel - 1] : null;

    // 먼저 계획만 만듭니다. 구매 실패 시 돈/소지품/영구 성장 값을 바꾸지 않습니다.
    public bool TryPlan(int targetLevel, PlayerStats stats, DiscoveryJournal discoveries, int money,
        List<InventorySlot> source, out List<InventorySlot> planned, out string reason)
    {
        planned = null;
        var upgrade = Get(targetLevel);
        if (stats == null || !stats.HasBaseData || source == null || upgrade == null || !upgrade.TryGetCosts(out var costs))
        { reason = "칼집 개조 정보를 확인해 주세요."; return false; }
        if (targetLevel <= stats.KnifePouchLevel) { reason = "이미 구매한 확장입니다."; return false; }
        if (targetLevel != stats.KnifePouchLevel + 1) { reason = "이전 단계의 칼집 확장을 먼저 구매해 주세요."; return false; }
        if (upgrade.requiredLocation != null && (discoveries == null || !discoveries.HasVisitedLocation(upgrade.requiredLocation.Id)))
        { reason = upgrade.requiredLocation.DisplayName + "을 탐험하면 개조할 수 있어요."; return false; }
        if (money < upgrade.price) { reason = "개조 비용이 부족합니다."; return false; }
        var remaining = new Dictionary<Item, int>(costs);
        var result = new List<InventorySlot>();
        foreach (var slot in source)
        {
            if (slot?.item == null || slot.count <= 0) continue;
            int count = slot.count;
            if (remaining.TryGetValue(slot.item, out int needed))
            {
                int used = Mathf.Min(count, needed);
                count -= used; remaining[slot.item] -= used;
            }
            if (count > 0) result.Add(new InventorySlot { item = slot.item, count = count, dishGrade = slot.dishGrade,
                priceAdjustment = slot.priceAdjustment, displayPosition = slot.displayPosition });
        }
        foreach (var cost in remaining)
            if (cost.Value > 0) { reason = cost.Key.itemName + " 재료가 부족합니다."; return false; }
        planned = result;
        reason = string.Empty;
        return true;
    }
}
