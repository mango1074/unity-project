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

    private Item currentItem;
    private DishGrade currentDishGrade;
    private int currentPriceAdjustment;
    private CustomerNPC reservedCustomer;

    /// 주문과 다른 음식을 올리려고 했을 때 알립니다.
    /// 안내 문구 UI를 붙일 때 여기에 연결하고, 꺼질 때 반드시 해제하세요.
    public static event Action<TableSlot, string> ServeRejected;

    public bool IsReserved => reservedCustomer != null;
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

    public void Interact()
    {
        if (playerFoodHolder == null)
        {
            return;
        }

        if (currentItem == null)
        {
            TryPlaceItemFromPlayer();
            return;
        }

        TryPickUpItemToPlayer();
    }

    public void SecondaryInteract()
    {
        // 손님이 기다리는 요리는 치울 수 없지만, 잘못 올라온 음식은 인벤토리로 회수할 수 있습니다.
        if (currentItem == null || inventoryManager == null || IsItemForReservedCustomer(currentItem))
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
    public bool TryServe(Item item, DishGrade dishGrade)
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

        PlaceItem(item, dishGrade);
        return true;
    }

    public bool TryReserve(CustomerNPC customer)
    {
        if (customer == null || IsReserved)
        {
            return false;
        }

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
    }

    private void TryPlaceItemFromPlayer()
    {
// 손에 든 것을 먼저 확인합니다. 주문과 다르면 손에서 빼앗지 않습니다.
Item heldItem = playerFoodHolder.HeldItem;

if (heldItem == null)
{
    return;
}

if (!CanAcceptItem(heldItem, out string rejectionReason))
{
    RejectServe(rejectionReason);
    return;
}

if (!playerFoodHolder.TryTakeItem(out Item item, out DishGrade dishGrade, out int priceAdjustment))
        {
            return;
        }

        PlaceItem(item, dishGrade, priceAdjustment);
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

        itemRenderer.sprite = currentItem != null ? currentItem.icon : null;
        itemRenderer.enabled = currentItem != null;
    }

    private void Reset()
    {
        Collider2D slotCollider = GetComponent<Collider2D>();
        slotCollider.isTrigger = true;
    }
}
