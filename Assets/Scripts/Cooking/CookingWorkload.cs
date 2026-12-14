using System;
using UnityEngine;

[Serializable]
public sealed class CookingProcessSettings
{
    [Tooltip("요리 스탯 0 / 도구 강화 0 기준 손질 횟수")]
    [Min(1)] public int sliceActions = 10;
    [Tooltip("요리 스탯 0 / 도구 강화 0 기준 전체 조리 시간 (초)")]
    [Min(1f)] public float durationSeconds = 8f;
    [Tooltip("프라이팬에서 필요한 뒤집기 횟수")]
    [Range(1, 6)] public int flipActions = 1;
    [Tooltip("냄비에 물을 채우는 준비 시간 (초). 조리 시간과 별도입니다.")]
    [Min(0.1f)] public float waterFillSeconds = 1.2f;
}

/// <summary>Snapshots ingredient workload when a cooking session starts.</summary>
public struct CookingWorkload
{
    public int SliceActions { get; private set; }
    public int FlipActions { get; private set; }
    public float Duration { get; private set; }
    public float WaterFillDuration { get; private set; }

    public static CookingWorkload Resolve(Item item, ItemProcessType process, Component station)
    {
        int points = PlayerProgression.Current != null ? PlayerProgression.Current.CookingPoints : 0;
        int upgrade = CookingToolUpgradeManager.Instance != null
            ? CookingToolUpgradeManager.Instance.GetLevel(station) : 0;
        var gear = EquipmentManager.CurrentUtility;
        float bonus = gear.workEfficiency;
        if (process == ItemProcessType.Stove || process == ItemProcessType.Oven) bonus += gear.bakingEfficiency;
        return Calculate(item != null ? item.GetCookingSettings(process) : null, process, points, upgrade, bonus);
    }

    internal static CookingWorkload RestoreTimed(int flips, float waterDuration) =>
        new CookingWorkload { FlipActions = flips, WaterFillDuration = waterDuration };

    public static CookingWorkload Calculate(CookingProcessSettings settings, ItemProcessType process,
        int cookingPoints, int upgradeLevel, float equipmentBonus = 0f)
    {
        settings = settings ?? new CookingProcessSettings();
        float efficiency = 1f + Mathf.Clamp(equipmentBonus, 0f, .33f) + Mathf.Clamp(cookingPoints, 0, 50) * 0.02f + Mathf.Clamp(upgradeLevel, 0, 3) * 0.2f;
        int flips = Mathf.Clamp(settings.flipActions, 1, 6);
        return new CookingWorkload
        {
            SliceActions = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(1, settings.sliceActions) / efficiency)),
            FlipActions = flips,
            // Keep every flip window long enough to react even at maximum skill.
            Duration = Mathf.Max(process == ItemProcessType.Fry ? flips * 2.5f : 2f,
                Mathf.Max(1f, settings.durationSeconds) / efficiency),
            WaterFillDuration = Mathf.Max(0.3f, settings.waterFillSeconds / efficiency)
        };
    }
}
