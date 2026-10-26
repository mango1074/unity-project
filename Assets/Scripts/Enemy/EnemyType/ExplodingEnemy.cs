using System.Collections;
using UnityEngine;

/// 플레이어 감지 → 정지한 채 3x3 경고 → 범위 피해 1회 → 자폭.
/// 기존 Enemy의 피격, 사망, 아이템 드롭과 스포너 처치 집계를 그대로 사용한다.
public class ExplodingEnemy : Enemy
{
    [Header("Self Destruct (3 x 3)")]
    [Tooltip("플레이어를 감지한 후 자폭하기까지의 경고 시간(초)")]
    [SerializeField, Min(0.1f)] private float fuseTime = 1f;

    private static readonly Vector2 ExplosionSize = new Vector2(3f, 3f);

    // AttackRange가 아니라 EnemyData.detectRange에 들어오는 즉시 준비한다.
    protected override bool WantsPriorityAttack => PlayerDetected;
    protected override bool CanAttack() => PlayerDetected;
    protected override bool CanDealContactDamage => false;

    private bool PlayerDetected => Target != null && !IsDead
        && Vector2.Distance(CenterPosition, Target.position) <= Mathf.Max(0f, DetectionRange);

    protected override IEnumerator AttackRoutine()
    {
        // Enemy가 공격 중 이동을 막는다. 중심도 저장하여 경고와 피해 범위를 일치시킨다.
        Vector2 explosionCenter = CenterPosition;
        float warningTime = Mathf.Max(0.1f, fuseTime);
        ShowAttackArea(explosionCenter, ExplosionSize, warningTime);
        yield return new WaitForSeconds(warningTime);

        // 경고 중 처치/비활성화되면 부모가 코루틴과 경고를 취소한다.
        if (IsDead || !isActiveAndEnabled) yield break;

        // 폭발 순간의 위치로 검사한다. 플레이어가 경고 밖으로 피하면 피해가 없다.
        DamagePlayerInBox(explosionCenter, ExplosionSize);
        SelfDestruct();
        yield break;
    }
}
