using System.Collections;
using UnityEngine;

/// <summary>
/// 기본 Enemy보다 넓은 범위를 공격하는 적.
/// 이동, 피격, 체력, 사망 처리는 Enemy의 기능을 그대로 사용한다.
/// </summary>
public class Enemy2 : Enemy
{
    [Header("Wide Attack")]
    [SerializeField] private float attackWidth = 3f;
    [SerializeField] private float attackLength = 4f;
    [SerializeField] private float attackReadyTime = 0.8f;
    [SerializeField] private float attackEndTime = 2f;

    protected override IEnumerator AttackRoutine()
    {
        // 플레이어 방향을 상하좌우 중 가장 가까운 한 방향으로 고정한다.
        Vector2 targetDirection = (Target.position - Rigidbody.position).normalized;
        Vector2 attackDirection;
        Vector2 attackSize;

        if (Mathf.Abs(targetDirection.x) >= Mathf.Abs(targetDirection.y))
        {
            attackDirection = targetDirection.x < 0f ? Vector2.left : Vector2.right;
            attackSize = new Vector2(attackLength, attackWidth);
        }
        else
        {
            attackDirection = targetDirection.y < 0f ? Vector2.down : Vector2.up;
            attackSize = new Vector2(attackWidth, attackLength);
        }

        LastMoveDirection = attackDirection;
        UpdateAnimation();

        // 공격 범위의 절반만큼 앞에 중심을 두어 적의 앞쪽을 넓게 공격한다.
        Vector2 attackCenter = Rigidbody.position + attackDirection * (attackLength * 0.5f);
        ShowAttackArea(attackCenter, attackSize, attackReadyTime);

        yield return new WaitForSeconds(attackReadyTime);
        PlayAttackAnimation(attackDirection);
        DamagePlayerInBox(attackCenter, attackSize);
        yield return new WaitForSeconds(attackEndTime);
    }
}
