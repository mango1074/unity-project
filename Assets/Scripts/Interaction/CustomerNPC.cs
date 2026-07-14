using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public class CustomerNPC : MonoBehaviour
{
    private enum CustomerState
    {
        MovingToTable,
        WaitingForFood,
        Eating,
        Leaving
    }

    [SerializeField] private TableSlot[] tableSlots;
    [SerializeField] private PlayerInventory playerInventory;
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

    private void Awake()
    {
        animator = GetComponent<Animator>();
    }

    private void Start()
    {
        ChooseRandomTableSlot();
    }

    private void Update()
    {
        moveDirection = Vector2.zero;

        switch (state)
        {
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

        int randomIndex = Random.Range(0, tableSlots.Length);
        targetTableSlot = tableSlots[randomIndex];
        state = CustomerState.MovingToTable;
    }

    private void MoveToTable()
    {
        if (targetTableSlot == null)
        {
            state = CustomerState.Leaving;
            return;
        }

        MoveTowards(targetTableSlot.transform.position);

        if (IsCloseTo(targetTableSlot.transform.position))
        {
            state = CustomerState.WaitingForFood;
        }
    }

    private void TryEatFood()
    {
        if (targetTableSlot == null || !targetTableSlot.HasFood())
        {
            return;
        }

        FoodData foodData = targetTableSlot.TakeFood();

        if (foodData == null)
        {
            return;
        }

        eatingRoutine = StartCoroutine(EatRoutine(foodData));
    }

    private IEnumerator EatRoutine(FoodData foodData)
    {
        state = CustomerState.Eating;
        SetIdleAnimation();

        yield return new WaitForSeconds(eatTime);

        if (playerInventory != null)
        {
            playerInventory.AddMoney(foodData.price);
        }

        state = CustomerState.Leaving;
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

    private void MoveTowards(Vector3 targetPosition)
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
            lastMoveDirection = moveDirection;
        }
    }

    private bool IsCloseTo(Vector3 targetPosition)
    {
        return Vector2.Distance(transform.position, targetPosition) <= arriveDistance;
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
        if (eatingRoutine != null)
        {
            StopCoroutine(eatingRoutine);
        }
    }
}
