using UnityEngine;

[CreateAssetMenu(fileName = "Food", menuName = "Scriptable Object/FoodData")]
public class FoodData : ScriptableObject
{
    public enum FoodType { Sell, Heal, SpeedBoost, Shield}

    [Header("# Main Info")]
    public FoodType foodType;
    public int foodId;
    public string foodName;
    public string foodDesc;
    public Sprite foodIcon;

    [Header("# Food Effect")]
    public int price;
    public float heal;
    public float effectRate;
}
