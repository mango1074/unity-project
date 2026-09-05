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
    private CustomerNPC reservedCustomer;

    public bool IsReserved => reservedCustomer != null;
    public Vector3 SeatPosition => seatPoint != null ? seatPoint.position : transform.position;
    public Item CurrentItem => currentItem;
    public DishGrade CurrentDishGrade => currentDishGrade;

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

        Item itemToStore = currentItem;
        DishGrade gradeToStore = currentDishGrade;
        currentItem = null;
        currentDishGrade = DishGrade.None;
        inventoryManager.AddItem(itemToStore, gradeToStore);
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
        Item item = currentItem;
        dishGrade = currentDishGrade;

        currentItem = null;
        currentDishGrade = DishGrade.None;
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
        if (!playerFoodHolder.TryTakeItem(out Item item, out DishGrade dishGrade))
        {
            return;
        }

        PlaceItem(item, dishGrade);
    }

    private void TryPickUpItemToPlayer()
    {
        if (IsReserved)
        {
            return;
        }

        if (!playerFoodHolder.TryHoldItem(currentItem, currentDishGrade))
        {
            return;
        }

        currentItem = null;
        currentDishGrade = DishGrade.None;
        UpdateItemVisual();
    }

    private void PlaceItem(Item item, DishGrade dishGrade = DishGrade.None)
    {
        currentItem = item;
        currentDishGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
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
