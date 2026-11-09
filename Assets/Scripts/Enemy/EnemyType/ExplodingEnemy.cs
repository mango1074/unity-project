using System.Collections;
using UnityEngine;

/// 플레이어 감지 → 추적 → 이동하면서 4x4 경고 → 몸체 접촉 또는 시간 만료 시 자폭.
/// 플레이어가 처치하면 기존 드롭을 사용하고, 자폭하면 아이템 없이 사망 처리한다.
public class ExplodingEnemy : Enemy
{
    [Header("Self Destruct (4 x 4)")]
    [Tooltip("경고 후 자폭까지의 최대 시간(초). 플레이어 몸체에 닿으면 즉시 폭발합니다.")]
    [SerializeField, Min(0.1f)] private float fuseTime = 1f;

    private static readonly Vector2 ExplosionSize = new Vector2(4f, 4f);

    // 감지는 detectRange, 자폭 시작은 부모의 AttackRange 검사로 구분한다.
    protected override bool CanAttack() => Target != null && !IsDead
        && Vector2.Distance(CenterPosition, Target.position) <= Mathf.Max(0f, DetectionRange);
    protected override bool CanDealContactDamage => false;
    protected override bool CanMoveWhileAttacking => true;

    protected override IEnumerator AttackRoutine()
    {
        // 경고가 적을 따라 이동한다. 시작 후에는 플레이어가 멀어져도 타이머를 유지한다.
        float warningTime = Mathf.Max(0.1f, fuseTime);
        ShowAttackArea(CenterPosition, ExplosionSize, warningTime, followOwner: true);
        float explodeAt = Time.time + warningTime;
        bool touchedPlayer;
        // PlayerInteract 트리거가 아니라 실제 Player 몸체로 접촉을 판단한다.
        // 접촉 피해와 폭발 피해가 중복되지 않도록 CanDealContactDamage는 false를 유지한다.
        while (!(touchedPlayer = IsTouchingPlayerBody()) && Time.time < explodeAt)
            yield return null;

        // 경고 중 처치/비활성화되면 부모가 코루틴과 경고를 취소한다.
        if (IsDead || !isActiveAndEnabled) yield break;

        // 폭발 순간의 위치로 검사한다. 플레이어가 경고 밖으로 피하면 피해가 없다.
        Vector2 explosionCenter = CenterPosition;
        bool hit = DamagePlayerInBox(explosionCenter, ExplosionSize);
        // 몸체에 닿았다면 InteractionArea의 크기/오프셋과 관계없이 한 번만 피해를 준다.
        if (touchedPlayer && !hit) DealDamageToPlayer(AttackDamage);
        ExplosionBurstEffect.Play(explosionCenter, ExplosionSize, gameObject);
        SelfDestruct(dropItems: false);
        yield break;
    }
}
