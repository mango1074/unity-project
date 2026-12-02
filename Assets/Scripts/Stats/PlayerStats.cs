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
    internal StatValues WithoutModifiers => ApplyTestStats((baseValues + allocatedBonus).Clamped());
    public bool HasBaseData => baseData != null;
    public int BaseKnifeCount => Mathf.Max(0, baseData != null ? baseData.maxKnifeCount : 5);
    public int KnifePouchLevel { get; private set; }
    public int MaxKnifeCount => BaseKnifeCount + KnifePouchLevel;
    public int MaxPillarCount => Mathf.Max(0, baseData != null ? baseData.maxPillarCount : 3);
    private GameplayTestSettings testSettings;
    private bool lastTestMode;
    private int lastFatigue;
    private int Fatigue => GameplayTestSettings.UsesRestaurantProgression && TimeManager.Instance != null
        ? TimeManager.Instance.SleepFatigueStatus.PenaltyPercent : 0;
    private float lastTestSpeed, lastTestInterval;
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
        testSettings = GameplayTestSettings.Current;
        modifiers.Clear();
        Recalculate();
    }

    private void Update()
    {
        RemoveExpiredModifiers(Time.time);
        bool testMode = testSettings != null && testSettings.enableTestStat;
        if (lastFatigue != Fatigue || testMode != lastTestMode || (testMode &&
            (lastTestSpeed != testSettings.testMoveSpeed || lastTestInterval != testSettings.testAttackInterval)))
            Recalculate();
    }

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

    // 장비/음식과 별개인 영구 개조. 사망이나 장비 해제에서는 초기화하지 않습니다.
    internal bool TryExpandKnifePouch(int expectedLevel)
    {
        if (KnifePouchLevel != expectedLevel || KnifePouchLevel >= KnifePouchUpgradeCatalog.MaxLevel) return false;
        RestoreKnifePouchLevel(KnifePouchLevel + 1);
        return true;
    }

    public void RestoreKnifePouchLevel(int level)
    {
        KnifePouchLevel = Mathf.Clamp(level, 0, KnifePouchUpgradeCatalog.MaxLevel);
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
        // 에셋과 장비/음식 보너스는 그대로 두고 테스트 중 최종 두 수치만 덮어씁니다.
        lastTestMode = testSettings != null && testSettings.enableTestStat;
        lastTestSpeed = testSettings != null ? testSettings.testMoveSpeed : 0f;
        lastTestInterval = testSettings != null ? testSettings.testAttackInterval : 0f;
        lastFatigue = Fatigue;
        total.moveSpeed *= 1f - lastFatigue / 100f;
        Current = ApplyTestStats(total.Clamped());
        Changed?.Invoke();
    }

    private StatValues ApplyTestStats(StatValues values)
    {
        if (testSettings != null && testSettings.enableTestStat)
        {
            values.moveSpeed = Mathf.Max(0f, testSettings.testMoveSpeed);
            values.attackInterval = Mathf.Max(0.1f, testSettings.testAttackInterval);
        }
        return values;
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
