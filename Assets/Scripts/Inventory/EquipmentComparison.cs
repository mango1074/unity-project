using System.Text;
using UnityEngine;

public static class EquipmentComparison
{
    public static string WithEquipped(Item candidate)
    {
        if (candidate == null || candidate.itemType != ItemType.Equipment) return string.Empty;
        var current = EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquipped(candidate.equipmentSlot) : null;
        if (current == candidate) return "현재 장착 중인 장비입니다.";
        return "같은 부위 장비 효과 비교\n현재: " + (current != null ? current.itemName : "미착용") +
            "\n" + Describe(current, candidate);
    }

    // 캐릭터 최종 수치가 아닌 두 장비의 보너스 비교입니다. 최종 능력치에는 상한/음식 등이 적용됩니다.
    public static string Describe(Item before, Item after)
    {
        var text = new StringBuilder();
        StatValues a = before != null ? before.equipmentBonus : default;
        StatValues b = after != null ? after.equipmentBonus : default;
        a.defence += before != null ? before.defenceBonus : 0;
        b.defence += after != null ? after.defenceBonus : 0;
        Add(text, "체력", a.maxHealth, b.maxHealth);
        Add(text, "근접 공격", a.meleeDamage, b.meleeDamage);
        Add(text, "스킬 공격력", a.skillDamage, b.skillDamage);
        Add(text, "피해 감소율", a.defence, b.defence, "%p");
        Add(text, "치명타 확률", a.criticalChance, b.criticalChance, "%p");
        Add(text, "치명타 배율", a.criticalMultiplier, b.criticalMultiplier);
        Add(text, "이동 속도", a.moveSpeed, b.moveSpeed);
        Add(text, "공격 간격", a.attackInterval, b.attackInterval, "초", true);
        EquipmentUtilityBonus u = before != null ? before.equipmentUtility.Clamped() : default;
        EquipmentUtilityBonus v = after != null ? after.equipmentUtility.Clamped() : default;
        Add(text, "채집 속도", u.gatheringSpeed * 100, v.gatheringSpeed * 100, "%");
        Add(text, "추가 수확률", u.gatheringYield * 100, v.gatheringYield * 100, "%p");
        Add(text, "조리 판정 여유", u.cookingWindow * 100, v.cookingWindow * 100, "%p");
        Add(text, "가열 온도 여유", u.heatTolerance, v.heatTolerance, "도");
        Add(text, "조리 효율", u.workEfficiency * 100, v.workEfficiency * 100, "%");
        Add(text, "화로·오븐 효율", u.bakingEfficiency * 100, v.bakingEfficiency * 100, "%");
        Add(text, "상급 이상 확률", u.qualityPoints, v.qualityPoints, "%p");
        Add(text, "식당 내 이동 속도", u.restaurantSpeed, v.restaurantSpeed);
        Add(text, "요리 숙련도 획득", u.masteryRate * 100, v.masteryRate * 100, "%");
        Add(text, "재료 추가 획득률", u.monsterYieldChance * 100, v.monsterYieldChance * 100, "%p");
        return text.Length == 0 ? "장비 효과가 동일합니다." : text.ToString().TrimEnd();
    }

    private static void Add(StringBuilder text, string label, float before, float after, string unit = "", bool lowerBetter = false)
    {
        float delta = after - before;
        if (Mathf.Approximately(delta, 0)) return;
        string color = (lowerBetter ? delta < 0 : delta > 0) ? "26733B" : "B43C32";
        text.Append(label).Append(' ').Append(before.ToString("0.###")).Append(" → ")
            .Append(after.ToString("0.###")).Append(unit).Append(" <color=#").Append(color).Append(">(")
            .Append(delta.ToString("+0.###;-0.###")).Append(")</color>\n");
    }
}
