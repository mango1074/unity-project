using UnityEngine;

public sealed class Boss1Data : EnemyData
{
    [Header("공격별 피해 배율 (EnemyData의 Damage × 배율)")]
    [Tooltip("일반 공격으로 쏘는 전방 검기 한 발의 피해 배율입니다.")]
    [Min(0f)] public float forwardBladeDamageMultiplier = 1f;
    [Tooltip("보스가 사라진 뒤 날아오는 가로 검기와 세로 검기 각각에 적용하는 피해 배율입니다.")]
    [Min(0f)] public float crossBladeDamageMultiplier = 1f;
    [Tooltip("두 검기가 지나간 뒤 4×4 범위에 착지할 때의 피해 배율입니다.")]
    [Min(0f)] public float landingDamageMultiplier = 1f;
}
