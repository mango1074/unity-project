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

    [Header("주문")]
    [Tooltip("손님이 주문할 요리를 어디에서 고를지 정합니다.")]
    [SerializeField] private CustomerOrderSource orderSource = CustomerOrderSource.UnlockedRecipes;
    [Tooltip("레시피에서 주문을 고르지 못했을 때 사용할 요리 목록입니다. 비워 두어도 됩니다.")]
    [SerializeField] private Item[] fallbackMenu;
    [Tooltip("비워 두면 실행할 때 말풍선을 자동으로 만듭니다.")]
    [SerializeField] private CustomerOrderBubble orderBubble;
    [Tooltip("손님이 무엇을 주문했는지 Console에 남깁니다.")]
    [SerializeField] private bool logOrders;

    [Header("인내심")]
    [Tooltip("자리에 앉아 주문한 뒤 기다려 주는 시간(초)입니다. 이 시간이 지나면 그냥 떠납니다.")]
    [Min(1f)]
    [SerializeField] private float patienceDuration = 45f;
    [Tooltip("레시피 공정이 1단계 늘어날 때마다 더 기다려 주는 시간(초)입니다. "
        + "공정이 1개인 요리는 기본 시간 그대로이고, 2개면 이만큼, 4개면 세 배만큼 늘어납니다.")]
    [Min(0f)]
    [SerializeField] private float extraPatiencePerStep = 15f;
    [Tooltip("비워 두면 실행할 때 인내심 막대를 자동으로 만듭니다.")]
    [SerializeField] private CustomerPatienceBar patienceBar;

    [Header("서빙 보상")]
    [Tooltip("주문하자마자 받았을 때의 지불 배율입니다. 1보다 크면 팁입니다.")]
    [Min(0f)]
    [SerializeField] private float fastServeMultiplier = 1.25f;
    [Tooltip("인내심이 거의 다 됐을 때의 지불 배율입니다.")]
    [Min(0f)]
    [SerializeField] private float lateServeMultiplier = 0.7f;

    private CustomerState state;
    private CustomerOrder order;
    private CookingRecipe dailyMenuRecipe;
    private StoreTrafficPeriod? arrivalPeriod;
    private StoreTrafficPeriod? orderRushPeriod, servedRushPeriod;
    private float patienceRemaining;
    private float orderPatienceDuration;
    private float servedWaitRatio;
    private TableSlot targetTableSlot;
    private Animator animator;
    private Rigidbody2D body;
    private Collider2D movementCollider;
    private Coroutine eatingRoutine;
    private float mealEndsAt;
    private bool restoredVisit;
    internal TableSlot VisitSeat => targetTableSlot;
    internal CustomerSpawner VisitSpawner { get; set; }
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
    private int stalledRepaths;
    private Vector2 lastStalledPosition;
    private static readonly List<CustomerNPC> waitingCustomers = new List<CustomerNPC>();
    private static readonly List<CustomerNPC> orderingCustomers = new List<CustomerNPC>();
    private static bool warnedAboutMissingOrderIcon;
    private readonly HashSet<TableSlot> unreachableTableSlots = new HashSet<TableSlot>();

    /// 자리에 앉아 음식을 기다리는 손님들입니다. 먼저 주문한 손님이 앞에 있습니다.
    /// 화면 왼쪽 위 주문 목록(CustomerOrderListHUD)이 읽어 갑니다.
    public static IReadOnlyList<CustomerNPC> OrderingCustomers => orderingCustomers;
    internal static int WaitingCustomerCount => waitingCustomers.Count;

    /// 주문과 다른 음식을 마지막으로 받은 시각입니다. 아직 없으면 음수입니다.
    public float LastRejectTime { get; private set; } = -1f;

    public CustomerOrder CurrentOrder => order;
    internal TableSlot OrderTable => state == CustomerState.WaitingForFood ? targetTableSlot : null;
    internal int OrderSecondsRemaining => Mathf.CeilToInt(Mathf.Max(0f, patienceRemaining));
    public bool HasOrder => order != null;
    public Item RequestedItem => order != null ? order.RequestedItem : null;

    /// 남은 인내심입니다. 1이면 가득, 0이면 곧 떠납니다.
    public float PatienceRatio => order == null || orderPatienceDuration <= 0f
        ? 1f
        : Mathf.Clamp01(patienceRemaining / orderPatienceDuration);

    private void Awake()
    {
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        movementCollider = GetComponent<Collider2D>();
        lastMovementPosition = body.position;
        hasLastMovementPosition = true;

        if (orderBubble == null)
        {
            orderBubble = GetComponent<CustomerOrderBubble>();
        }

        if (orderBubble == null)
        {
            orderBubble = gameObject.AddComponent<CustomerOrderBubble>();
        }

        if (patienceBar == null)
        {
            patienceBar = GetComponent<CustomerPatienceBar>();
        }

        if (patienceBar == null)
        {
            patienceBar = gameObject.AddComponent<CustomerPatienceBar>();
        }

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

        if (!restoredVisit) ChooseRandomTableSlot();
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

    private StoreManager menuOrderStore;

    internal void SetDailyMenuRecipe(CookingRecipe recipe, StoreManager store)
    {
        dailyMenuRecipe = recipe;
        menuOrderStore = store;
        store.ReserveMenuOrder(recipe);
    }

    internal SavedGuest CaptureVisit()
    {
        if (!isActiveAndEnabled || menuOrderStore == null || dailyMenuRecipe == null || state == CustomerState.Leaving) return null;
        int sequence = state == CustomerState.WaitingForFood ? orderingCustomers.IndexOf(this) : waitingCustomers.IndexOf(this);
        return new SavedGuest
        {
            recipeId = dailyMenuRecipe.RecipeId,
            phase = (SavedGuestPhase)state,
            position = body.position,
            sequence = Mathf.Max(0, sequence),
            appearance = GetComponent<CustomerAppearanceRandomizer>()?.AppearanceIndex ?? -1,
            patience = Mathf.Max(0, patienceRemaining),
            totalPatience = orderPatienceDuration,
            orderAge = order == null ? 0f : Mathf.Max(0f, Time.time - order.OrderedTime),
            mealRemaining = state == CustomerState.Eating ? Mathf.Max(0f, mealEndsAt - Time.time) : 0f,
            servedWaitRatio = servedWaitRatio,
            arrival = (int?)arrivalPeriod ?? -1, startRush = (int?)orderRushPeriod ?? -1, servedRush = (int?)servedRushPeriod ?? -1
        };
    }

    internal void RestoreVisit(SavedGuest guest, TableSlot seat)
    {
        restoredVisit = true;
        body.position = guest.position;
        GetComponent<CustomerAppearanceRandomizer>()?.RestoreAppearance(guest.appearance);
        arrivalPeriod = ReadPeriod(guest.arrival);
        orderRushPeriod = ReadPeriod(guest.startRush);
        servedRushPeriod = ReadPeriod(guest.servedRush);
        servedWaitRatio = guest.servedWaitRatio;
        state = (CustomerState)guest.phase;

        if (guest.phase < SavedGuestPhase.MovingToTable)
        {
            waitingCustomers.Add(this);
            return;
        }
        if (seat == null || !seat.RestoreReservation(this))
        {
            if (menuOrderStore?.IsStoreOpen == true && queuePoint != null) MoveToQueueOrLeave();
            else
            {
                DailyReportManager.Instance?.RecordCustomerTurnedAway(arrivalPeriod);
                StartLeaving();
            }
            return;
        }

        targetTableSlot = seat;
        if (state == CustomerState.MovingToTable) return;
        body.position = seat.SeatPosition;
        transform.position = seat.SeatPosition;
        order = new CustomerOrder(dailyMenuRecipe.ResultItem, dailyMenuRecipe, orderedTime: Time.time - guest.orderAge);
        orderPatienceDuration = Mathf.Max(1f, guest.totalPatience);
        patienceRemaining = guest.patience;
        FaceTable();
        if (state == CustomerState.Eating && order.Matches(seat.CurrentItem))
        {
            eatingRoutine = StartCoroutine(EatRoutine(guest.mealRemaining));
            return;
        }
        state = CustomerState.WaitingForFood;
        orderingCustomers.Add(this);
        orderBubble?.Show(order.Icon);
        patienceBar?.SetRatio(PatienceRatio);
    }

    private static StoreTrafficPeriod? ReadPeriod(int value) => value < 0 ? null : (StoreTrafficPeriod?)value;

    private void FinishMenuOrder(bool sold = false)
    {
        if (menuOrderStore != null) menuOrderStore.FinishMenuOrder(dailyMenuRecipe, sold);
        menuOrderStore = null;
    }
    internal void SetArrivalPeriod(StoreTrafficPeriod period) => arrivalPeriod = period;

    /// 스포너가 씬에서 지정한 주문 설정을 손님에게 넘깁니다.
    public void SetOrderMenu(CustomerOrderSource source, Item[] menu)
    {
        orderSource = source;

        if (menu != null && menu.Length > 0)
        {
            fallbackMenu = menu;
        }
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
                UpdatePatience();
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
        if ((queuePoint != null && waitingCustomers.Count > 0) || !TryChooseAvailableTableSlot())
            MoveToQueueOrLeave();
        else
            StoreManager.Instance?.Staff?.GuideToSeat(targetTableSlot);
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
                || !tableSlot.CanSeatCustomer
                || StoreExpansionManager.Instance?.PlacementMode?.IsSeatOpenForService(tableSlot) == false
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
        if (queuePoint == null || menuOrderStore?.IsStoreOpen == false)
        {
            if (menuOrderStore?.IsStoreOpen == false)
                DailyReportManager.Instance?.RecordCustomerTurnedAway(arrivalPeriod);
            StartLeaving();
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
            StoreManager.Instance?.Staff?.GuideToSeat(targetTableSlot);
        }
    }

    private void JoinQueue()
    {
        if (waitingCustomers.Contains(this))
        {
            return;
        }

        waitingCustomers.Add(this);
        DailyReportManager.Instance?.RecordQueuePeak(waitingCustomers.Count);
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
        FinishMenuOrder();
        LeaveQueue();
        orderingCustomers.Remove(this);
        StopMoving();

        if (orderBubble != null)
        {
            orderBubble.Hide();
        }

        if (patienceBar != null)
        {
            patienceBar.Hide();
        }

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
            PlaceOrder();
            state = CustomerState.WaitingForFood;
        }
    }

    /// 자리에 앉은 순간 무엇을 먹을지 정하고 머리 위에 띄웁니다.
    private void PlaceOrder()
    {
        if (order != null)
        {
            return;
        }

        order = dailyMenuRecipe != null
            ? new CustomerOrder(dailyMenuRecipe.ResultItem, dailyMenuRecipe)
            : CustomerOrderMenu.CreateRandomOrder(orderSource, fallbackMenu);
        var clock = TimeManager.Instance;
        if (clock != null) orderRushPeriod = StoreTraffic.RushPeriodAt(clock.CurrentHour);
        orderPatienceDuration = CalculatePatienceDuration(order);
        patienceRemaining = orderPatienceDuration;
        orderingCustomers.Add(this);

        if (patienceBar != null)
        {
            patienceBar.SetRatio(1f);
        }

        if (orderBubble != null)
        {
            orderBubble.Show(order.Icon);
        }

        // 아이콘이 없으면 말풍선이 통째로 안 보이므로 조용히 넘어가지 않습니다.
        if (order.Icon == null && !warnedAboutMissingOrderIcon)
        {
            warnedAboutMissingOrderIcon = true;
            Debug.LogWarning(
                $"[CustomerNPC] '{order.DisplayName}' 주문에 아이콘이 없어 말풍선을 표시하지 못했습니다.", this);
        }

        if (logOrders)
        {
            Debug.Log($"[CustomerNPC] 주문: {order.DisplayName}", this);
        }
    }

    /// 손이 많이 가는 요리일수록 손님이 더 오래 기다려 줍니다.
    /// 레시피 공정(썰기, 굽기 등) 수로 난이도를 판단합니다.
    private float CalculatePatienceDuration(CustomerOrder targetOrder)
    {
        int stepCount = targetOrder != null && targetOrder.Recipe != null
            ? targetOrder.Recipe.Steps.Length
            : 1;

        return StoreTraffic.BasePatience(patienceDuration) + extraPatiencePerStep * Mathf.Max(0, stepCount - 1);
    }

    /// 마감 등으로 더 이상 손님을 받을 수 없을 때,
    /// 줄에서 기다리던 손님을 모두 돌려보냅니다.
    /// 아직 자리에 앉지도 주문하지도 않은 손님이므로 가게 평점은 깎지 않습니다.
    public static void SendQueuedCustomersHome()
    {
        // StartLeaving()이 waitingCustomers를 수정하므로 복사본을 순회합니다.
        CustomerNPC[] queuedCustomers = waitingCustomers.ToArray();
        foreach (CustomerNPC customer in queuedCustomers)
        {
            if (customer != null)
            {
                customer.StartLeaving();
                DailyReportManager.Instance?.RecordCustomerTurnedAway(customer.arrivalPeriod);
            }
        }

    }

    /// 주문과 다른 음식을 올렸을 때 말풍선으로 알려 줍니다. TableSlot이 호출합니다.
    public void PlayOrderRejectFeedback()
    {
        LastRejectTime = Time.time;

        if (orderBubble != null)
        {
            orderBubble.PlayRejectFeedback();
        }
    }

    /// 기다리는 동안 인내심을 깎고, 다 되면 음식 없이 떠납니다.
    private void UpdatePatience()
    {
        if (order == null)
        {
            return;
        }

        if (FirstDayTutorial.FirstGuest && menuOrderStore != null && menuOrderStore.IsStoreOpen) return;
        patienceRemaining -= Time.deltaTime;

        if (patienceBar != null)
        {
            patienceBar.SetRatio(PatienceRatio);
        }

        if (patienceRemaining <= 0f)
        {
            LeaveWithoutFood();
        }
    }

    /// 기다리다 지친 손님이 돈을 내지 않고 떠납니다. 가게 평점도 깎입니다.
    private void LeaveWithoutFood()
    {
        if (StoreRatingManager.Instance != null)
        {
            StoreRatingManager.Instance.AddCustomerLeftWithoutFood();
        }

        if (DailyReportManager.Instance != null)
        {
            DailyReportManager.Instance.RecordCustomerLeftWithoutFood(arrivalPeriod);
        }

        if (logOrders)
        {
            Debug.Log($"[CustomerNPC] '{order.DisplayName}'를 기다리다 그냥 떠났습니다.", this);
        }

        StartLeaving();
    }

    internal bool CanReceiveStaffDish(TableSlot seat, Item dish) =>
        isActiveAndEnabled && dish != null && seat != null && seat.isActiveAndEnabled &&
        OrderTable == seat && patienceRemaining > 0f && order?.Matches(dish) == true &&
        seat.ReservedCustomer == this && !seat.HasItem();

    internal bool ReceiveStaffDish(TableSlot seat, Item dish, DishGrade grade, int adjustment)
    {
        if (!CanReceiveStaffDish(seat, dish) || !seat.TryServe(dish, grade, adjustment)) return false;
        TryEatFood();
        return true;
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

        // 주문한 요리가 아니면 계속 기다립니다.
        // 잘못 올라온 음식은 플레이어가 다시 가져갈 수 있습니다.
        if (order != null && !order.Matches(item))
        {
            return;
        }

        if (order == null && item.itemType != ItemType.Dish)
        {
            return;
        }

        // 지불 배율은 '먹고 난 뒤'가 아니라 '음식을 받은 시점'의 대기 정도로 정합니다.
        servedWaitRatio = 1f - PatienceRatio;
        var clock = TimeManager.Instance;
        servedRushPeriod = clock != null && servedWaitRatio <= 0.5f &&
            StoreTraffic.RushPeriodAt(clock.CurrentHour) == orderRushPeriod ? orderRushPeriod : null;
        orderingCustomers.Remove(this);

        if (orderBubble != null)
        {
            orderBubble.Hide();
        }

        if (patienceBar != null)
        {
            patienceBar.Hide();
        }

        eatingRoutine = StartCoroutine(EatRoutine(eatTime));
    }

    private IEnumerator EatRoutine(float duration)
    {
        state = CustomerState.Eating;
        SetIdleAnimation();
        mealEndsAt = Time.time + duration;

        yield return new WaitForSeconds(duration);

        eatingRoutine = null;
        FinishMeal();
    }

    private void FinishMeal()
    {
        DishGrade eatenGrade = DishGrade.None;
        int eatenPriceAdjustment = 0;
        Item eatenItem = targetTableSlot != null
            ? targetTableSlot.TakeItem(out eatenGrade, out eatenPriceAdjustment)
            : null;

        int payment = 0;
        int reputationTip = 0;
        int specialtyBonus = 0;

        if (eatenItem != null)
        {
            int basePrice = DishGradeUtility.CalculatePrice(eatenItem, eatenGrade, eatenPriceAdjustment);
            float payMultiplier = Mathf.Lerp(fastServeMultiplier, lateServeMultiplier, servedWaitRatio);
            int revenue = Mathf.Max(0, Mathf.RoundToInt(basePrice * payMultiplier));
            if (PlayerProgression.Current?.Skills != null)
                revenue = PlayerProgression.Current.Skills.RecordSale(revenue, eatenGrade, servedWaitRatio);
            if (StoreManager.Instance?.UsesDailyMenu == true && DailyReportManager.Instance != null)
                reputationTip = StoreTraffic.CalculateReputationTip(eatenItem.price,
                    DailyReportManager.Instance.PreviousServiceRating, servedWaitRatio);
            if (order?.Recipe?.ResultItem == eatenItem)
                specialtyBonus = StoreTraffic.SpecialtyBonusFor(gameObject.scene.path, order.Recipe, eatenGrade);
            int rankBonus = moneyManager != null ? DailyReportManager.Instance?.RedeemRankSale(eatenItem) ?? 0 : 0;
            int crimsonBonus = moneyManager != null ? GameSaveManager.Instance?.Discoveries.RedeemCrimsonSale(eatenItem) ?? 0 : 0;
            payment = revenue + reputationTip + specialtyBonus + rankBonus + crimsonBonus;

            if (moneyManager != null) moneyManager.AddMoney(payment);
            if (specialtyBonus > 0 || reputationTip > 0 || rankBonus > 0 || crimsonBonus > 0)
            {
                string tip = reputationTip > 0 ? $" · 평점 팁 +{reputationTip:N0}원" : "";
                string bonus = specialtyBonus > 0 ? $" · 전문 메뉴 +{specialtyBonus:N0}원" : "";
                if (crimsonBonus > 0) bonus += $" · 심홍 요리 +{crimsonBonus:N0}원";
                if (rankBonus > 0) bonus += $" · 승급 +{rankBonus:N0}원";
                GameSaveManager.Instance?.SetNotice($"결제 {payment:N0}원{tip}{bonus}");
            }
        }

        // 식사 완료 시 실제로 조리된 요리의 등급을 가게 평점에 반영
        // (같은 Item 에셋이라도 이번에 만든 요리의 등급은 다를 수 있습니다)
        if (StoreRatingManager.Instance != null && eatenItem != null)
        {
            StoreRatingManager.Instance.AddDishRating(eatenGrade);
        }

        if (DailyReportManager.Instance != null && eatenItem != null)
        {
            DailyReportManager.Instance.RecordServedDish(payment, eatenGrade, arrivalPeriod, eatenItem.itemId, servedRushPeriod, reputationTip);
        }

        if (eatenItem != null && StoreManager.Instance?.Staff?.SeatCleaningUnlocked == true)
            targetTableSlot?.MarkSeatForCleaning();

        FinishMenuOrder(eatenItem != null);
        StartLeaving();
    }

    internal static bool HasUnfinishedService()
    {
        foreach (var customer in FindObjectsByType<CustomerNPC>(FindObjectsInactive.Exclude))
            if (customer.state is CustomerState.MovingToTable or CustomerState.WaitingForFood or CustomerState.Eating)
                return true;
        return false;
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

        if (destinationChanged) stalledRepaths = 0;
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
        if (stalledRepaths == 0 || Vector2.Distance(currentPosition, lastStalledPosition) > 0.2f)
            stalledRepaths = 0;
        stalledRepaths++;
        lastStalledPosition = currentPosition;
        if (stalledRepaths >= maximumPathFailures) HandleUnreachableDestination();
        else RebuildMovementPath();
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
        stalledRepaths = 0;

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
        FinishMenuOrder();
        LeaveQueue();
        orderingCustomers.Remove(this);
        StopMoving();

        if (orderBubble != null)
        {
            orderBubble.Hide();
        }

        if (patienceBar != null)
        {
            patienceBar.Hide();
        }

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
