using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ItemPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private Item itemToGive;
    [SerializeField] private DishGrade dishGrade;
    [SerializeField] private int priceAdjustment;
    [SerializeField] private bool destroyAfterPickup = true;

    private bool hasBeenPickedUp;
    internal int Quantity { get; private set; } = 1;

    public Item ItemToGive => itemToGive;
    public DishGrade Grade => dishGrade;
    public int PriceAdjustment => priceAdjustment;
    public bool HasBeenPickedUp => hasBeenPickedUp;

    public void Initialize(InventoryManager targetInventoryManager, Item item)
    {
        Initialize(targetInventoryManager, item, DishGrade.None);
    }

    public void Initialize(InventoryManager targetInventoryManager, Item item, DishGrade grade, int adjustment = 0)
    {
        Initialize(targetInventoryManager, item, grade, adjustment, 1);
    }

    internal void Initialize(InventoryManager targetInventoryManager, Item item, DishGrade grade, int adjustment, int quantity)
    {
        inventoryManager = targetInventoryManager;
        itemToGive = item;
        dishGrade = DishGradeUtility.NormalizeForItem(item, grade);
        priceAdjustment = adjustment;
        Quantity = Mathf.Clamp(quantity, 1, ItemStackTransfer.MaxStackCount);
        hasBeenPickedUp = false;
    }

    public void Interact()
    {
        if (hasBeenPickedUp || inventoryManager == null || itemToGive == null || !IsPlayerCloseEnough())
        {
            return;
        }

        if (Quantity > 1)
        {
            var items = inventoryManager.items;
            var stack = ItemStackTransfer.FindStack(items, itemToGive, dishGrade, priceAdjustment);
            int count = Mathf.Min(Quantity, ItemStackTransfer.MaxStackCount - (stack?.count ?? 0));
            if (count <= 0 || !ItemStackTransfer.CanAdd(items, inventoryManager.MaxSlotCount, itemToGive, dishGrade, priceAdjustment, count, out _))
            {
                ShowCapacityNotice();
                return;
            }
            ItemStackTransfer.AddChecked(items, itemToGive, dishGrade, priceAdjustment, count);
            Quantity -= count;
            inventoryManager.NotifyItemsChanged();
            GameSaveManager.Instance?.Discoveries.Discover(itemToGive);
            if (Quantity > 0) return;
        }
        else if (!inventoryManager.TryAddItem(itemToGive, dishGrade, priceAdjustment))
        {
            ShowCapacityNotice();
            return;
        }

        Sfx.Play(SfxId.Pickup);
        if (destroyAfterPickup)
        {
            hasBeenPickedUp = true;
            Destroy(gameObject);
        }
    }

    private void ShowCapacityNotice()
    {
        var stack = ItemStackTransfer.FindStack(inventoryManager.items, itemToGive, dishGrade, priceAdjustment);
        string message = stack != null && stack.count >= ItemStackTransfer.MaxStackCount
            ? $"{itemToGive.itemName} 보관 한도({ItemStackTransfer.MaxStackCount}개)에 도달했어요. I를 눌러 아이템을 정리해 주세요."
            : "인벤토리 공간이 부족해요. I를 눌러 아이템을 정리한 뒤 다시 주워 주세요.";

        if (GameSaveManager.Instance != null)
            GameSaveManager.Instance.SetNotice(message);
        else
            Debug.Log(message, this);
    }

    private bool IsPlayerCloseEnough()
    {
        Vector2 playerPosition = Manager.Instance.player.transform.position;
        Vector2 pickupPosition = transform.position;
        return Vector2.Distance(playerPosition, pickupPosition) <= Manager.Instance.interactDistance;
    }

    private void Reset()
    {
        Collider2D pickupCollider = GetComponent<Collider2D>();
        pickupCollider.isTrigger = true;
    }
}
