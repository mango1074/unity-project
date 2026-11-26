using UnityEngine;

/// <summary>Gathering bonuses are captured when a harvest starts.</summary>
public struct GatheringStats
{
    public float SpeedMultiplier { get; private set; }
    public float YieldBonus { get; private set; }

    public GatheringStats(int points)
    {
        float bonus = PlayerProgression.GetBonus(InvestableStat.Gathering, points);
        SpeedMultiplier = 1f + bonus / 100f;
        YieldBonus = bonus / 200f;
    }

    public GatheringStats WithEquipment(EquipmentUtilityBonus equipment)
    {
        var bonus = equipment.Clamped();
        var result = this;
        result.SpeedMultiplier += bonus.gatheringSpeed;
        result.YieldBonus += bonus.gatheringYield;
        return result;
    }

    internal GatheringStats WithSleepFatigue(int penalty)
    {
        var result = this;
        result.SpeedMultiplier *= 1f - penalty / 100f;
        return result;
    }

    public float GetDuration(float baseSeconds) =>
        Mathf.Max(0.1f, baseSeconds) / (SpeedMultiplier > 0f ? SpeedMultiplier : 1f);

    public int GetYieldCount(int baseCount, float roll)
    {
        if (baseCount <= 0) return 0;
        float extra = baseCount * Mathf.Clamp(YieldBonus, 0f, 0.5f);
        int guaranteed = Mathf.FloorToInt(extra);
        return baseCount + guaranteed + (Mathf.Clamp01(roll) < extra - guaranteed ? 1 : 0);
    }
}
