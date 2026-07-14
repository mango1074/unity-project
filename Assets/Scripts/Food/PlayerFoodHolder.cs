using UnityEngine;

public class PlayerFoodHolder : MonoBehaviour
{
    [SerializeField] private FoodData startingFood;
    [SerializeField] private SpriteRenderer heldFoodRenderer;

    private FoodData heldFood;

    public bool HasFood => heldFood != null;

    private void Awake()
    {
        if (startingFood != null)
        {
            HoldFood(startingFood);
            return;
        }

        UpdateHeldFoodVisual();
    }

    public bool TryHoldFood(FoodData foodData)
    {
        if (foodData == null || HasFood)
        {
            return false;
        }

        HoldFood(foodData);
        return true;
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

        heldFoodRenderer.sprite = heldFood != null ? heldFood.foodIcon : null;
        heldFoodRenderer.enabled = heldFood != null;
    }
}
