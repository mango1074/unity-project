using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class TableSlot : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerFoodHolder playerFoodHolder;
    [SerializeField] private SpriteRenderer itemRenderer;
    [SerializeField] private Transform seatPoint;
    [SerializeField] private FoodData startingFood;

    private FoodData currentFood;
    private CustomerNPC reservedCustomer;

    public bool IsReserved => reservedCustomer != null;
    public Vector3 SeatPosition => seatPoint != null ? seatPoint.position : transform.position;
    public FoodData CurrentFood => currentFood;

    private void Awake()
    {
        if (startingFood != null)
        {
            PlaceFood(startingFood);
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

        if (currentFood == null)
        {
            TryPlaceFoodFromPlayer();
            return;
        }

        TryPickUpFoodToPlayer();
    }

    public bool HasFood()
    {
        return currentFood != null;
    }

    public FoodData TakeFood()
    {
        FoodData foodData = currentFood;

        currentFood = null;
        UpdateItemVisual();

        return foodData;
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

    private void TryPlaceFoodFromPlayer()
    {
        if (!playerFoodHolder.TryTakeFood(out FoodData foodData))
        {
            return;
        }

        PlaceFood(foodData);
    }

    private void TryPickUpFoodToPlayer()
    {
        if (IsReserved)
        {
            return;
        }

        if (!playerFoodHolder.TryHoldFood(currentFood))
        {
            return;
        }

        currentFood = null;
        UpdateItemVisual();
    }

    private void PlaceFood(FoodData foodData)
    {
        currentFood = foodData;
        UpdateItemVisual();
    }

    private void UpdateItemVisual()
    {
        if (itemRenderer == null)
        {
            return;
        }

        itemRenderer.sprite = currentFood != null ? currentFood.foodIcon : null;
        itemRenderer.enabled = currentFood != null;
    }

    private void Reset()
    {
        Collider2D slotCollider = GetComponent<Collider2D>();
        slotCollider.isTrigger = true;
    }
}
