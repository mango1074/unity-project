using System;
using UnityEngine;

/// <summary>기본 능력치와 추가 효과에서 함께 사용하는 숫자 묶음입니다. 보너스의 기본값은 모두 0입니다.</summary>
[Serializable]
public struct StatValues
{
    public float maxHealth;
    public float meleeDamage;
    [UnityEngine.Serialization.FormerlySerializedAs("throwDamage")]
    [Tooltip("모아 베기, 연쇄 투척, 도형 폭발에 더하는 스킬 공격력입니다.")]
    public float skillDamage;
    [Tooltip("피해 감소율(%). 최종값은 0~80으로 제한됩니다.")]
    public float defence;
    public float criticalChance;
    public float criticalMultiplier;
    public float moveSpeed;
    [Tooltip("초 단위입니다. 보너스에 음수를 넣으면 더 빠르게 공격합니다.")]
    public float attackInterval;

    public static StatValues Default => new StatValues
    {
        maxHealth = 100, meleeDamage = 5, skillDamage = 0, defence = 50,
        criticalChance = 50, criticalMultiplier = 2, moveSpeed = 5, attackInterval = 0.5f
    };

    public static StatValues operator +(StatValues a, StatValues b)
    {
        return new StatValues
        {
            maxHealth = a.maxHealth + b.maxHealth,
            meleeDamage = a.meleeDamage + b.meleeDamage,
            skillDamage = a.skillDamage + b.skillDamage,
            defence = a.defence + b.defence,
            criticalChance = a.criticalChance + b.criticalChance,
            criticalMultiplier = a.criticalMultiplier + b.criticalMultiplier,
            moveSpeed = a.moveSpeed + b.moveSpeed,
            attackInterval = a.attackInterval + b.attackInterval
        };
    }

    public StatValues Clamped()
    {
        var result = this;
        result.maxHealth = Mathf.Max(1, maxHealth);
        result.meleeDamage = Mathf.Max(0, meleeDamage);
        result.skillDamage = Mathf.Max(0, skillDamage);
        result.defence = Mathf.Clamp(defence, 0, 80);
        result.criticalChance = Mathf.Clamp(criticalChance, 0, 100);
        result.criticalMultiplier = Mathf.Max(1, criticalMultiplier);
        result.moveSpeed = Mathf.Max(0, moveSpeed);
        result.attackInterval = Mathf.Max(0.1f, attackInterval);
        return result;
    }
}
