using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [SerializeField] private int ingredientCount = 3;
    [SerializeField] private int cookedFoodCount;


    public bool UseIngredient()
    {
        if (ingredientCount <= 0)
        {
            return false;
        }

        ingredientCount--;
        Debug.Log($"남은 재료: {ingredientCount}");
        return true;
    }

    public void AddCookedFood()
    {
        cookedFoodCount++;
        Debug.Log($"요리: {cookedFoodCount}");
    }
}
