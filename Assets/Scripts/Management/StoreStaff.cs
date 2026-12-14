using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class StoreStaffSaveData
{
    public int employees;
    public bool hasTrialRecord, trialUsed;
    public int unpaidWages;

    internal static bool IsValid(StoreStaffSaveData data) => data == null ||
        (data.employees >= 0 && data.employees <= StoreStaff.MaximumEmployees &&
         data.unpaidWages >= 0 && data.unpaidWages <= StoreStaff.MaxPayroll);
}

internal sealed class StoreStaff : MonoBehaviour
{
    internal const int MaximumEmployees = 3;
    internal const int DailyWage = 350;
    private const float MoveSpeed = 4.2f;
    private static readonly string[] Uniforms = { "Linen", "Saffron", "Berry" };
    private static readonly Vector2[] WorkOffsets =
    {
        new Vector2(0f, -.6f), new Vector2(.62f, 0f), new Vector2(-.62f, 0f), new Vector2(0f, .55f)
    };
    private enum Work { Idle, Guide, Clean, Serve }

    private sealed class Employee
    {
        internal Transform Root;
        internal SpriteRenderer Body, Carry;
        internal List<Vector2> Path;
        internal int Waypoint;
        internal float Wait;
        internal Work Job;
        internal TableSlot Seat;
        internal CustomerNPC Customer;
        internal Item Dish;
        internal DishGrade Grade;
        internal int Adjustment;
        internal bool PickedUp;
    }

    private readonly List<Employee> actors = new List<Employee>(MaximumEmployees);
    private float nextJobCheck;
    private TableSlot counter;
    private StoreExpansionManager expansion;
    private Employee carrying;
    private bool deliveryBlocked;
    private static Sprite cleaningCloth;

    private static DailyReportManager Reports => DailyReportManager.Instance;
    private static StoreRankCatalog.Rank CurrentRank =>
        Reports?.RankCatalog is StoreRankCatalog catalog && Reports.RankIndex < catalog.Ranks.Count
            ? catalog.Ranks[Reports.RankIndex] : null;

    internal static Sprite CleaningCloth => cleaningCloth ??= Resources.Load<Sprite>("TavernUI/Staff/CleaningCloth");
    internal int Capacity => Mathf.Clamp(CurrentRank?.staffLimit ?? 0, 0, MaximumEmployees);
    internal bool ServingUnlocked => CurrentRank?.staffServing == true;
    internal bool SeatCleaningUnlocked => Capacity > 0;
    internal int Employees { get; private set; }
    internal int UnpaidWages { get; private set; }
    private bool trialUsed;
    internal bool TrialAvailable => !trialUsed && GameplayTestSettings.UsesRestaurantProgression;
    internal const int MaxPayroll = DailyWage + 500 + 650;
    private int WagesFor(int count)
    {
        if (count <= 0) return 0;
        int total = count == 1 ? DailyWage : count == 2 ? DailyWage + 500 : MaxPayroll;
        return total - (TrialAvailable ? DailyWage : 0);
    }
    internal int ScheduledWages => WagesFor(Employees);
    internal TableSlot Counter => counter;

    internal bool CanEditRoster => StoreManager.Instance?.IsStoreOpen == false &&
        Reports?.IsDayInProgress != true && Reports?.IsClosingOrShowing != true;

    internal bool CanHire => CanEditRoster && Employees < Capacity;
    internal bool CanDismiss => CanEditRoster && Employees > 0;

    internal bool TryHire(out string message)
    {
        if (!CanHire)
        {
            message = CanEditRoster ? "현재 랭크의 고용 한도에 도달했어요." : "영업과 마감이 끝난 뒤 고용할 수 있어요.";
            return false;
        }
        Employees++;
        message = $"홀 직원 {Employees}명 · 하루 예상 급여 {ScheduledWages:N0}원";
        return true;
    }

