using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(CapsuleCollider2D))]
public class CustomerNPC : MonoBehaviour
{
    private enum CustomerState
    {
        MovingToQueue,
        WaitingInQueue,
        MovingToTable,
        WaitingForFood,
        Eating,
        Leaving
    }

    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private Transform queuePoint;
    [SerializeField] private Vector2 queueDirection = Vector2.down;
    [SerializeField] private float queueSpacing = 1f;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float eatTime = 2f;
    [SerializeField] private float arriveDistance = 0.05f;
    [SerializeField] private float stuckRepathDelay = 0.4f;
    [SerializeField] private float stuckMovementThreshold = 0.01f;
    [Min(1)]
    [SerializeField] private int maximumPathFailures = 3;

    private CustomerState state;
    private TableSlot targetTableSlot;
    private Animator animator;
    private Rigidbody2D body;
    private Collider2D movementCollider;
    private Coroutine eatingRoutine;
    private Vector2 moveDirection;
    private Vector2 lastMoveDirection = Vector2.down;
    private readonly List<Vector2> movementPath = new List<Vector2>();
    private int currentPathIndex;
    private Vector2 currentDestination;
    private bool hasDestination;
    private bool updateFacingWhileMoving = true;
    private float nextPathfindingTime;
    private Vector2 lastMovementPosition;
    private float stuckDuration;
    private bool hasLastMovementPosition;
    private int consecutivePathFailures;
    private static readonly List<CustomerNPC> waitingCustomers = new List<CustomerNPC>();
    private readonly HashSet<TableSlot> unreachableTableSlots = new HashSet<TableSlot>();

