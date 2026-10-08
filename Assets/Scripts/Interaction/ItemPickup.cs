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
        inventoryManager = targetInventoryManager;
        itemToGive = item;
        dishGrade = DishGradeUtility.NormalizeForItem(item, grade);
        priceAdjustment = adjustment;
        hasBeenPickedUp = false;
    }

    public void Interact()
    {
        if (hasBeenPickedUp || inventoryManager == null || itemToGive == null || !IsPlayerCloseEnough())
        {
            return;
        }

        if (!inventoryManager.TryAddItem(itemToGive, dishGrade, priceAdjustment))
            return;

        if (destroyAfterPickup)
        {
            hasBeenPickedUp = true;
            Destroy(gameObject);
        }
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
