using System.Collections;
using System.Collections.Generic;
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
            var store = StoreManager.Instance;
            if (store?.UsesDailyMenu == true)
            {
                var manager = Manager.Instance;
                if (Time.timeScale > 0f && manager != null && manager.CanAct && store.IsPlayerInServiceArea)
                    store.ToggleOrderIntake();
            }
            else ToggleSpawning();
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
        // Let the store-open listeners initialize the daily report before accepting the first guest.
        if (StoreManager.Instance?.UsesDailyMenu == true) yield return null;

        while (true)
        {
            while (GameSaveManager.BlocksGameplayInput) yield return null;
            TryAdmitCustomer();
            // 첫 주문이 결제된 시점부터 다음 손님까지의 간격을 잰다.
            while (FirstDayTutorial.FirstGuest && StoreManager.Instance.FirstDinnerOrders > 0)
                yield return null;
            yield return new WaitForSeconds(GetVisitInterval());
        }
    }

    private float GetVisitInterval()
    {
        if (StoreManager.Instance?.UsesDailyMenu != true || TimeManager.Instance == null) return spawnInterval;
        if (FirstDayTutorial.FirstGuest) return 1f;
        if (FirstDayTutorial.FirstService) return Random.Range(12f, 18f);
        float rating = DailyReportManager.Instance?.PreviousServiceRating ?? 5f;
        Vector2 seconds = StoreTraffic.VisitRange(TimeManager.Instance.CurrentHour, rating);
        return Random.Range(seconds.x, seconds.y);
    }

    private bool HasRoomForAnotherCustomer()
    {
        int tableCount = 0;

        if (StoreExpansionManager.Instance != null)
        {
            var store = StoreExpansionManager.Instance;
            var slots = store.GetAvailableTableSlots();
            if (slots.Length > 0)
            {
                foreach (var seat in slots)
                    if (store.PlacementMode?.IsSeatOpenForService(seat) != false) tableCount++;
                if (tableCount == 0) return false;
            }
        }

        if (tableCount == 0)
        {
            foreach (var seat in FindObjectsByType<TableSlot>(FindObjectsInactive.Exclude))
                if (!seat.IsServingCounter) tableCount++;
        }

        if (tableCount <= 0)
        {
            return false;
        }

        int waitingLimit = TavernUiTheme.IsMainScene(gameObject.scene.path)
            ? Mathf.Min(maximumWaitingCustomers, Mathf.Max(1, (tableCount + 1) / 2))
            : maximumWaitingCustomers;
        int customerLimit = tableCount + waitingLimit;
        int currentCustomerCount = customerParent != null
            ? customerParent.GetComponentsInChildren<CustomerNPC>(false).Length
            : FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude).Length;

        return currentCustomerCount < customerLimit;
    }

    internal Vector2 PlacementOrigin => queuePoint != null ? queuePoint.position :
        spawnPoint != null ? spawnPoint.position : transform.position;

    internal bool TryFindQueuePathsForPlacement(List<List<Vector2>> routes, out Vector2? problem)
    {
        problem = exitPoint != null ? (Vector2?)exitPoint.position : PlacementOrigin;
        if (spawnPoint == null || exitPoint == null ||
            !CustomerGridPathfinder2D.TryFindPath(spawnPoint.position, exitPoint.position, out var exitPath))
            return false;
        if (queuePoint == null)
        {
            routes?.Add(exitPath);
            problem = null;
            return true;
        }

        var direction = queueDirection == Vector2.zero ? Vector2.down : queueDirection.normalized;
        Vector2 previous = queuePoint.position;
        for (int i = 0; i < maximumWaitingCustomers; i++)
        {
            Vector2 position = (Vector2)queuePoint.position + direction * (i * Mathf.Max(0.5f, queueSpacing));
            if (!CustomerGridPathfinder2D.TryFindPath(spawnPoint.position, position, out var arrival) ||
                !CustomerGridPathfinder2D.TryFindPath(position, exitPoint.position, out _) ||
                !CustomerGridPathfinder2D.TryFindPath(position, previous, out _))
            {
                problem = position;
                return false;
            }
            routes?.Add(arrival);
            previous = position;
        }
        problem = null;
        return true;
    }

    internal bool CanReachSeatForPlacement(Vector2 seat, List<List<Vector2>> routes = null)
    {
        if (spawnPoint == null || exitPoint == null ||
            !CustomerGridPathfinder2D.TryFindPath(spawnPoint.position, seat, out var arrival) ||
            (queuePoint != null && !CustomerGridPathfinder2D.TryFindPath(queuePoint.position, seat, out _)) ||
            !CustomerGridPathfinder2D.TryFindPath(seat, exitPoint.position, out var departure))
            return false;
        routes?.Add(arrival);
        routes?.Add(departure);
        return true;
    }

    private void TryAdmitCustomer()
    {
        var store = StoreManager.Instance;
        if (store?.UsesDailyMenu != true)
        {
            if (HasRoomForAnotherCustomer()) SpawnCustomer(store, null, default);
            return;
        }
        if (!store.IsTakingOrders) return;

        if (FirstDayTutorial.FirstService)
        {
            int reserved = store.FirstDinnerOrders;
            if ((FirstDayTutorial.FirstGuest && reserved > 0) ||
                DailyReportManager.Instance.LifetimeSales + reserved >= 3) return;
        }
        var period = StoreTraffic.PeriodAt(TimeManager.Instance != null ? TimeManager.Instance.CurrentHour : 0);
        var recipe = store.PickDailyMenuRecipe(out bool soldOut);
        if (recipe == null)
        {
            if (soldOut) DailyReportManager.Instance?.RecordDeclinedVisit(period, soldOut: true);
            return;
        }
        if (!HasRoomForAnotherCustomer())
        {
            DailyReportManager.Instance?.RecordDeclinedVisit(period, soldOut: false);
            return;
        }
        SpawnCustomer(store, recipe, period);
    }

    private void SpawnCustomer(StoreManager store, CookingRecipe dailyRecipe, StoreTrafficPeriod period)
    {
        CustomerNPC customer = Instantiate(
            customerPrefab,
            spawnPoint.position,
            Quaternion.identity,
            customerParent
        );

        if (dailyRecipe != null)
        {
            customer.SetDailyMenuRecipe(dailyRecipe, store);
            customer.SetArrivalPeriod(period);
            DailyReportManager.Instance?.RecordArrival(period);
        }
        else
            customer.SetOrderMenu(orderSource, fallbackMenu);
        customer.VisitSpawner = this;
        customer.Initialize(moneyManager, queuePoint, exitPoint, queueDirection, queueSpacing);
    }

    internal bool RestoreCustomer(StoreManager store, CookingRecipe recipe, SavedGuest guest, TableSlot seat)
    {
        if (customerPrefab == null) return false;
        var customer = Instantiate(customerPrefab, guest.position, Quaternion.identity, customerParent);
        customer.VisitSpawner = this;
        customer.Initialize(moneyManager, queuePoint, exitPoint, queueDirection, queueSpacing);
        customer.SetDailyMenuRecipe(recipe, store);
        customer.RestoreVisit(guest, seat);
        return true;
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
