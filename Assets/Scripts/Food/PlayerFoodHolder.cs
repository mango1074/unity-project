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
    private int heldPriceAdjustment;
    private FoodData heldFood;

    public bool HasItem => heldItem != null || heldFood != null;
    public bool HasFood => HasItem;
    public Item HeldItem => heldItem;
    public DishGrade HeldDishGrade => heldDishGrade;
    public int HeldPriceAdjustment => heldPriceAdjustment;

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

    public bool TryHoldItem(Item item, DishGrade dishGrade, int priceAdjustment = 0)
    {
        if (item == null || HasItem)
        {
            return false;
        }

        HoldItem(item, dishGrade, priceAdjustment);
        return true;
    }

    public bool TryTakeItem(out Item item)
    {
        return TryTakeItem(out item, out _);
    }

    public bool TryTakeItem(out Item item, out DishGrade dishGrade)
    {
        return TryTakeItem(out item, out dishGrade, out _);
    }

    public bool TryTakeItem(out Item item, out DishGrade dishGrade, out int priceAdjustment)
    {
        item = heldItem;
        dishGrade = heldDishGrade;
        priceAdjustment = heldPriceAdjustment;

        if (item == null)
        {
            return false;
        }

        heldItem = null;
        heldDishGrade = DishGrade.None;
        heldPriceAdjustment = 0;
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

        inventoryManager.RemoveItem(item, slot.dishGrade, slot.priceAdjustment);
        HoldItem(item, slot.dishGrade, slot.priceAdjustment);
        return true;
    }

    public bool TryPutHeldItemInInventory(InventoryManager inventoryManager)
    {
        if (inventoryManager == null || heldItem == null)
        {
            return false;
        }

        var items = inventoryManager.items;
        if (!ItemStackTransfer.CanAdd(items, inventoryManager.MaxSlotCount, heldItem, heldDishGrade, heldPriceAdjustment, 1, out _))
            return false;
        if (!TryTakeItem(out var item, out var grade, out var adjustment)) return false;
        ItemStackTransfer.AddChecked(items, item, grade, adjustment, 1);
        inventoryManager.NotifyItemsChanged();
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

    private void HoldItem(Item item, DishGrade dishGrade = DishGrade.None, int priceAdjustment = 0)
    {
        heldItem = item;
        GameSaveManager.Instance?.Discoveries.Discover(item);
        heldDishGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
        heldPriceAdjustment = priceAdjustment;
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
        heldPriceAdjustment = 0;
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
