using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class PlayerAttack : MonoBehaviour
{
    [SerializeField] private GameObject[] attackArea;
    [SerializeField] public float damage=3f;
    private Animator animator;
    private WaitForSeconds wait; // 칼 공격시간
    private void Awake()
    {
        animator = GetComponentInParent<Animator>();
        wait = new WaitForSeconds(0.5f);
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
        Vector2 mouseDir = (mouseWorldPos - transform.position);
        animator.SetFloat("AttackX", mouseDir.x);
        animator.SetFloat("AttackY", mouseDir.y);

        // 공격 트리거 작동 (현재의 LastMoveX, Y 기반으로 공격 시작)
        animator.SetTrigger("DoAttack");
        if (mouseDir.y < 0) 
            attackArea[0].SetActive(true);
        else if (mouseDir.y >= 0)
            attackArea[1].SetActive(true);
        else if (mouseDir.x < 0)
            attackArea[2].SetActive(true);
        else if (mouseDir.x >= 0)
            attackArea[3].SetActive(true);

        yield return wait;

        Manager.Instance.isAttacking = false;
        for(int i = 0; i < attackArea.Length; i++)
        {
            attackArea[i].SetActive(false);
        }
    }
}