    internal bool TryDismiss(out string message)
    {
        if (!CanDismiss)
        {
            message = "근무 교대가 끝난 뒤 고용 인원을 변경할 수 있어요.";
            return false;
        }
        Employees--;
        message = $"홀 직원 {Employees}명 · 하루 예상 급여 {ScheduledWages:N0}원";
        return true;
    }

    internal string CounterStatus
    {
        get
        {
            if (counter == null || !counter.isActiveAndEnabled) return null;
            if (carrying != null) return carrying.PickedUp ? "접시 운반 중" : "직원이 가져가는 중";
            if (counter.CurrentItem == null) return "완성 요리를 올려 주세요";
            if (Employees == 0) return "홀 직원 고용 필요";
            if (UnpaidWages > 0) return "미지급 급여 · 직원 휴무";
            if (Reports?.IsDayInProgress != true) return "영업 대기";
            if (!HasMatchingCounterOrder(counter.CurrentItem)) return "맞는 주문 없음";
            if (deliveryBlocked) return "서빙 동선 막힘";
            return "직원 배정 대기";
        }
    }

    private static bool HasMatchingCounterOrder(Item dish)
    {
        foreach (var customer in CustomerNPC.OrderingCustomers)
            if (customer != null && customer.CanReceiveStaffDish(customer.OrderTable, dish)) return true;
        return false;
    }

    internal bool TryPayOverdue(out string message)
    {
        if (!CanEditRoster) { message = "영업과 마감이 끝난 뒤 지급할 수 있어요."; return false; }
        if (UnpaidWages == 0) { message = "밀린 급여가 없어요."; return false; }
        if (MoneyManager.Instance?.CanAfford(UnpaidWages) != true)
        { message = $"미지급 급여 {UnpaidWages:N0}원을 지급하려면 소지금이 더 필요해요."; return false; }

        int paid = PayOutstanding();
        message = $"미지급 급여 {paid:N0}원을 지급했어요. 다음 영업부터 직원이 근무해요.";
        return paid > 0;
    }

    internal int BeginShift() => UnpaidWages == 0 ? Employees : 0;

    internal int SettleWages(int worked)
    {
        UnpaidWages += WagesFor(Mathf.Clamp(worked, 0, MaximumEmployees));
        if (worked > 0) trialUsed = true;
        return PayOutstanding();
    }

    internal int PayOutstanding()
    {
        var money = MoneyManager.Instance;
        if (money == null || UnpaidWages <= 0) return 0;
        int paid = Mathf.Min(money.CurrentMoney, UnpaidWages);
        if (paid <= 0) return 0;
        UnpaidWages -= paid;
        if (money.TrySpendMoney(paid)) return paid;
        UnpaidWages += paid;
        return 0;
    }

    internal StoreStaffSaveData Capture() => new StoreStaffSaveData
    {
        employees = Employees, unpaidWages = UnpaidWages, hasTrialRecord = true, trialUsed = trialUsed
    };

    internal void Restore(StoreStaffSaveData data, Item dish, DishGrade grade, int adjustment)
    {
        ClearActors();
        Employees = Mathf.Clamp(data?.employees ?? 0, 0, Capacity);
        UnpaidWages = data?.unpaidWages ?? 0;
        trialUsed = data != null && (data.hasTrialRecord ? data.trialUsed : data.employees > 0 || data.unpaidWages > 0);
        counter = StoreExpansionManager.Instance?.PlacementMode?.SyncStaffCounter(ServingUnlocked || dish != null);
        if (counter != null) counter.RestoreItem(dish, grade, adjustment);
        nextJobCheck = 0f;
    }

    internal bool TryRecoverDish()
    {
        if (counter == null || !counter.HasItem() || carrying != null) return false;
        var inventory = FindAnyObjectByType<InventoryManager>();
        if (inventory == null || !inventory.TryAddItem(counter.CurrentItem, counter.CurrentDishGrade, counter.CurrentPriceAdjustment))
            return false;
        counter.TakeItem();
        return true;
    }

