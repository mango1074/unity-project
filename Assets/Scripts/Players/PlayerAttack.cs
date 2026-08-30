using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private GameObject[] attackArea;
    private Animator animator;
    private WaitForSeconds attackCooldown;
    private WaitForSeconds hitDelay;
    private WaitForFixedUpdate hitFrame;
    private void Awake()
    {
        animator = GetComponentInParent<Animator>();
        attackCooldown = new WaitForSeconds(0.5f);
        hitDelay = new WaitForSeconds(0.02f);
        hitFrame = new WaitForFixedUpdate();
    }
    public void AttackStart()
    {
        if (Manager.Instance.isAttacking)
            return;
        StartCoroutine(AttackRoutine());
    }
    private IEnumerator AttackRoutine()
    {
        Manager.Instance.isAttacking = true;

        Vector2 mouseScreenPos = Mouse.current.position.ReadValue();
        Vector3 mouseWorldPos = Camera.main.ScreenToWorldPoint(mouseScreenPos);
        Vector2 mouseDir = (mouseWorldPos - transform.position).normalized;

        animator.SetFloat("AttackX", mouseDir.x);
        animator.SetFloat("AttackY", mouseDir.y);

        // 공격 트리거 작동 (현재의 LastMoveX, Y 기반으로 공격 시작)
        animator.SetTrigger("DoAttack");

        int activeAttackArea;
        if (Mathf.Abs(mouseDir.x) <= Mathf.Abs(mouseDir.y))
        {
            activeAttackArea = mouseDir.y < 0 ? 0 : 1;
        }
        else
        {
            activeAttackArea = mouseDir.x < 0 ? 2 : 3;
        }

        yield return hitDelay;
        attackArea[activeAttackArea].SetActive(true);
        yield return hitFrame;
        attackArea[activeAttackArea].SetActive(false);

        yield return attackCooldown;

        Manager.Instance.isAttacking = false;
    }
}
