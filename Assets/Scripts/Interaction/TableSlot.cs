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
    private CustomerNPC reservedCustomer;

    public bool IsReserved => reservedCustomer != null;
    public Vector3 SeatPosition => seatPoint != null ? seatPoint.position : transform.position;
    public Item CurrentItem => currentItem;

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
        currentItem = null;
        inventoryManager.AddItem(itemToStore);
        UpdateItemVisual();
    }

    public bool HasItem()
    {
        return currentItem != null;
    }

    public Item TakeItem()
    {
        Item item = currentItem;

        currentItem = null;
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
        if (!playerFoodHolder.TryTakeItem(out Item item))
        {
            return;
        }

        PlaceItem(item);
    }

    private void TryPickUpItemToPlayer()
    {
        if (IsReserved)
        {
            return;
        }

        if (!playerFoodHolder.TryHoldItem(currentItem))
        {
            return;
        }

        currentItem = null;
        UpdateItemVisual();
    }

    private void PlaceItem(Item item)
    {
        currentItem = item;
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