    private void Start()
    {
        expansion = StoreExpansionManager.Instance;
        if (expansion != null) expansion.StateChanged += ClearActors;
    }

    private void Update()
    {
        if (GameSaveManager.BlocksGameplayInput || Time.deltaTime <= 0f) return;
        if (Time.time >= nextJobCheck)
        {
            nextJobCheck = Time.time + .35f;
            counter = StoreExpansionManager.Instance?.PlacementMode?.SyncStaffCounter(ServingUnlocked || counter?.HasItem() == true);
            SyncActors();
            DispatchWork();
        }
        foreach (var employee in actors) Advance(employee);
    }

    internal void GuideToSeat(TableSlot seat)
    {
        if (seat == null) return;
        foreach (var employee in actors)
        {
            if (employee.Job != Work.Idle || !TryWorkPath(employee, seat.SeatPosition, out var path)) continue;
            Assign(employee, Work.Guide, seat, path);
            break;
        }
    }

    private void SyncActors()
    {
        int count = Reports != null && Reports.IsDayInProgress ? Reports.ShiftStaff : 0;
        if (actors.Count > count) ClearActors();
        for (int i = actors.Count; i < count; i++)
        {
            if (StoreExpansionManager.Instance?.PlacementMode is not TablePlacementMode layout ||
                !layout.TryGetStaffStand(i, out var stand)) break;
            var root = new GameObject("홀 직원 " + (i + 1));
            root.transform.SetParent(transform, false);
            root.transform.position = stand;
            var body = root.AddComponent<SpriteRenderer>();
            body.sprite = Resources.Load<Sprite>("TavernUI/Staff/" + Uniforms[i]);
            body.sortingOrder = 12;
            var carry = new GameObject("들고 있는 접시", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            carry.transform.SetParent(root.transform, false);
            carry.transform.localPosition = new Vector3(.28f, -.15f);
            carry.transform.localScale = Vector3.one * .52f;
            carry.sortingOrder = 13;
            actors.Add(new Employee { Root = root.transform, Body = body, Carry = carry });
        }
    }

    private void DispatchWork()
    {
        deliveryBlocked = false;
        if (actors.Count == 0) return;
        var seats = StoreExpansionManager.Instance?.GetAvailableTableSlots();
        foreach (var employee in actors)
        {
            if (employee.Job != Work.Idle) continue;
            if (TryDispatchDish(employee)) continue;
            if (seats == null) continue;
            foreach (var seat in seats)
            {
                if (seat == null || !seat.NeedsCleaning || actors.Exists(a => a.Job == Work.Clean && a.Seat == seat) ||
                    !TryWorkPath(employee, seat.SeatPosition, out var path)) continue;
                Assign(employee, Work.Clean, seat, path);
                break;
            }
        }
    }

    private bool TryDispatchDish(Employee employee)
    {
        if (!ServingUnlocked || carrying != null || counter == null || !counter.isActiveAndEnabled || !counter.HasItem()) return false;
        var dish = counter.CurrentItem;
        foreach (var customer in CustomerNPC.OrderingCustomers)
        {
            var seat = customer != null ? customer.OrderTable : null;
            if (seat == null || !customer.CanReceiveStaffDish(seat, dish)) continue;
            if (!TryWorkPath(employee, counter.transform.position, out var pickup) ||
                !TryWorkPath(pickup[pickup.Count - 1], seat.SeatPosition, out _))
            {
                deliveryBlocked = true;
                continue;
            }
            Assign(employee, Work.Serve, seat, pickup);
            employee.Customer = customer;
            employee.Dish = dish;
            employee.Grade = counter.CurrentDishGrade;
            employee.Adjustment = counter.CurrentPriceAdjustment;
            carrying = employee;
            return true;
        }
        return false;
    }

    private static bool TryWorkPath(Employee employee, Vector2 target, out List<Vector2> path) =>
        TryWorkPath(employee.Root.position, target, out path);

    private static bool TryWorkPath(Vector2 start, Vector2 target, out List<Vector2> path)
    {
        foreach (var offset in WorkOffsets)
            if (CustomerGridPathfinder2D.TryFindPath(start, target + offset, out path)) return true;
        path = null;
        return false;
    }

    private static void Assign(Employee employee, Work job, TableSlot seat, List<Vector2> path)
    {
        employee.Job = job;
        employee.Seat = seat;
        SetPath(employee, path);
    }

    private static void SetPath(Employee employee, List<Vector2> path)
    {
        employee.Path = path;
        employee.Waypoint = 1;
        employee.Wait = 0f;
    }

    private void Advance(Employee employee)
    {
        if (employee.Job == Work.Idle) return;
        if (employee.Job == Work.Serve && !CanCompleteDelivery(employee))
        {
            Release(employee);
            return;
        }

        if (employee.Waypoint < employee.Path.Count)
        {
            Vector2 before = employee.Root.position;
            Vector2 target = employee.Path[employee.Waypoint];
            Vector2 after = Vector2.MoveTowards(before, target, MoveSpeed * Time.deltaTime);
            employee.Root.position = after;
            if (Mathf.Abs(after.x - before.x) > .002f) employee.Body.flipX = after.x < before.x;
            employee.Body.transform.localScale = new Vector3(1f, Mathf.RoundToInt(16f + Mathf.Sin(Time.time * 23f)) / 16f, 1f);
            if ((after - target).sqrMagnitude < .001f) employee.Waypoint++;
            return;
        }

        employee.Body.transform.localScale = Vector3.one;
        employee.Wait += Time.deltaTime;
        if (employee.Wait < (employee.Job == Work.Clean ? .6f : .15f)) return;
        if (employee.Job == Work.Clean && employee.Seat != null) employee.Seat.CleanSeat();
        if (employee.Job == Work.Serve && !employee.PickedUp)
        {
            if (TryWorkPath(employee, employee.Seat.SeatPosition, out var route))
            {
                counter.ShowCounterDish(false);
                employee.PickedUp = true;
                employee.Carry.sprite = employee.Dish.icon != null ? employee.Dish.icon : CleaningCloth;
                SetPath(employee, route);
                return;
            }
        }
        else if (employee.Job == Work.Serve &&
            employee.Customer.ReceiveStaffDish(employee.Seat, employee.Dish, employee.Grade, employee.Adjustment))
        {
            counter.TakeItem();
            Reports?.RecordStaffDelivery();
        }
        Release(employee);
    }

    private bool CanCompleteDelivery(Employee employee) =>
        counter != null && counter.isActiveAndEnabled && counter.CurrentItem == employee.Dish &&
        counter.CurrentDishGrade == employee.Grade && counter.CurrentPriceAdjustment == employee.Adjustment &&
        employee.Customer != null && employee.Customer.CanReceiveStaffDish(employee.Seat, employee.Dish);

    private void Release(Employee employee)
    {
        if (carrying == employee)
        {
            counter?.ShowCounterDish(true);
            carrying = null;
        }
        if (employee.Carry != null) employee.Carry.sprite = null;
        employee.PickedUp = false;
        if (employee.Body != null) employee.Body.transform.localScale = Vector3.one;
        employee.Job = Work.Idle;
        employee.Path = null;
        employee.Seat = null;
        employee.Customer = null;
        employee.Dish = null;
    }

    private void ClearActors()
    {
        foreach (var employee in actors)
        {
            Release(employee);
            if (employee.Root != null) Destroy(employee.Root.gameObject);
        }
        actors.Clear();
    }

    private void OnDisable() => ClearActors();

    private void OnDestroy()
    {
        if (expansion != null) expansion.StateChanged -= ClearActors;
    }
}
