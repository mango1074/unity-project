using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public class PlayerStats : MonoBehaviour
{
    [SerializeField] private PlayerStatData baseData;
    private StatValues baseValues;
    private StatValues allocatedBonus;
    public StatValues BaseValues => baseValues;
    internal StatValues WithoutModifiers => (baseValues + allocatedBonus).Clamped();
    public StatValues Current { get; private set; }
    public event Action Changed;

    private struct Modifier
    {
        public StatValues bonus;
        public float expiresAt;
    }
    // 같은 출처의 효과는 덮어씁니다. 장비 교체/음식 재섭취로 보너스가 누적되지 않습니다.
    private readonly Dictionary<string, Modifier> modifiers = new Dictionary<string, Modifier>();
    private readonly List<string> expired = new List<string>();

    private void Awake()
    {
        baseValues = baseData != null ? baseData.values : StatValues.Default;
        modifiers.Clear();
        Recalculate();
    }

    private void Update() => RemoveExpiredModifiers(Time.time);

    public void SetModifier(string source, StatValues bonus, float duration = 0)
    {
        if (string.IsNullOrEmpty(source)) return;
        modifiers[source] = new Modifier
        {
            bonus = bonus,
            expiresAt = duration > 0 ? Time.time + duration : float.PositiveInfinity
        };
        Recalculate();
    }

    public void RemoveModifier(string source)
    {
        if (source != null && modifiers.Remove(source)) Recalculate();
    }

    public void SetAllocatedBonus(StatValues bonus)
    {
        allocatedBonus = bonus;
        Recalculate();
    }

    public float GetRemainingSeconds(string source)
    {
        return modifiers.TryGetValue(source, out var modifier)
            ? Mathf.Max(0, modifier.expiresAt - Time.time) : 0;
    }

    private void RemoveExpiredModifiers(float now)
    {
        expired.Clear();
        foreach (var pair in modifiers)
            if (pair.Value.expiresAt <= now) expired.Add(pair.Key);
        foreach (string key in expired) modifiers.Remove(key);
        if (expired.Count > 0) Recalculate();
    }

    private void Recalculate()
    {
        StatValues total = baseValues + allocatedBonus;
        foreach (var modifier in modifiers.Values) total += modifier.bonus;
        Current = total.Clamped();
        Changed?.Invoke();
    }

    public float RollAttackDamage(bool thrown, out bool critical)
    {
        critical = UnityEngine.Random.value < Current.criticalChance / 100f;
        float damage = thrown ? Current.throwDamage : Current.meleeDamage;
        return damage * (critical ? Current.criticalMultiplier : 1);
    }

    public IEnumerable<string> DescribeModifiers()
    {
        foreach (var pair in modifiers)
            yield return float.IsPositiveInfinity(pair.Value.expiresAt) ? pair.Key + " (장비)"
                : pair.Key + " (" + GetRemainingSeconds(pair.Key).ToString("F0") + "초)";
    }
}
