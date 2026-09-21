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

    public bool IsReserved => reservedCustomer != null;
    public Vector3 SeatPosition => seatPoint != null ? seatPoint.position : transform.position;
    public Item CurrentItem => currentItem;
    public DishGrade CurrentDishGrade => currentDishGrade;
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
        if (currentItem == null || IsReserved || inventoryManager == null)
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
        if (!playerFoodHolder.TryTakeItem(out Item item, out DishGrade dishGrade, out int priceAdjustment))
        {
            return;
        }

        PlaceItem(item, dishGrade, priceAdjustment);
    }

    private void TryPickUpItemToPlayer()
    {
        if (IsReserved)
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
