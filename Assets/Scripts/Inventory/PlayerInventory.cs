using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [SerializeField] private int ingredientCount = 3;
    [SerializeField] private int cookedFoodCount;
    [SerializeField] private int money;

    public int Money => money;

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

    public void AddMoney(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        money += amount;
        Debug.Log($"돈: {money}");
    }
}
