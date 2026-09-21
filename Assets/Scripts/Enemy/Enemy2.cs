using System.Collections;
using UnityEngine;

/// <summary>
/// 자신을 중심으로 3x3 범위를 공격하는 적.
/// 이동, 피격, 체력, 사망 처리는 Enemy의 기능을 그대로 사용한다.
/// </summary>
public class Enemy2 : Enemy
{
    [Header("Surrounding Attack (3 x 3)")]
    [SerializeField] private float attackReadyTime = 0.8f;
    [SerializeField] private float attackEndTime = 2f;

    protected override IEnumerator AttackRoutine()
    {
        // 바라보는 방향만 정한다. 공격 영역은 방향과 무관하다.
        Vector2 attackCenter = CenterPosition;
        Vector2 targetDirection = (Target.position - attackCenter).normalized;
        Vector2 attackDirection;
        Vector2 attackSize = new Vector2(3f, 3f);

        if (Mathf.Abs(targetDirection.x) >= Mathf.Abs(targetDirection.y))
        {
            attackDirection = targetDirection.x < 0f ? Vector2.left : Vector2.right;
        }
        else
        {
            attackDirection = targetDirection.y < 0f ? Vector2.down : Vector2.up;
        }

        LastMoveDirection = attackDirection;
        UpdateAnimation();

        // 보정된 중심을 예고 시작 시 고정한다. 각 방향으로 1.5만큼 공격한다.
        ShowAttackArea(attackCenter, attackSize, attackReadyTime);

        yield return new WaitForSeconds(attackReadyTime);
        PlayAttackAnimation(attackDirection);
        DamagePlayerInBox(attackCenter, attackSize);
        yield return new WaitForSeconds(attackEndTime);
    }
}
