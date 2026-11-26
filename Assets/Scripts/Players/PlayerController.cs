using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Animator))]
public class PlayerController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float goToKnifeSpeed = 10f;
    [SerializeField] private float stuckTimeLimit = 0.1f;  // 이 시간 이상 막혀있으면 강제 취소
    [Tooltip("발밑 물 타일 판정 기준. 비우면 플레이어의 비트리거 몸체 콜라이더를 찾습니다.")]
    [SerializeField] private Collider2D movementFootCollider;

    public Vector3 FootPosition => movementFootCollider != null && movementFootCollider.enabled
        ? movementFootCollider.bounds.center : transform.position;
    public float MovementSpeedMultiplier => WaterSlowArea.GetMultiplier(FootPosition);

    private Rigidbody2D rb;
    private Animator animator;
    private Vector2 moveInput;
    private Vector2 lastMoveDirection = Vector2.down;
    private float stuckTimer = 0f;
    private Vector2 previousPosition; // 움직임 멈춤 확인용

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        if (movementFootCollider == null)
            foreach (var body in GetComponentsInChildren<Collider2D>())
                if (!body.isTrigger && body.attachedRigidbody == rb)
                {
                    movementFootCollider = body;
                    break;
                }

        rb.gravityScale = 0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.freezeRotation = true;
    }

    private void Update()
    {
        if (Manager.Instance == null || !Manager.Instance.CanAct)
        {
            moveInput = Vector2.zero;
            UpdateAnimation();
            return;
        }
        ReadMoveInput();
        if (Manager.Instance.isAttacking) 
            return;
        UpdateAnimation();
    }

    private void FixedUpdate()
    {
        if (Manager.Instance == null || !Manager.Instance.CanAct)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        else if (Manager.Instance.isKnifeStuck)
        {
            GoToKnife();
            previousPosition = rb.position;
            return;
        }
        float currentSpeed = Manager.Instance.Stats != null ? Manager.Instance.Stats.Current.moveSpeed : moveSpeed;
        currentSpeed *= MovementSpeedMultiplier;
        rb.MovePosition(rb.position + moveInput * currentSpeed * Time.fixedDeltaTime);
        previousPosition = rb.position;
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
    }
    private void GoToKnife()
    {
        Vector2 knifePos = Manager.Instance.knifeStuck.transform.position;
        Vector2 direction = (knifePos - (Vector2)rb.position).normalized;
        rb.MovePosition(rb.position + direction * goToKnifeSpeed * Time.fixedDeltaTime);
        float movedDistance = Vector2.Distance(rb.position, previousPosition); // 이동 전후 위치 차이
        float expectedDistance = goToKnifeSpeed * Time.fixedDeltaTime; // 예상 위치 차이

        if (movedDistance < expectedDistance * 0.5f) // 기대 이동량의 50% 미만이면 막힌 것으로 판단
        {
            stuckTimer += Time.fixedDeltaTime;
            if (stuckTimer >= stuckTimeLimit) // 오래동안 멈춰(엔티티에 막혀) 있으면
            {
                // 강제로 회수
                Debug.Log("움직임이 멈춰서 강제 회수!");
                Manager.Instance.knifeStuck.GetComponent<Knife>().KnifeCollect();
                StuckTimerReset();
            }
        }
        else
        {
            StuckTimerReset(); // 정상적으로 움직이고 있으면 타이머 리셋
        }

        previousPosition = rb.position;
    }
    public void StuckTimerReset() // 칼이 새롭게 박히면 stuckTimer 초기화
    {
        stuckTimer = 0f;
    }
}
