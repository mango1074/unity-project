using UnityEngine;

/// 신규 장비 생성용 기준. 기존 에셋을 다시 생성할 때 수동 조정한 수치는 덮어쓰지 않는다.
public static class EquipmentStatBalance
{
    // 일반/고급 사냥꾼은 현재 직접 조정한 수치, 이후 등급은 그 성장 폭을 이어간다.
    private static readonly float[,] HunterHealth = { {13,10,7}, {17,18,10}, {24,28,14}, {32,40,18}, {42,55,23} };
    private static readonly float[,] HunterAttack = { {2,1,2}, {3,5,2}, {5,8,3}, {7,12,4}, {10,17,5} };
    private static readonly float[,] HunterDefence = { {2,1,2}, {3,5,2}, {5,7,3}, {7,10,4}, {10,13,5} };
    private static readonly float[,] GatherHealth = { {10,12,5}, {15,18,7}, {22,26,10}, {30,36,14}, {39,47,18} };
    private static readonly float[,] CookHealth = { {8,12,4}, {12,18,6}, {18,26,8}, {25,36,11}, {34,47,15} };

    public static void Apply(Item item)
    {
        int tier = Mathf.Clamp((int)item.equipmentRarity, 0, 4);
        int slot = item.equipmentSlot == EquipmentSlotType.Head ? 0 : item.equipmentSlot == EquipmentSlotType.Chest ? 1
            : item.equipmentSlot == EquipmentSlotType.Feet ? 2 : 3;
        var stats = new StatValues();
        var utility = new EquipmentUtilityBonus();
        if (item.equipmentDiscipline == EquipmentDiscipline.Hunting)
        {
            if (slot < 3)
            {
                stats.maxHealth = HunterHealth[tier, slot];
                stats.meleeDamage = HunterAttack[tier, slot];
                stats.defence = HunterDefence[tier, slot];
                if (slot == 2) { stats.moveSpeed = 0.1f * (tier + 1); if (tier >= 2) stats.skillDamage = 0.25f * (tier + 1); }
                if (slot == 0 && tier >= 2) stats.criticalChance = tier + 1;
            }
            else
            {
                stats.meleeDamage = new float[] {2,3,5,7,10}[tier];
                stats.skillDamage = new float[] {1,2,3,4,6}[tier];
                utility.monsterYieldChance = new float[] {.06f,.09f,.12f,.15f,.18f}[tier];
            }
        }
        else if (item.equipmentDiscipline == EquipmentDiscipline.Gathering)
        {
            if (slot < 3)
            {
                stats.maxHealth = GatherHealth[tier, slot];
                utility.gatheringSpeed = new float[] {.04f,.065f,.09f,.115f,.125f}[tier];
                if (slot == 1) stats.defence = new float[] {3,6,9,12,16}[tier];
                if (slot == 2) stats.moveSpeed = new float[] {.25f,.4f,.6f,.8f,1f}[tier];
            }
            else
            {
                stats.maxHealth = new float[] {6,10,15,22,30}[tier];
                utility.gatheringYield = new float[] {.06f,.10f,.14f,.18f,.19f}[tier];
            }
        }
        else if (item.equipmentDiscipline == EquipmentDiscipline.Cooking)
        {
            if (slot < 3) stats.maxHealth = CookHealth[tier, slot];
            if (slot == 1)
            {
                stats.defence = new float[] {3,6,9,12,16}[tier];
                utility.heatTolerance = new float[] {3,5,7,10,12}[tier];
            }
            else utility.cookingWindow = new float[] {.01f,.016f,.022f,.027f,.03f}[tier];
            if (slot == 2) stats.moveSpeed = new float[] {.15f,.25f,.4f,.55f,.7f}[tier];
            if (slot == 3) utility.heatTolerance = new float[] {1,2,2.5f,3,3}[tier];
        }
        else return;
        item.equipmentBonus = stats;
        item.equipmentUtility = utility;
        item.defenceBonus = 0f;
    }
}
