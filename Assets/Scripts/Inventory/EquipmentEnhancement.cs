using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>같은 원본/강화 단계는 같은 읽기 전용 Item을 공유합니다. 강화는 소유한 1개만 교체합니다.</summary>
public static class EquipmentEnhancement
{
    public const int MaxLevel = 3;
    public const float BonusPerLevel = 0.10f;
    private static readonly Dictionary<Item, Item[]> variants = new Dictionary<Item, Item[]>();

    public static int Level(Item item) => item != null && item.enhancementBase != null
        ? Mathf.Clamp(item.enhancementLevel, 0, MaxLevel) : 0;
    public static Item BaseItem(Item item) => item != null && item.enhancementBase != null ? item.enhancementBase : item;

    public static Item Get(Item item, int level)
    {
        var basis = BaseItem(item);
        if (basis == null || basis.itemType != ItemType.Equipment || level < 0 || level > MaxLevel)
            throw new ArgumentException("올바르지 않은 장비 강화 단계입니다.");
        if (level == 0) return basis;
        if (!variants.TryGetValue(basis, out var levels)) variants[basis] = levels = new Item[MaxLevel];
        if (levels[level - 1] != null) return levels[level - 1];
        var result = UnityEngine.Object.Instantiate(basis);
        result.hideFlags = HideFlags.HideAndDontSave;
        result.name = basis.name + " +" + level;
        result.itemName = basis.itemName + " +" + level;
        result.enhancementBase = basis;
        result.enhancementLevel = level;
        float scale = 1 + BonusPerLevel * level;
        var s = basis.equipmentBonus;
        s.maxHealth *= scale; s.meleeDamage *= scale; s.skillDamage *= scale;
        s.defence *= scale; s.criticalChance *= scale; s.criticalMultiplier *= scale;
        s.moveSpeed *= scale; s.attackInterval *= scale;
        result.equipmentBonus = s;
        result.defenceBonus = basis.defenceBonus * scale;
        var u = basis.equipmentUtility;
        u.gatheringSpeed *= scale; u.gatheringYield *= scale; u.cookingWindow *= scale;
        u.heatTolerance *= scale; u.monsterYieldChance *= scale;
        u.workEfficiency *= scale; u.bakingEfficiency *= scale; u.qualityPoints *= scale;
        u.restaurantSpeed *= scale; u.masteryRate *= scale;
        result.equipmentUtility = u;
        // 판매가/등급은 그대로 유지합니다. 강화는 상위 등급 제작을 대체하지 않습니다.
        return levels[level - 1] = result;
    }

    public static bool TryGetCost(Item item, BlacksmithRecipe recipe, out int price,
        out Dictionary<Item, int> costs, out string reason)
    {
        price = 0; costs = null;
        if (item == null || item.itemType != ItemType.Equipment || recipe == null ||
            recipe.equipment != BaseItem(item) || recipe.price <= 0 || !recipe.TryGetMaterials(out var original))
        { reason = "이 대장간에 해당 장비의 제작법이 없습니다."; return false; }
        int next = Level(item) + 1;
        if (next > MaxLevel) { reason = "최대 강화 단계(+3)입니다."; return false; }
        // 단계별 제작비의 40/70/100%, 제작 재료의 25/50/75% (올림).
        price = (int)Math.Min(int.MaxValue, ((long)recipe.price * (1 + next * 3) + 9) / 10);
        costs = new Dictionary<Item, int>();
        foreach (var cost in original)
        {
            // 제작에 쓴 전용 재료는 희귀 강화에서 다시 요구하지 않는다.
            if (cost.Key.itemId is >= 3042 and <= 3044)
            {
                if (recipe.equipment.equipmentRarity == EquipmentRarity.Epic && next == MaxLevel) costs.Add(cost.Key, 1);
                continue;
            }
            costs.Add(cost.Key, (int)(((long)cost.Value * next + 3) / 4));
        }
        if (next == MaxLevel && recipe.finalEnhancementMaterial != null)
        {
            var rare = recipe.finalEnhancementMaterial;
            costs.TryGetValue(rare, out int required);
            costs[rare] = required + 1;
        }
        reason = string.Empty;
        return true;
    }

    // 입력 목록을 바꾸지 않고 재료 차감/장비 1개 분리/빈 칸까지 먼저 검사합니다.
    internal static bool TryPlan(List<InventorySlot> source, int capacity, Item item, InventorySlot owned,
        Dictionary<Item, int> costs, out List<InventorySlot> planned, out string reason)
    {
        planned = null;
        if (source == null || item == null || item.itemType != ItemType.Equipment || Level(item) >= MaxLevel || costs == null ||
            (owned != null && (!source.Contains(owned) || owned.item != item || owned.count <= 0)))
        { reason = "강화할 장비를 다시 선택해 주세요."; return false; }
        var remaining = new Dictionary<Item, int>(costs);
        var result = new List<InventorySlot>();
        foreach (var slot in source)
        {
            if (slot?.item == null || slot.count <= 0) continue;
            int count = slot.count - (ReferenceEquals(slot, owned) ? 1 : 0);
            if (remaining.TryGetValue(slot.item, out int needed))
            {
                int used = Mathf.Min(needed, count);
                remaining[slot.item] -= used;
                count -= used;
            }
            if (count > 0) result.Add(new InventorySlot { item = slot.item, count = count,
                dishGrade = slot.dishGrade, priceAdjustment = slot.priceAdjustment, displayPosition = slot.displayPosition });
        }
        foreach (var cost in remaining)
            if (cost.Value > 0) { reason = cost.Key.itemName + " 재료가 부족합니다."; return false; }
        if (owned != null)
        {
            var upgraded = Get(item, Level(item) + 1);
            if (!ItemStackTransfer.CanAdd(result, capacity, upgraded, DishGrade.None, 0, 1, out reason)) return false;
            ItemStackTransfer.AddChecked(result, upgraded, DishGrade.None, 0, 1);
        }
        planned = result;
        reason = string.Empty;
        return true;
    }
}
