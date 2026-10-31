using System.Collections;
using UnityEngine;

/// 감지 후 추적하고, 사거리 안에서는 멈춰 일정 간격으로 화살을 발사한다.
public class Enemy4 : Enemy
{
    [Header("Bow Attack")]
    [Tooltip("화살 발사 시점부터 다음 발사까지의 최소 간격(초)")]
    [SerializeField, Min(0.1f)] private float shotInterval = 3f;
    [Tooltip("활 애니메이션 시작 후 화살이 나가기까지의 시간")]
    [SerializeField, Min(0f)] private float arrowLaunchDelay = 0.3f;
    [SerializeField, Min(0f)] private float shotRecoveryTime = 0.15f;
    [SerializeField] private Sprite arrowSprite;
    [SerializeField, Min(0.1f)] private float arrowSpeed = 8f;
    [SerializeField, Min(0.1f)] private float arrowMaxDistance = 12f;
    [SerializeField] private LayerMask arrowObstacleLayers = 1 << 7;
    private float nextShotAt;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        nextShotAt = Time.time;
    }

    protected override bool CanAttack() => Target != null
        && Vector2.Distance(CenterPosition, Target.position) <= DetectionRange
        && Time.time >= nextShotAt - Mathf.Max(0f, arrowLaunchDelay);

    protected override bool ShouldChaseTarget(float distance) =>
        distance > AttackRange && base.ShouldChaseTarget(distance);

    protected override IEnumerator AttackRoutine()
    {
        Vector2 direction = (Target.position - CenterPosition).normalized;
        if (direction.sqrMagnitude < 0.001f) direction = LastMoveDirection;
        LastMoveDirection = direction;
        PlayAttackAnimation(direction);
        if (arrowLaunchDelay > 0f) yield return new WaitForSeconds(arrowLaunchDelay);
        if (IsDead || !isActiveAndEnabled) yield break;

        // 준비 동작에서 조준한 방향으로 발사한다. 발사 후에는 유도하지 않는다.
        float shotDamage = AttackDamage;
        EnemyArrowProjectile.Launch(CenterPosition, direction, arrowSprite,
            arrowSpeed, arrowMaxDistance, PlayerInteractLayer, arrowObstacleLayers,
            gameObject, () => DealDamageToPlayer(shotDamage));
        nextShotAt = Time.time + Mathf.Max(0.1f, shotInterval);
        if (shotRecoveryTime > 0f) yield return new WaitForSeconds(shotRecoveryTime);
    }
}
