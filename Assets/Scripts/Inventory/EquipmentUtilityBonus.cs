using System;
using System.Text;
using UnityEngine;

[Serializable]
public struct EquipmentUtilityBonus
{
    [Range(0, 0.5f)] public float gatheringSpeed;
    [Range(0, 0.35f)] public float gatheringYield;
    [Range(0, 0.12f)] public float cookingWindow;
    [Range(0, 20)] public float heatTolerance;
    [Range(0, 0.5f)] public float monsterYieldChance;

    public float workEfficiency, bakingEfficiency, qualityPoints, restaurantSpeed, masteryRate;

    public static EquipmentUtilityBonus operator +(EquipmentUtilityBonus a, EquipmentUtilityBonus b) =>
        new EquipmentUtilityBonus { gatheringSpeed = a.gatheringSpeed + b.gatheringSpeed,
            workEfficiency = a.workEfficiency + b.workEfficiency, bakingEfficiency = a.bakingEfficiency + b.bakingEfficiency,
            qualityPoints = a.qualityPoints + b.qualityPoints, restaurantSpeed = a.restaurantSpeed + b.restaurantSpeed,
            masteryRate = a.masteryRate + b.masteryRate,
            gatheringYield = a.gatheringYield + b.gatheringYield, cookingWindow = a.cookingWindow + b.cookingWindow,
            heatTolerance = a.heatTolerance + b.heatTolerance, monsterYieldChance = a.monsterYieldChance + b.monsterYieldChance };

    public EquipmentUtilityBonus Clamped() => new EquipmentUtilityBonus {
        workEfficiency = Mathf.Clamp(workEfficiency, 0, .15f), bakingEfficiency = Mathf.Clamp(bakingEfficiency, 0, .18f),
        qualityPoints = Mathf.Clamp(qualityPoints, 0, 8f), restaurantSpeed = Mathf.Clamp(restaurantSpeed, 0, .5f),
        masteryRate = Mathf.Clamp(masteryRate, 0, .25f),
        gatheringSpeed = Mathf.Clamp(gatheringSpeed, 0, 0.5f), gatheringYield = Mathf.Clamp(gatheringYield, 0, 0.35f),
        cookingWindow = Mathf.Clamp(cookingWindow, 0, 0.12f), heatTolerance = Mathf.Clamp(heatTolerance, 0, 20),
        monsterYieldChance = Mathf.Clamp(monsterYieldChance, 0, 0.5f) };
}

public static class EquipmentPresentation
{
    public static readonly EquipmentSlotType[] DisplaySlots = {
        EquipmentSlotType.Head, EquipmentSlotType.Chest, EquipmentSlotType.Feet, EquipmentSlotType.Accessory };

    public static string SlotName(EquipmentSlotType slot) => slot switch {
        EquipmentSlotType.Head => "모자", EquipmentSlotType.Chest => "작업복",
        EquipmentSlotType.Feet => "신발", _ => "장신구" };

    public static string Describe(Item item)
    {
        if (item == null) return "";
        var text = new StringBuilder();
        text.Append(EquipmentRarityStyle.Name(item.equipmentRarity)).Append(" · ")
            .Append(EquipmentRarityStyle.Discipline(item.equipmentDiscipline)).Append(" · ")
            .Append(SlotName(item.equipmentSlot)).AppendLine(" · 착용 중 적용");
        if (!string.IsNullOrWhiteSpace(item.description)) text.AppendLine(item.description).AppendLine();
        text.Append(DescribeEffects(item));
        return text.ToString().TrimEnd();
    }

    internal static string DescribeEffects(Item item)
    {
        var text = new StringBuilder();
        var bonus = item.equipmentBonus;
        bonus.defence += item.defenceBonus;
        AppendStatEffects(text, bonus);
        var u = item.equipmentUtility.Clamped();
        Add(text, "채집 속도", u.gatheringSpeed * 100, "%");
        Add(text, "채집 추가 수확률", u.gatheringYield * 100, "%p");
        Add(text, "조리 판정 여유", u.cookingWindow * 100, "%p (양쪽)");
        Add(text, "가열 온도 여유", u.heatTolerance, "도 (양쪽)");
        Add(text, "조리 효율", u.workEfficiency * 100, "%");
        Add(text, "화로·오븐 효율", u.bakingEfficiency * 100, "%");
        Add(text, "상급 이상 확률", u.qualityPoints, "%p");
        Add(text, "식당 내 이동 속도", u.restaurantSpeed);
        Add(text, "요리 숙련도 획득", u.masteryRate * 100, "%");
        if (u.monsterYieldChance > 0)
            text.Append("몬스터 재료 드롭 성공 시 ").Append((u.monsterYieldChance * 100).ToString("0.#")).AppendLine("% 확률로 1개 추가");
        return text.ToString().TrimEnd();
    }

    public static string Tooltip(Item item) => item != null && item.itemType == ItemType.Equipment
        ? item.itemName + "\n" + Describe(item) : item != null ? item.description : "";

    internal static void AppendStatEffects(StringBuilder text, StatValues bonus)
    {
        Add(text, "최대 체력", bonus.maxHealth);
        Add(text, "근접 공격력", bonus.meleeDamage);
        Add(text, "스킬 공격력", bonus.skillDamage);
        Add(text, "피해 감소율", bonus.defence, "%p");
        Add(text, "치명타 확률", bonus.criticalChance, "%p");
        Add(text, "치명타 배율", bonus.criticalMultiplier);
        Add(text, "이동 속도", bonus.moveSpeed);
        Add(text, "공격 간격", bonus.attackInterval, "초");
    }

    private static void Add(StringBuilder text, string name, float value, string unit = "")
    {
        if (!Mathf.Approximately(value, 0)) text.Append(name).Append(' ').Append(value.ToString("+0.##;-0.##")).AppendLine(unit);
    }
}
