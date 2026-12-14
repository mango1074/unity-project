using System;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class TableSlot : MonoBehaviour, IInteractable, ISecondaryInteractable
{
    [SerializeField] private PlayerFoodHolder playerFoodHolder;
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private SpriteRenderer itemRenderer;
    [SerializeField] private Transform seatPoint;
    [SerializeField] private Item startingItem;
    [SerializeField] private string seatLabel;

    private Item currentItem;
    private DishGrade currentDishGrade;
    private int currentPriceAdjustment;
    private CustomerNPC reservedCustomer;
    private bool isServingCounter;
    private bool counterDishVisible = true;
    private float cleaningUntil;
    private TableAreaMarker orderMarker;
    private float orderHighlightUntil;

    /// 주문과 다른 음식을 올리려고 했을 때 알립니다.
    /// 안내 문구 UI를 붙일 때 여기에 연결하고, 꺼질 때 반드시 해제하세요.
    public static event Action<TableSlot, string> ServeRejected;

    public bool IsReserved => reservedCustomer != null;
    public bool CanSeatCustomer => !isServingCounter && !IsReserved && !NeedsCleaning && (!TavernUiTheme.Active || !HasItem());
    internal bool NeedsCleaning => cleaningUntil > Time.time;
    internal bool IsServingCounter => isServingCounter;
    internal string SeatLabel => seatLabel;
    internal Transform SeatAnchor => seatPoint;
    internal SpriteRenderer DishVisual => itemRenderer;

    internal void SetSeatLabel(string label) => seatLabel = label;

    internal void ConfigureSeat(Transform anchor, SpriteRenderer display)
    {
        seatPoint = anchor;
        itemRenderer = display;
        UpdateItemVisual();
    }
    public Vector3 SeatPosition => seatPoint != null ? seatPoint.position : transform.position;
    public Item CurrentItem => currentItem;
    public DishGrade CurrentDishGrade => currentDishGrade;
public CustomerNPC ReservedCustomer => reservedCustomer;

/// 이 자리에 앉은 손님이 주문한 요리입니다. 손님이 없거나 아직 주문 전이면 null입니다.
public Item RequestedItem => reservedCustomer != null ? reservedCustomer.RequestedItem : null;

public int CurrentPriceAdjustment => currentPriceAdjustment;

    private void Awake()
    {
        if (playerFoodHolder == null)
        {
            playerFoodHolder = FindAnyObjectByType<PlayerFoodHolder>();
        }

        if (inventoryManager == null)
        {
            inventoryManager = FindAnyObjectByType<InventoryManager>();
        }

        if (startingItem != null)
        {
            PlaceItem(startingItem);
            return;
        }

        UpdateItemVisual();
    }

    internal void ConfigureServingCounter(SpriteRenderer display)
    {
        isServingCounter = true;
        itemRenderer = display;
        UpdateItemVisual();
    }

    internal bool IsWithinReach()
    {
        var manager = Manager.Instance;
        if (manager == null || manager.player == null) return false;
        Vector2 position = manager.player.transform.position;
        return Vector2.Distance(position, GetComponent<Collider2D>().ClosestPoint(position)) <= manager.interactDistance;
    }

    private bool CanPlayerInteract()
    {
        if (!TavernUiTheme.Active) return true;
        if (Manager.Instance == null || !Manager.Instance.CanAct || Time.timeScale <= 0f) return false;
        if (IsWithinReach()) return true;
        ServeRejected?.Invoke(this, isServingCounter ? "서빙대에 가까이 가 주세요." : "테이블에 가까이 가 주세요.");
        return false;
    }

    private void LateUpdate()
    {
        if (cleaningUntil > 0f && !NeedsCleaning) CleanSeat();
        if (!TavernUiTheme.Active) return;
        bool locatingOrder = Time.time < orderHighlightUntil && reservedCustomer != null &&
            reservedCustomer.OrderTable == this;
        if (locatingOrder || CanHighlightOrder())
        {
            orderMarker ??= new TableAreaMarker(transform, "MatchingOrder");
            Color32 color = locatingOrder ? new Color32(255, 207, 104, 255) : new Color32(144, 224, 122, 255);
            var target = locatingOrder && !string.IsNullOrEmpty(seatLabel)
                ? new Bounds(SeatPosition, new Vector3(0.85f, 0.85f, 0f))
                : GetComponent<Collider2D>().bounds;
            orderMarker.Show(target, color);
        }
        else orderMarker?.Hide();
    }

    internal void HighlightOrder() => orderHighlightUntil = Time.time + 2f;

    internal void ClearOrderHighlight() => orderHighlightUntil = 0f;

    private void OnDisable()
    {
        ClearOrderHighlight();
        orderMarker?.Hide();
    }

    private bool CanHighlightOrder()
    {
        return !isServingCounter && currentItem == null && playerFoodHolder != null && Manager.Instance != null &&
            Manager.Instance.CanAct && Time.timeScale > 0f && IsWithinReach() &&
            (IsItemForReservedCustomer(playerFoodHolder.HeldItem) || IsItemForReservedCustomer(playerFoodHolder.TrayDish?.item));
    }

    public void Interact()
    {
        if (playerFoodHolder == null || !CanPlayerInteract())
        {
            return;
        }

        if (NeedsCleaning)
        {
            CleanSeat();
            return;
        }

        if (currentItem == null)
        {
            TryPlaceItemFromPlayer();
            if (isServingCounter && currentItem != null && StoreManager.Instance?.Staff?.CounterStatus is string status)
                GameSaveManager.Instance?.SetNotice("전달대 · " + status);
            return;
        }

        TryPickUpItemToPlayer();
    }

    public void SecondaryInteract()
    {
        // 손님이 기다리는 요리는 치울 수 없지만, 잘못 올라온 음식은 인벤토리로 회수할 수 있습니다.
        if (currentItem == null || inventoryManager == null || !CanPlayerInteract() || IsItemForReservedCustomer(currentItem))
        {
            return;
        }

        if (!inventoryManager.TryAddItem(currentItem, currentDishGrade, currentPriceAdjustment))
            return;
        currentItem = null;
        currentDishGrade = DishGrade.None;
        currentPriceAdjustment = 0;
        UpdateItemVisual();
    }

    public bool HasItem()
    {
        return currentItem != null;
    }

    public Item TakeItem()
    {
        return TakeItem(out _);
    }

    public Item TakeItem(out DishGrade dishGrade)
    {
        return TakeItem(out dishGrade, out _);
    }

    public Item TakeItem(out DishGrade dishGrade, out int priceAdjustment)
    {
        Item item = currentItem;
        dishGrade = currentDishGrade;
        priceAdjustment = currentPriceAdjustment;

        currentItem = null;
        currentDishGrade = DishGrade.None;
        currentPriceAdjustment = 0;
        UpdateItemVisual();

        return item;
    }

    /// 손님이 주문한 요리인지 확인한 뒤 자리에 올립니다.
    /// 주문과 다르면 올리지 않고 false를 돌려줍니다.
    public bool TryServe(Item item, DishGrade dishGrade, int adjustment = 0)
    {
        if (item == null || currentItem != null)
        {
            return false;
        }

        if (!CanAcceptItem(item, out string rejectionReason))
        {
            RejectServe(rejectionReason);
            return false;
        }

        PlaceItem(item, dishGrade, adjustment);
        return true;
    }

    internal void MarkSeatForCleaning()
    {
        if (isServingCounter) return;
        cleaningUntil = Time.time + (StoreTraffic.ServiceRank == 1 ? 4f : 8f);
        UpdateItemVisual();
    }

    internal void CleanSeat()
    {
        cleaningUntil = 0f;
        UpdateItemVisual();
    }

    internal void ShowCounterDish(bool show)
    {
        if (!isServingCounter) return;
        counterDishVisible = show;
        UpdateItemVisual();
    }

    public bool TryReserve(CustomerNPC customer)
    {
        if (customer == null || !CanSeatCustomer)
        {
            return false;
        }

        reservedCustomer = customer;
        return true;
    }

    internal bool RestoreReservation(CustomerNPC customer)
    {
        if (!isActiveAndEnabled || isServingCounter || IsReserved) return false;
        reservedCustomer = customer;
        return true;
    }

    public void Release(CustomerNPC customer)
    {
        if (reservedCustomer != customer)
        {
            return;
        }

        reservedCustomer = null;
        ClearOrderHighlight();
    }

    private void TryPlaceItemFromPlayer()
    {
        Item held = playerFoodHolder.HeldItem;
        var tray = playerFoodHolder.TrayDish;
        if (!IsItemForReservedCustomer(held) && IsItemForReservedCustomer(tray?.item))
        {
            var served = playerFoodHolder.TakeTrayDish();
            PlaceItem(served.item, served.dishGrade, served.priceAdjustment);
            return;
        }

        if (held == null && tray != null && reservedCustomer != null && reservedCustomer.HasOrder)
        {
            CanAcceptItem(tray.item, out string trayRejection);
            RejectServe(trayRejection);
            return;
        }
        if (held == null)
        {
            if (isServingCounter && StoreManager.Instance?.Staff?.ServingUnlocked == true)
                GameSaveManager.Instance?.SetNotice("완성 요리를 손에 들고 전달대를 클릭하세요.");
            return;
        }
        if (!CanAcceptItem(held, out string rejectionReason))
        {
            RejectServe(rejectionReason);
            return;
        }
        if (playerFoodHolder.TryTakeItem(out Item item, out DishGrade grade, out int adjustment))
            PlaceItem(item, grade, adjustment);
    }

    private void TryPickUpItemToPlayer()
    {
        // 손님이 기다리는 요리는 가져갈 수 없습니다.
        if (IsItemForReservedCustomer(currentItem))
        {
            return;
        }

        if (!playerFoodHolder.TryHoldItem(currentItem, currentDishGrade, currentPriceAdjustment))
        {
            return;
        }

        currentItem = null;
        currentDishGrade = DishGrade.None;
        currentPriceAdjustment = 0;
        UpdateItemVisual();
    }

/// 앉아 있는 손님이 주문한 요리와 맞는지 확인합니다.
/// 손님이 없으면 지금까지처럼 아무 아이템이나 올려 둘 수 있습니다.
private bool CanAcceptItem(Item item, out string rejectionReason)
{
    rejectionReason = null;
    if (isServingCounter && item.itemType != ItemType.Dish)
    {
        rejectionReason = "서빙대에는 완성된 요리만 올릴 수 있습니다.";
        return false;
    }

    if (reservedCustomer == null || !reservedCustomer.HasOrder)
    {
        return true;
    }

    if (item.itemType != ItemType.Dish)
    {
        rejectionReason = $"{GetItemName(item)}은(는) 완성된 요리가 아닙니다.";
        return false;
    }

    if (!reservedCustomer.CurrentOrder.Matches(item))
    {
        rejectionReason = $"손님이 주문한 요리는 {reservedCustomer.CurrentOrder.DisplayName}입니다.";
        return false;
    }

    return true;
}

internal bool HasReservedDish => IsItemForReservedCustomer(currentItem);

private bool IsItemForReservedCustomer(Item item)
{
    return item != null
        && reservedCustomer != null
        && reservedCustomer.HasOrder
        && reservedCustomer.CurrentOrder.Matches(item);
}

private void RejectServe(string reason)
{
    if (string.IsNullOrEmpty(reason))
    {
        return;
    }

    if (reservedCustomer != null)
    {
        reservedCustomer.PlayOrderRejectFeedback();
    }

    ServeRejected?.Invoke(this, reason);
}

private static string GetItemName(Item item)
{
    if (item == null)
    {
        return "이 물건";
    }

    return string.IsNullOrWhiteSpace(item.itemName) ? item.name : item.itemName;
}

    public void RestoreItem(Item item, DishGrade grade, int adjustment)
    {
        reservedCustomer = null;
        cleaningUntil = 0f;
        counterDishVisible = true;
        PlaceItem(item, grade, adjustment);
    }

private void PlaceItem(Item item, DishGrade dishGrade = DishGrade.None, int priceAdjustment = 0)
    {
        currentItem = item;
        currentDishGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
        currentPriceAdjustment = priceAdjustment;
        UpdateItemVisual();
    }

    private void UpdateItemVisual()
    {
        if (itemRenderer == null)
        {
            return;
        }

        itemRenderer.sprite = currentItem != null ? currentItem.icon : NeedsCleaning ? StoreStaff.CleaningCloth : null;
        itemRenderer.enabled = itemRenderer.sprite != null && counterDishVisible;
    }

    private void Reset()
    {
        Collider2D slotCollider = GetComponent<Collider2D>();
        slotCollider.isTrigger = true;
    }
}
