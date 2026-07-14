using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerAttack : MonoBehaviour
{
    private Animator animator;
    private void Awake()
    {
        animator = GetComponent<Animator>();
    }
        // Update is called once per frame
        void Update()
    {
        if (Manager.Instance.isAttacking)
            return;
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            StartCoroutine(AttackRoutine());
        }
    }
    private IEnumerator AttackRoutine()
    {
        Manager.Instance.isAttacking = true;

        // 공격 트리거 작동 (현재의 LastMoveX, Y 기반으로 공격 시작)
        animator.SetTrigger("DoAttack");

        // 이 시간 동안은 Update()가 통째로 스킵되므로 LastMove가 절대 변하지 않습니다.
        yield return new WaitForSeconds(0.5f);

        Manager.Instance.isAttacking = false;
    }
}
