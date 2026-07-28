using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class ItemPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private Item itemToGive;
    [SerializeField] private bool destroyAfterPickup = true;

    private bool hasBeenPickedUp;

    public void Interact()
    {
        if (hasBeenPickedUp || inventoryManager == null || itemToGive == null)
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

    private void Reset()
    {
        Collider2D pickupCollider = GetComponent<Collider2D>();
        pickupCollider.isTrigger = true;
    }
}
