using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using UnityEditorInternal;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float goToKnifeSpeed = 10f;
    [SerializeField] private GameObject[] AttackArea;

    private Rigidbody2D rb;
    private Animator animator;
    private Vector2 moveInput;
    private Vector2 lastMoveDirection = Vector2.down;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();

        rb.gravityScale = 0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.freezeRotation = true;
    }

    private void Update()
    {
        if (Manager.Instance.isInteracting)
            return;
        ReadMoveInput();
        if (Manager.Instance.isAttacking) 
            return;
        UpdateAnimation();
    }

    private void FixedUpdate()
    {
        if (Manager.Instance.isInteracting)
            return;
        else if (Manager.Instance.isKnifeStuck)
        {
            GoToKnife();
            return;
        }
        rb.MovePosition(rb.position + moveInput * moveSpeed * Time.fixedDeltaTime);
    }

    private void ReadMoveInput()
    {
        moveInput = Vector2.zero;

        if (Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.aKey.isPressed)
        {
            moveInput.x = -1f;
        }
        else if (Keyboard.current.dKey.isPressed)
        {
            moveInput.x = 1f;
        }

        if (Keyboard.current.sKey.isPressed)
        {
            moveInput.y = -1f;
        }
        else if (Keyboard.current.wKey.isPressed)
        {
            moveInput.y = 1f;
        }

        moveInput = moveInput.normalized;

        if (moveInput != Vector2.zero)
        {
            lastMoveDirection = moveInput;
        }
    }

    private void UpdateAnimation()
    {
        animator.SetFloat("MoveX", moveInput.x);
        animator.SetFloat("MoveY", moveInput.y);
        animator.SetFloat("LastMoveX", lastMoveDirection.x);
        animator.SetFloat("LastMoveY", lastMoveDirection.y);
        animator.SetBool("IsMoving", moveInput != Vector2.zero);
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
        if (lastMoveDirection.y < 0) 
            AttackArea[0].SetActive(true);
        else if (lastMoveDirection.y > 0)
            AttackArea[1].SetActive(true);
        else if (lastMoveDirection.x < 0)
            AttackArea[2].SetActive(true);
        else if (lastMoveDirection.x > 0)
            AttackArea[3].SetActive(true);

        // 이 시간 동안은 Update()가 통째로 스킵되므로 LastMove가 절대 변하지 않습니다.
        yield return new WaitForSeconds(0.5f);

        Manager.Instance.isAttacking = false;
        for(int i = 0; i < AttackArea.Length; i++)
        {
            AttackArea[i].SetActive(false);
        }
    }

    private void GoToKnife()
    {
        Vector2 knifePos = GetComponentsInChildren<Transform>()[2].position;
        Vector2 direction = (knifePos - (Vector2)rb.position).normalized;
        rb.MovePosition(rb.position + direction * goToKnifeSpeed * Time.fixedDeltaTime);
    }
}
