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
    private DishGrade heldDishGrade;
    private FoodData heldFood;

    public bool HasItem => heldItem != null || heldFood != null;
    public bool HasFood => HasItem;
    public Item HeldItem => heldItem;
    public DishGrade HeldDishGrade => heldDishGrade;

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
        return TryHoldItem(item, DishGrade.None);
    }

    public bool TryHoldItem(Item item, DishGrade dishGrade)
    {
        if (item == null || HasItem)
        {
            return false;
        }

        HoldItem(item, dishGrade);
        return true;
    }

    public bool TryTakeItem(out Item item)
    {
        return TryTakeItem(out item, out _);
    }

    public bool TryTakeItem(out Item item, out DishGrade dishGrade)
    {
        item = heldItem;
        dishGrade = heldDishGrade;

        if (item == null)
        {
            return false;
        }

        heldItem = null;
        heldDishGrade = DishGrade.None;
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

        inventoryManager.RemoveItem(item, slot.dishGrade);
        HoldItem(item, slot.dishGrade);
        return true;
    }

    public bool TryPutHeldItemInInventory(InventoryManager inventoryManager)
    {
        if (inventoryManager == null || heldItem == null)
        {
            return false;
        }

        Item itemToStore = heldItem;
        DishGrade gradeToStore = heldDishGrade;
        heldItem = null;
        heldDishGrade = DishGrade.None;
        inventoryManager.AddItem(itemToStore, gradeToStore);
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

    private void HoldItem(Item item, DishGrade dishGrade = DishGrade.None)
    {
        heldItem = item;
        heldDishGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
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
        heldDishGrade = DishGrade.None;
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
