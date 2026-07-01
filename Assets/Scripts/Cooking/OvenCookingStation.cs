using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class OvenCookingStation : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private float cookingTime = 3f;

    private bool isCooking;

    public void Interact()
    {
        if (isCooking)
        {
            Debug.Log("Already cooking.");
            return;
        }

        if (playerInventory == null)
        {
            Debug.LogWarning("Player Inventory is not assigned to OvenCookingStation.");
            return;
        }

        if (!playerInventory.UseIngredient())
        {
            Debug.Log("No ingredients.");
            return;
        }

        StartCoroutine(CookRoutine());
    }

    private IEnumerator CookRoutine()
    {
        isCooking = true;
        Debug.Log("Cooking started.");

        yield return new WaitForSeconds(cookingTime);

        playerInventory.AddCookedFood();
        isCooking = false;
    }

    private void Reset()
    {
        Collider2D ovenCollider = GetComponent<Collider2D>();
        ovenCollider.isTrigger = true;
    }
}
