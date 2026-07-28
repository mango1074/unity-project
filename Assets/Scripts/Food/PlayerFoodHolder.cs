using UnityEngine;

public class PlayerFoodHolder : MonoBehaviour
{
    [Header("Inventory Item")]
    [SerializeField] private Item startingItem;

    [Header("Legacy FoodData")]
    [SerializeField] private FoodData startingFood;

    [Header("Visual")]
    [SerializeField] private SpriteRenderer heldFoodRenderer;

    private Item heldItem;
    private FoodData heldFood;

    public bool HasItem => heldItem != null || heldFood != null;
    public bool HasFood => HasItem;
    public Item HeldItem => heldItem;

    private void Awake()
    {
        if (startingItem != null)
        {
            HoldItem(startingItem);
            return;
        }

        if (startingFood != null)
        {
            HoldFood(startingFood);
            return;
        }

        UpdateHeldFoodVisual();
    }

    public bool TryHoldItem(Item item)
    {
        if (item == null || HasItem)
        {
            return false;
        }

        HoldItem(item);
        return true;
    }

    public bool TryTakeItem(out Item item)
    {
        item = heldItem;

        if (item == null)
        {
            return false;
        }

        heldItem = null;
        UpdateHeldFoodVisual();
        return true;
    }

    public bool TryHoldFromInventory(InventoryManager inventoryManager, Item item)
    {
        if (inventoryManager == null || item == null || HasItem)
        {
            return false;
        }

        InventorySlot slot = inventoryManager.items.Find(
            inventorySlot => inventorySlot.item == item && inventorySlot.count > 0
        );

        if (slot == null)
        {
            return false;
        }

        inventoryManager.RemoveItem(item);
        HoldItem(item);
        return true;
    }

    public bool TryPutHeldItemInInventory(InventoryManager inventoryManager)
    {
        if (inventoryManager == null || heldItem == null)
        {
            return false;
        }

        Item itemToStore = heldItem;
        heldItem = null;
        inventoryManager.AddItem(itemToStore);
        UpdateHeldFoodVisual();
        return true;
    }

    public bool TryHoldFood(FoodData foodData)
    {
        if (foodData == null || HasItem)
        {
            return false;
        }

        HoldFood(foodData);
        return true;
    }

    private void HoldItem(Item item)
    {
        heldItem = item;
        UpdateHeldFoodVisual();
    }

    public bool TryTakeFood(out FoodData foodData)
    {
        foodData = heldFood;

        if (foodData == null)
        {
            return false;
        }

        heldFood = null;
        UpdateHeldFoodVisual();
        return true;
    }

    private void HoldFood(FoodData foodData)
    {
        heldFood = foodData;
        UpdateHeldFoodVisual();
    }

    private void UpdateHeldFoodVisual()
    {
        if (heldFoodRenderer == null)
        {
            return;
        }

        Sprite heldSprite = null;

        if (heldItem != null)
        {
            heldSprite = heldItem.icon;
        }
        else if (heldFood != null)
        {
            heldSprite = heldFood.foodIcon;
        }

        heldFoodRenderer.sprite = heldSprite;
        heldFoodRenderer.enabled = heldSprite != null;
    }
}
