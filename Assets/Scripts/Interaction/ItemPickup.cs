using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ItemPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private Item itemToGive;
    [SerializeField] private bool destroyAfterPickup = true;

    private bool hasBeenPickedUp;

    public void Initialize(InventoryManager targetInventoryManager, Item item)
    {
        inventoryManager = targetInventoryManager;
        itemToGive = item;
        hasBeenPickedUp = false;
    }

    public void Interact()
    {
        if (hasBeenPickedUp || inventoryManager == null || itemToGive == null || !IsPlayerCloseEnough())
        {
            return;
        }

        inventoryManager.AddItem(itemToGive);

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
