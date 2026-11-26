using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private GameObject[] attackArea;
    private Animator animator;
    private Coroutine attackRoutine;
    private WaitForSeconds hitDelay;
    private WaitForFixedUpdate hitFrame;
    private void Awake()
    {
        animator = GetComponentInParent<Animator>();
        hitDelay = new WaitForSeconds(0.02f);
        hitFrame = new WaitForFixedUpdate();
    }
    public void AttackStart()
    {
        if (Manager.Instance == null || !Manager.Instance.CanAct || Manager.Instance.isAttacking ||
            Mouse.current == null || Camera.main == null)
            return;
        attackRoutine = StartCoroutine(AttackRoutine());
    }
    private IEnumerator AttackRoutine()
    {
        Manager.Instance.isAttacking = true;
        Sfx.Play(SfxId.Swing);
        float startedAt = Time.time;
        float interval = Manager.Instance.Stats != null ? Manager.Instance.Stats.Current.attackInterval : 0.5f;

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
        if (!Manager.Instance.CanAct)
        {
            Manager.Instance.isAttacking = false;
            attackRoutine = null;
            yield break;
        }
        attackArea[activeAttackArea].SetActive(true);
        yield return hitFrame;
        attackArea[activeAttackArea].SetActive(false);

        yield return new WaitForSeconds(Mathf.Max(0, interval - (Time.time - startedAt)));

        Manager.Instance.isAttacking = false;
        attackRoutine = null;
    }

    public void CancelAttack()
    {
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        attackRoutine = null;
        if (attackArea != null)
            foreach (GameObject area in attackArea)
                if (area != null) area.SetActive(false);
        if (Manager.Instance != null) Manager.Instance.isAttacking = false;
        // 종료/스크립트 재로드 중에는 Animator가 이미 해제되었을 수 있다.
        if (animator != null && animator.isActiveAndEnabled && animator.isInitialized)
            animator.ResetTrigger("DoAttack");
    }

    private void OnDisable() => CancelAttack();
}
