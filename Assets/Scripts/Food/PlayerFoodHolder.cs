using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class PlayerFoodHolder : MonoBehaviour
{
    [Header("Inventory Item")]
    [SerializeField] private Item startingItem;

    [Header("Legacy FoodData")]
    [SerializeField] private FoodData startingFood;

    [Header("Visual")]
    [SerializeField] private SpriteRenderer heldFoodRenderer;
    [SerializeField, Range(0.1f, 1f)] private float returnStoneScale = 0.3f;
    private SpriteRenderer playerRenderer;
    private Vector3 heldScale;
    private int heldLayer, heldOrder;

    private Item heldItem;
    private DishGrade heldDishGrade;
    private int heldPriceAdjustment;
    private FoodData heldFood;
    private InventorySlot trayDish;

    internal bool CanUseTray => StoreManager.Instance?.UsesDailyMenu == true &&
        PlayerProgression.Current?.HasSkill(PlayerSkill.DoublePlateTray) == true;
    internal InventorySlot TrayDish => trayDish;

    internal bool TryLoadTray(Item item, DishGrade grade, int adjustment)
    {
        if (!CanUseTray || trayDish != null || item == null || item.itemType != ItemType.Dish) return false;
        trayDish = new InventorySlot { item = item, count = 1,
            dishGrade = DishGradeUtility.NormalizeForItem(item, grade), priceAdjustment = adjustment };
        GameSaveManager.Instance?.Discoveries.Discover(item);
        return true;
    }

    private bool TryStowHeldOnTray()
    {
        if (!TryLoadTray(heldItem, heldDishGrade, heldPriceAdjustment)) return false;
        TryTakeItem(out _);
        return true;
    }

    private bool TryTakeTrayToHand()
    {
        if (trayDish == null || !TryHoldItem(trayDish.item, trayDish.dishGrade, trayDish.priceAdjustment)) return false;
        trayDish = null;
        return true;
    }

    internal InventorySlot TakeTrayDish()
    {
        var taken = trayDish;
        trayDish = null;
        return taken;
    }

    public bool HasItem => heldItem != null || heldFood != null;
    public bool HasFood => HasItem;
    public Item HeldItem => heldItem;
    public DishGrade HeldDishGrade => heldDishGrade;
    public int HeldPriceAdjustment => heldPriceAdjustment;

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.tKey.wasPressedThisFrame) return;
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected != null && (selected.GetComponent<TMPro.TMP_InputField>() != null ||
            selected.GetComponent<UnityEngine.UI.InputField>() != null)) return;
        TryUseTray();
    }

    internal bool TryUseTray()
    {
        var manager = Manager.Instance;
        if (manager == null || manager.player == null || !transform.IsChildOf(manager.player.transform) ||
            !manager.CanAct || manager.isAttacking || Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput ||
            !CanUseTray) return false;

        var dish = trayDish;
        if (dish != null)
        {
            if (!TryTakeTrayToHand())
            {
                GameSaveManager.Instance?.SetNotice("쟁반의 요리를 꺼내려면 손을 비워 주세요.");
                return false;
            }
            GameSaveManager.Instance?.SetNotice($"쟁반에서 꺼낸 요리 · {dish.item.itemName}");
            return true;
        }

        if (!TryStowHeldOnTray()) return false;
        GameSaveManager.Instance?.SetNotice($"쟁반에 올린 요리 · {trayDish.item.itemName}");
        return true;
    }

    private void Awake()
    {
        if (heldFoodRenderer != null)
        {
            playerRenderer = GetComponentInParent<PlayerController>()?.GetComponent<SpriteRenderer>();
            heldScale = heldFoodRenderer.transform.localScale;
            heldLayer = heldFoodRenderer.sortingLayerID;
            heldOrder = heldFoodRenderer.sortingOrder;
        }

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

        // 같은 렌더러를 음식과 공유하므로 귀환석을 내려놓으면 원래 설정으로 돌린다.
        bool stone = heldItem is TownReturnStone;
        heldFoodRenderer.transform.localScale = stone ? heldScale * returnStoneScale : heldScale;
        heldFoodRenderer.sortingLayerID = stone && playerRenderer != null ? playerRenderer.sortingLayerID : heldLayer;
        heldFoodRenderer.sortingOrder = stone && playerRenderer != null ? playerRenderer.sortingOrder - 1 : heldOrder;
        heldFoodRenderer.sprite = heldSprite;
        heldFoodRenderer.enabled = heldSprite != null;
    }
}
