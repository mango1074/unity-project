using UnityEngine;

public sealed class Boss2Data : EnemyData
{
    [Header("공격별 피해 배율 (EnemyData의 Damage × 배율)")]
    [Tooltip("3×3, 9×9, 2페이즈의 15×15 내려찍기 각각에 적용하는 피해 배율입니다.")]
    [Min(0f)] public float slamDamageMultiplier = 1f;
    [Tooltip("돌진 한 번당 피해 배율입니다. 2페이즈에서는 각 돌진에 적용합니다.")]
    [Min(0f)] public float chargeDamageMultiplier = 1f;
    [Tooltip("메테오 한 차례의 피해 배율입니다. 동시에 떨어지는 두 발은 중복 타격하지 않습니다.")]
    [Min(0f)] public float meteorDamageMultiplier = 1f;
    [Tooltip("메테오가 끝난 뒤 4×4 범위에 착지할 때 적용합니다. 전투 시작 연출에는 피해가 없습니다.")]
    [Min(0f)] public float landingDamageMultiplier = 1f;
    [Tooltip("삼각형 또는 사각형 안에 있는 플레이어에게 적용합니다.")]
    [Min(0f)] public float polygonDamageMultiplier = 1f;
}
