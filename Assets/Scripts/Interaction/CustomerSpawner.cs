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

    [Header("영업 시간")]
    [Tooltip("체크하면 가게 영업 시간에만 손님이 들어옵니다. 끄면 예전처럼 P키로만 여닫습니다.")]
    [SerializeField] private bool followStoreHours = true;

    [Header("주문")]
    [Tooltip("손님이 주문할 요리를 어디에서 고를지 정합니다.")]
    [SerializeField] private CustomerOrderSource orderSource = CustomerOrderSource.UnlockedRecipes;
    [Tooltip("레시피에서 주문을 고르지 못했을 때 사용할 요리 목록입니다. 비워 두어도 됩니다.")]
    [SerializeField] private Item[] fallbackMenu;
    [Tooltip("체크하면 화면 왼쪽 위에 기다리는 손님들의 주문 목록을 띄웁니다. 씬에 없으면 자동으로 만듭니다.")]
    [SerializeField] private bool showOrderList = true;

    [Header("Queue Capacity")]
    [Tooltip("테이블이 모두 사용 중일 때 줄에서 기다릴 수 있는 최대 손님 수입니다.")]
    [Min(0)]
    [SerializeField] private int maximumWaitingCustomers = 3;

    private Coroutine spawnRoutine;
    private StoreManager storeManager;
    private bool subscribedToStoreHours;

    public bool IsSpawning => spawnRoutine != null;

    private void Awake()
    {
        if (moneyManager == null)
        {
            moneyManager = FindAnyObjectByType<MoneyManager>();
        }
    }

    private void Start()
    {
        if (showOrderList)
        {
            CustomerOrderListHUD.EnsureExists();
        }

        TrySubscribeToStoreHours();
    }

    private void OnEnable()
    {
        // 비활성화된 사이에 개장/마감이 바뀌었을 수 있으므로 현재 상태로 다시 맞춥니다.
        if (subscribedToStoreHours && storeManager != null)
        {
            ApplyStoreOpenState(storeManager.IsStoreOpen);
        }
    }

    private void Update()
    {
        if (GameSaveManager.BlocksGameplayInput) return;
        // 디버그용 수동 토글입니다. 영업 시간 연동을 켜 두면 다음 개장/마감 때 다시 동기화됩니다.
        if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
        {
            ToggleSpawning();
        }
    }

    private void TrySubscribeToStoreHours()
    {
        if (!followStoreHours || subscribedToStoreHours)
        {
            return;
        }

        storeManager = StoreManager.Instance;

        if (storeManager == null)
        {
            Debug.LogWarning(
                "[CustomerSpawner] StoreManager를 찾지 못해 영업 시간 연동을 건너뜁니다. "
                + "P키로 손님 스폰을 직접 켜고 끄세요.",
                this
            );
            return;
        }

        storeManager.OnStoreOpenStateChanged += ApplyStoreOpenState;
        subscribedToStoreHours = true;

        // StoreManager가 먼저 Start되어 개장 이벤트를 놓쳤을 수도 있으므로
        // 현재 영업 상태를 직접 한 번 반영합니다.
        ApplyStoreOpenState(storeManager.IsStoreOpen);
    }

    /// 개장하면 손님을 받고, 마감하면 새 손님을 막습니다.
    /// 이미 자리를 잡은 손님은 식사와 계산을 마치고 나가고,
    /// 아직 줄에서 기다리던 손님은 바로 돌려보냅니다.
    private void ApplyStoreOpenState(bool isOpen)
    {
        if (isOpen)
        {
            StartSpawning();
            return;
        }

        StopSpawning();
        CustomerNPC.SendQueuedCustomersHome();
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
        if (IsSpawning || customerPrefab == null || spawnPoint == null || !isActiveAndEnabled)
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
            while (GameSaveManager.BlocksGameplayInput) yield return null;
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

    private void OnDestroy()
    {
        if (subscribedToStoreHours && storeManager != null)
        {
            storeManager.OnStoreOpenStateChanged -= ApplyStoreOpenState;
        }

        subscribedToStoreHours = false;
    }
}
