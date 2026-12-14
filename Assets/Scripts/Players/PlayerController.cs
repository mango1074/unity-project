using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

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
    // 연출은 물리 갱신 좌표(bounds)가 아니라 보간되어 그려지는 Transform을 따른다.
    public Vector3 VisualFootPosition => movementFootCollider != null && movementFootCollider.enabled
        ? movementFootCollider.transform.TransformPoint(movementFootCollider.offset) : transform.position;
    public float MovementSpeedMultiplier => WaterSlowArea.GetMultiplier(FootPosition) *
        (playerAttack != null ? playerAttack.ChargeMovementMultiplier : 1f);

    private const float WallClearance = 0.01f;
    private readonly List<RaycastHit2D> movementHits = new List<RaycastHit2D>(8);
    private Rigidbody2D rb;
    private Animator animator;
    private PlayerAttack playerAttack;
    private Vector2 moveInput;
    internal bool HasMoveInput => moveInput != Vector2.zero;
    private Vector2 lastMoveDirection = Vector2.down;
    private float stuckTimer = 0f;
    private Vector2 previousPosition; // 움직임 멈춤 확인용

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        playerAttack = GetComponentInChildren<PlayerAttack>(true);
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
        // 공격 쿨타임에도 이동은 가능하다. 공격 방향(AttackX/Y)과 별개로
        // 이동 정보를 갱신해야 공격 모션이 끝났을 때 이전 걷기 상태가 남지 않는다.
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
        var floor = StoreExpansionManager.Instance?.ActiveLayout?.PlacementFloor;
        if (floor != null && floor.HasTile(floor.WorldToCell(transform.position)))
            currentSpeed += EquipmentManager.CurrentUtility.restaurantSpeed;
        currentSpeed *= MovementSpeedMultiplier;
        MoveWithCollisions(moveInput * currentSpeed * Time.fixedDeltaTime);
        previousPosition = rb.position;
    }

    private void MoveWithCollisions(Vector2 displacement)
    {
        if (displacement == Vector2.zero || movementFootCollider == null || !movementFootCollider.enabled)
        {
            rb.MovePosition(rb.position + displacement);
            return;
        }

        var filter = new ContactFilter2D { useTriggers = false };
        int layerMask = Physics2D.GetLayerCollisionMask(movementFootCollider.gameObject.layer);
        filter.SetLayerMask(layerMask);
        Vector2 movement = SweepMovement(displacement, filter, out Vector2 wallNormal);
        if (wallNormal != Vector2.zero)
        {
            Vector2 remainder = displacement - movement;
            Vector2 slide = remainder - wallNormal * Mathf.Min(0f, Vector2.Dot(remainder, wallNormal));
            // Check the combined step from the same start so sliding cannot cut through a corner.
            movement = SweepMovement(movement + slide, filter, out _);
        }

        rb.MovePosition(rb.position + movement);
    }

    private Vector2 SweepMovement(Vector2 displacement, ContactFilter2D filter, out Vector2 wallNormal)
    {
        wallNormal = Vector2.zero;
        float distance = displacement.magnitude;
        if (distance <= Mathf.Epsilon) return Vector2.zero;

        Vector2 direction = displacement / distance;
        float allowedDistance = distance;
        movementFootCollider.Cast(direction, filter, movementHits, distance + WallClearance);
        foreach (var hit in movementHits)
        {
            if (hit.collider == null || Physics2D.GetIgnoreCollision(movementFootCollider, hit.collider)) continue;

            Vector2 normal = hit.normal;
            if (hit.distance <= 0f)
            {
                // A cast starting inside a shape reports a synthetic normal. Allow moving out of contact.
                var separation = movementFootCollider.Distance(hit.collider);
                if (separation.isValid) normal = -separation.normal;
            }
            if (Vector2.Dot(direction, normal) >= -0.0001f) continue;

            float safeDistance = Mathf.Max(0f, hit.distance - WallClearance);
            if (safeDistance >= allowedDistance) continue;
            allowedDistance = safeDistance;
            wallNormal = normal;
        }

        return direction * allowedDistance;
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
        MoveWithCollisions(direction * goToKnifeSpeed * Time.fixedDeltaTime);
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
