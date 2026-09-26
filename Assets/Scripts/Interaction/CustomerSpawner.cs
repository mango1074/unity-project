using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class CustomerSpawner : MonoBehaviour
{
    [Header("Customer")]
    [SerializeField] private CustomerNPC customerPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private Transform customerParent;
    [Min(0.1f)]
    [SerializeField] private float spawnInterval = 3f;

    [Header("Scene References")]
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private Transform queuePoint;
    [SerializeField] private Transform exitPoint;
    [SerializeField] private Vector2 queueDirection = Vector2.right;
    [Min(0.5f)]
    [SerializeField] private float queueSpacing = 1.25f;

    [Header("주문")]
    [Tooltip("손님이 주문할 요리를 어디에서 고를지 정합니다.")]
    [SerializeField] private CustomerOrderSource orderSource = CustomerOrderSource.UnlockedRecipes;
    [Tooltip("레시피에서 주문을 고르지 못했을 때 사용할 요리 목록입니다. 비워 두어도 됩니다.")]
    [SerializeField] private Item[] fallbackMenu;

    [Header("Queue Capacity")]
    [Tooltip("테이블이 모두 사용 중일 때 줄에서 기다릴 수 있는 최대 손님 수입니다.")]
    [Min(0)]
    [SerializeField] private int maximumWaitingCustomers = 3;

    private Coroutine spawnRoutine;

    public bool IsSpawning => spawnRoutine != null;

    private void Awake()
    {
        if (moneyManager == null)
        {
            moneyManager = FindAnyObjectByType<MoneyManager>();
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
        {
            ToggleSpawning();
        }
    }

    public void ToggleSpawning()
    {
        if (IsSpawning)
        {
            StopSpawning();
            return;
        }

        StartSpawning();
    }

    public void StartSpawning()
    {
        if (IsSpawning || customerPrefab == null || spawnPoint == null)
        {
            return;
        }

        spawnRoutine = StartCoroutine(SpawnRoutine());
    }

    public void StopSpawning()
    {
        if (!IsSpawning)
        {
            return;
        }

        StopCoroutine(spawnRoutine);
        spawnRoutine = null;
    }

    private IEnumerator SpawnRoutine()
    {
        while (true)
        {
            if (HasRoomForAnotherCustomer())
            {
                SpawnCustomer();
            }

            yield return new WaitForSeconds(spawnInterval);
        }
    }

    private bool HasRoomForAnotherCustomer()
    {
        int tableCount = 0;

        if (StoreExpansionManager.Instance != null)
        {
            tableCount = StoreExpansionManager.Instance.GetAvailableTableSlots().Length;
        }

        if (tableCount == 0)
        {
            tableCount = FindObjectsByType<TableSlot>(FindObjectsInactive.Exclude).Length;
        }

        if (tableCount <= 0)
        {
            return false;
        }

        int customerLimit = tableCount + maximumWaitingCustomers;
        int currentCustomerCount = customerParent != null
            ? customerParent.GetComponentsInChildren<CustomerNPC>(false).Length
            : FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude).Length;

        return currentCustomerCount < customerLimit;
    }

    private void SpawnCustomer()
    {
        CustomerNPC customer = Instantiate(
            customerPrefab,
            spawnPoint.position,
            Quaternion.identity,
            customerParent
        );

        customer.SetOrderMenu(orderSource, fallbackMenu);
        customer.Initialize(moneyManager, queuePoint, exitPoint, queueDirection, queueSpacing);
    }

    private void OnDisable()
    {
        StopSpawning();
    }
}