    private void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        movementCollider = GetComponent<Collider2D>();
        lastMovementPosition = body.position;
        hasLastMovementPosition = true;
        IgnorePhysicalCollisionWithCharacters();
    }

    private void Start()
    {
        if (moneyManager == null)
        {
            moneyManager = FindAnyObjectByType<MoneyManager>();
        }

        if (StoreExpansionManager.Instance != null)
        {
            StoreExpansionManager.Instance.StateChanged += HandleStoreLayoutChanged;
        }

        ChooseRandomTableSlot();
    }

    public void Initialize(
        MoneyManager targetMoneyManager,
        Transform waitingPoint,
        Transform leavePoint,
        Vector2 waitingDirection,
        float waitingSpacing
    )
    {
        moneyManager = targetMoneyManager;
        queuePoint = waitingPoint;
        exitPoint = leavePoint;
        queueDirection = waitingDirection;
        queueSpacing = Mathf.Max(0.5f, waitingSpacing);
    }

    private void Update()
    {
        switch (state)
        {
            case CustomerState.MovingToQueue:
                MoveToQueue();
                break;
            case CustomerState.WaitingInQueue:
                WaitInQueue();
                break;
            case CustomerState.MovingToTable:
                MoveToTable();
                break;
            case CustomerState.WaitingForFood:
                TryEatFood();
                break;
            case CustomerState.Leaving:
                MoveToExit();
                break;
        }

        UpdateAnimation();
    }

    private void FixedUpdate()
    {
        FollowMovementPath();
    }

    private void ChooseRandomTableSlot()
    {
        TableSlot[] tableSlots = GetAvailableTableSlots();

        if (tableSlots == null || tableSlots.Length == 0)
        {
            MoveToQueueOrLeave();
            return;
        }

        if (!TryChooseAvailableTableSlot())
        {
            MoveToQueueOrLeave();
        }
    }

    private bool TryChooseAvailableTableSlot()
    {
        TableSlot[] tableSlots = GetAvailableTableSlots();

        if (tableSlots == null || tableSlots.Length == 0)
        {
            return false;
        }

        int startIndex = Random.Range(0, tableSlots.Length);

        for (int i = 0; i < tableSlots.Length; i++)
        {
            int index = (startIndex + i) % tableSlots.Length;
            TableSlot tableSlot = tableSlots[index];

            if (
                tableSlot == null
                || unreachableTableSlots.Contains(tableSlot)
                || tableSlot.IsReserved
                || !CanReachTableSlot(tableSlot)
                || !tableSlot.TryReserve(this)
            )
            {
                continue;
            }

            targetTableSlot = tableSlot;
            StopMoving();
            state = CustomerState.MovingToTable;
            return true;
        }

        return false;
    }

    private bool CanReachTableSlot(TableSlot tableSlot)
    {
        Vector2 startPosition = body != null
            ? body.position
            : (Vector2)transform.position;

        return CustomerGridPathfinder2D.TryFindPath(
            startPosition,
            tableSlot.SeatPosition,
            out _
        );
    }

    private TableSlot[] GetAvailableTableSlots()
    {
        if (StoreExpansionManager.Instance != null)
        {
            TableSlot[] managedTables = StoreExpansionManager.Instance.GetAvailableTableSlots();

            if (managedTables.Length > 0)
            {
                return managedTables;
            }
        }

        return FindObjectsByType<TableSlot>(FindObjectsInactive.Exclude);
    }

    private void MoveToQueueOrLeave()
    {
        if (queuePoint == null)
        {
            state = CustomerState.Leaving;
            return;
        }

        JoinQueue();
        state = CustomerState.MovingToQueue;
    }

    private void MoveToQueue()
    {
        if (queuePoint == null)
        {
            state = CustomerState.Leaving;
            return;
        }

        MoveTowards(GetQueuePosition(), false);
        FaceQueueFront();

        if (IsCloseTo(GetQueuePosition()))
        {
            StopMoving();
            state = CustomerState.WaitingInQueue;
        }
    }

    private void WaitInQueue()
    {
        MoveTowards(GetQueuePosition(), false);
        FaceQueueFront();

        if (IsFirstInQueue() && TryChooseAvailableTableSlot())
        {
            LeaveQueue();
        }
    }

    private void JoinQueue()
    {
        if (waitingCustomers.Contains(this))
        {
            return;
        }

        waitingCustomers.Add(this);
    }

    private void LeaveQueue()
    {
        waitingCustomers.Remove(this);
    }

    private bool IsFirstInQueue()
    {
        return waitingCustomers.Count > 0 && waitingCustomers[0] == this;
    }

    private Vector3 GetQueuePosition()
    {
        if (queuePoint == null)
        {
            return transform.position;
        }

        int queueIndex = waitingCustomers.IndexOf(this);

        if (queueIndex < 0)
        {
            queueIndex = 0;
        }

        Vector2 safeQueueDirection = queueDirection == Vector2.zero ? Vector2.down : queueDirection.normalized;
        Vector3 queueOffset = safeQueueDirection * queueSpacing * queueIndex;

        return queuePoint.position + queueOffset;
    }

    private void StartLeaving()
    {
        LeaveQueue();
        StopMoving();

        if (targetTableSlot != null)
        {
            targetTableSlot.Release(this);
            targetTableSlot = null;
        }

        state = CustomerState.Leaving;
    }

    private void MoveToTable()
    {
        if (targetTableSlot == null)
        {
            state = CustomerState.Leaving;
            return;
        }

        MoveTowards(targetTableSlot.SeatPosition);

        if (IsCloseTo(targetTableSlot.SeatPosition))
        {
            StopMoving();
            FaceTable();
            state = CustomerState.WaitingForFood;
        }
    }

    private void TryEatFood()
    {
        if (targetTableSlot == null || !targetTableSlot.HasItem())
        {
            return;
        }

        Item item = targetTableSlot.CurrentItem;

        if (item == null)
        {
            return;
        }

        eatingRoutine = StartCoroutine(EatRoutine());
    }

    private IEnumerator EatRoutine()
    {
        state = CustomerState.Eating;
        SetIdleAnimation();

        yield return new WaitForSeconds(eatTime);

        DishGrade eatenGrade = DishGrade.None;
        int eatenPriceAdjustment = 0;
        Item eatenItem = targetTableSlot != null
            ? targetTableSlot.TakeItem(out eatenGrade, out eatenPriceAdjustment)
            : null;

        if (moneyManager != null && eatenItem != null)
        {
            moneyManager.AddMoney(DishGradeUtility.CalculatePrice(eatenItem, eatenGrade, eatenPriceAdjustment));
        }

        // 식사 완료 시 서빙된 요리의 품질을 가게 평점에 반영
        if (StoreRatingManager.Instance != null && eatenItem != null)
        {
            // 같은 Item 에셋이라도 이번에 만든 요리의 등급은 다를 수 있습니다.
            DishQuality servedQuality = eatenGrade != DishGrade.None
                ? (DishQuality)Mathf.Clamp((int)eatenGrade, 1, 5)
                : eatenItem.quality;
            StoreRatingManager.Instance.AddDishRating(servedQuality);
        }

        StartLeaving();
        eatingRoutine = null;
    }

    private void MoveToExit()
    {
        if (exitPoint == null)
        {
            Destroy(gameObject);
            return;
        }

        MoveTowards(exitPoint.position);

        if (IsCloseTo(exitPoint.position))
        {
            Destroy(gameObject);
        }
    }

    private void MoveTowards(Vector3 targetPosition, bool updateLastMoveDirection = true)
    {
        Vector2 target = targetPosition;
        bool destinationChanged =
            !hasDestination
            || Vector2.Distance(currentDestination, target) > 0.1f;

        currentDestination = target;
        hasDestination = true;
        updateFacingWhileMoving = updateLastMoveDirection;

        if (
            destinationChanged
            || (currentPathIndex >= movementPath.Count && Time.time >= nextPathfindingTime)
        )
        {
            RebuildMovementPath();
        }
    }

    private void RebuildMovementPath()
    {
        movementPath.Clear();
        currentPathIndex = 0;
        nextPathfindingTime = Time.time + 0.5f;

        Vector2 startPosition = body != null
            ? body.position
            : (Vector2)transform.position;

        if (
            CustomerGridPathfinder2D.TryFindPath(
                startPosition,
                currentDestination,
                out List<Vector2> newPath
            )
        )
        {
            movementPath.AddRange(newPath);
            consecutivePathFailures = 0;
            return;
        }

        consecutivePathFailures++;

        if (consecutivePathFailures >= maximumPathFailures)
        {
            HandleUnreachableDestination();
        }
    }

    private void HandleUnreachableDestination()
    {
        if (state == CustomerState.MovingToTable)
        {
            if (targetTableSlot != null)
            {
                unreachableTableSlots.Add(targetTableSlot);
                targetTableSlot.Release(this);
                targetTableSlot = null;
            }

            StopMoving();
            MoveToQueueOrLeave();
            return;
        }

        if (state == CustomerState.MovingToQueue || state == CustomerState.WaitingInQueue)
        {
            LeaveQueue();
            StopMoving();
            state = CustomerState.Leaving;
            return;
        }

        if (state == CustomerState.Leaving)
        {
            Destroy(gameObject);
        }
    }

    private void FollowMovementPath()
    {
        if (body == null || currentPathIndex >= movementPath.Count)
        {
            moveDirection = Vector2.zero;
            return;
        }

        Vector2 currentPosition = body.position;

        if (TryRecoverFromStuck(currentPosition))
        {
            return;
        }

        Vector2 waypoint = movementPath[currentPathIndex];

        while (
            currentPathIndex < movementPath.Count
            && Vector2.Distance(currentPosition, waypoint) <= arriveDistance
        )
        {
            currentPathIndex++;

            if (currentPathIndex >= movementPath.Count)
            {
                moveDirection = Vector2.zero;
                body.linearVelocity = Vector2.zero;
                return;
            }

            waypoint = movementPath[currentPathIndex];
        }

        Vector2 nextPosition = Vector2.MoveTowards(
            currentPosition,
            waypoint,
            moveSpeed * Time.fixedDeltaTime
        );
        Vector2 movement = nextPosition - currentPosition;
        body.MovePosition(nextPosition);
        moveDirection = movement == Vector2.zero ? Vector2.zero : movement.normalized;

        if (updateFacingWhileMoving && moveDirection != Vector2.zero)
        {
            lastMoveDirection = moveDirection;
        }
    }

    private bool TryRecoverFromStuck(Vector2 currentPosition)
    {
        if (!hasLastMovementPosition)
        {
            lastMovementPosition = currentPosition;
            hasLastMovementPosition = true;
            return false;
        }

        float movedDistance = Vector2.Distance(currentPosition, lastMovementPosition);
        lastMovementPosition = currentPosition;

        if (movedDistance <= stuckMovementThreshold)
        {
            stuckDuration += Time.fixedDeltaTime;
        }
        else
        {
            stuckDuration = 0f;
        }

        if (stuckDuration < stuckRepathDelay || Time.time < nextPathfindingTime)
        {
            return false;
        }

        stuckDuration = 0f;
        RebuildMovementPath();
        return true;
    }

    private void StopMoving()
    {
        movementPath.Clear();
        currentPathIndex = 0;
        hasDestination = false;
        moveDirection = Vector2.zero;
        stuckDuration = 0f;
        hasLastMovementPosition = false;
        consecutivePathFailures = 0;

        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
        }
    }

    private bool IsCloseTo(Vector3 targetPosition)
    {
        Vector2 currentPosition = body != null
            ? body.position
            : (Vector2)transform.position;
        return Vector2.Distance(currentPosition, targetPosition) <= arriveDistance;
    }

    private void IgnorePhysicalCollisionWithCharacters()
    {
        if (movementCollider == null)
        {
            return;
        }

        foreach (
            CustomerNPC otherCustomer in FindObjectsByType<CustomerNPC>(
                FindObjectsInactive.Exclude
            )
        )
        {
            if (otherCustomer == this)
            {
                continue;
            }

            Collider2D otherCollider = otherCustomer.GetComponent<Collider2D>();

            if (otherCollider != null)
            {
                Physics2D.IgnoreCollision(movementCollider, otherCollider, true);
            }
        }

        PlayerController player = FindAnyObjectByType<PlayerController>();

        if (player == null)
        {
            return;
        }

        foreach (Collider2D playerCollider in player.GetComponentsInChildren<Collider2D>())
        {
            Physics2D.IgnoreCollision(movementCollider, playerCollider, true);
        }
    }

    private void HandleStoreLayoutChanged()
    {
        movementPath.Clear();
        currentPathIndex = 0;
        nextPathfindingTime = 0f;
        consecutivePathFailures = 0;
        unreachableTableSlots.Clear();
    }

    private void FaceTable()
    {
        if (targetTableSlot == null)
        {
            return;
        }

        Vector2 tableDirection = targetTableSlot.transform.position - targetTableSlot.SeatPosition;

        if (tableDirection == Vector2.zero)
        {
            return;
        }

        lastMoveDirection = tableDirection.normalized;
        SetIdleAnimation();
    }

    private void FaceQueueFront()
    {
        Vector2 safeQueueDirection = queueDirection == Vector2.zero ? Vector2.down : queueDirection.normalized;
        lastMoveDirection = -safeQueueDirection;
    }

    private void UpdateAnimation()
    {
        animator.SetFloat("MoveX", moveDirection.x);
        animator.SetFloat("MoveY", moveDirection.y);
        animator.SetFloat("LastMoveX", lastMoveDirection.x);
        animator.SetFloat("LastMoveY", lastMoveDirection.y);
        animator.SetBool("IsMoving", moveDirection != Vector2.zero);
    }

    private void SetIdleAnimation()
    {
        moveDirection = Vector2.zero;
        UpdateAnimation();
    }

    private void OnDisable()
    {
        LeaveQueue();
        StopMoving();

        if (StoreExpansionManager.Instance != null)
        {
            StoreExpansionManager.Instance.StateChanged -= HandleStoreLayoutChanged;
        }

        if (targetTableSlot != null)
        {
            targetTableSlot.Release(this);
        }

        if (eatingRoutine != null)
        {
            StopCoroutine(eatingRoutine);
        }
    }
}
