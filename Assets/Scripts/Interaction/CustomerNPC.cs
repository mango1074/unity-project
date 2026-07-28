using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Animator))]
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

    [SerializeField] private TableSlot[] tableSlots;
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private Transform queuePoint;
    [SerializeField] private Vector2 queueDirection = Vector2.down;
    [SerializeField] private float queueSpacing = 1f;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float eatTime = 2f;
    [SerializeField] private float arriveDistance = 0.05f;

    private CustomerState state;
    private TableSlot targetTableSlot;
    private Animator animator;
    private Coroutine eatingRoutine;
    private Vector2 moveDirection;
    private Vector2 lastMoveDirection = Vector2.down;
    private static readonly List<CustomerNPC> waitingCustomers = new List<CustomerNPC>();

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void Start()
    {
        ChooseRandomTableSlot();
    }

    public void Initialize(
        TableSlot[] availableTableSlots,
        PlayerInventory inventory,
        Transform waitingPoint,
        Transform leavePoint
    )
    {
        tableSlots = availableTableSlots;
        playerInventory = inventory;
        queuePoint = waitingPoint;
        exitPoint = leavePoint;
    }

    private void Update()
    {
        moveDirection = Vector2.zero;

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

    private void ChooseRandomTableSlot()
    {
        if (tableSlots == null || tableSlots.Length == 0)
        {
            tableSlots = FindObjectsOfType<TableSlot>();
        }

        if (tableSlots == null || tableSlots.Length == 0)
        {
            enabled = false;
            return;
        }

        if (!TryChooseAvailableTableSlot())
        {
            MoveToQueueOrLeave();
        }
    }

    private bool TryChooseAvailableTableSlot()
    {
        if (tableSlots == null || tableSlots.Length == 0)
        {
            return false;
        }

        int startIndex = Random.Range(0, tableSlots.Length);

        for (int i = 0; i < tableSlots.Length; i++)
        {
            int index = (startIndex + i) % tableSlots.Length;
            TableSlot tableSlot = tableSlots[index];

            if (tableSlot == null || !tableSlot.TryReserve(this))
            {
                continue;
            }

            targetTableSlot = tableSlot;
            state = CustomerState.MovingToTable;
            return true;
        }

        return false;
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

        Item eatenItem = targetTableSlot != null ? targetTableSlot.TakeItem() : null;

        if (playerInventory != null && eatenItem != null)
        {
            playerInventory.AddMoney(eatenItem.price);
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
        Vector3 currentPosition = transform.position;
        Vector3 nextPosition = Vector3.MoveTowards(
            currentPosition,
            targetPosition,
            moveSpeed * Time.deltaTime
        );

        transform.position = nextPosition;
        moveDirection = nextPosition - currentPosition;

        if (moveDirection != Vector2.zero)
        {
            moveDirection = moveDirection.normalized;

            if (updateLastMoveDirection)
            {
                lastMoveDirection = moveDirection;
            }
        }
    }

    private bool IsCloseTo(Vector3 targetPosition)
    {
        return Vector2.Distance(transform.position, targetPosition) <= arriveDistance;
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
