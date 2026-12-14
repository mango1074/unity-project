using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Food Buff", fileName = "FoodBuff")]
public class FoodBuffData : ScriptableObject
{
    public Item food;
    [Min(0)] public float healAmount;
    [Min(1)] public float duration = 60;
    public float DurationSeconds => Mathf.Max(1f, duration);
    public enum MealSlot { Main, Side, Dessert }
    public MealSlot Slot => food == null ? MealSlot.Main : food.itemId switch
    {
        1037 or 1116 or 1118 or 3017 or 1052 or 3027 or 3039 or 3041 or 3046 => MealSlot.Dessert,
        1128 or 3002 or 3090 or 3011 or 3018 or 3025 or 1051 or 1047 or 1053 or 1002 or
        1046 or 3031 or 3033 or 3037 or 1049 => MealSlot.Side,
        _ => MealSlot.Main
    };

    public string SlotName => Slot switch
    {
        MealSlot.Main => "주요리", MealSlot.Side => "곁들임", _ => "음료·디저트"
    };

    private static (float heal, float stats, float time) Factors(DishGrade grade) => grade switch
    {
        DishGrade.Failed => (.4f, .25f, .5f),
        DishGrade.Low => (.75f, .75f, .8f),
        DishGrade.High => (1.2f, 1.15f, 1.2f),
        DishGrade.Best => (1.5f, 1.3f, 1.5f),
        _ => (1f, 1f, 1f)
    };

    public float Healing(DishGrade grade) => Mathf.RoundToInt(healAmount * Factors(grade).heal);
    public float Duration(DishGrade grade) => Mathf.Max(1, Mathf.RoundToInt(DurationSeconds * Factors(grade).time));
    public StatValues Bonus(DishGrade grade)
    {
        float scale = Factors(grade).stats;
        var result = bonus;
        result.maxHealth = Mathf.RoundToInt(result.maxHealth * scale);
        result.meleeDamage *= scale;
        result.skillDamage *= scale;
        result.defence *= scale;
        result.criticalChance *= scale;
        result.criticalMultiplier *= scale;
        result.moveSpeed *= scale;
        result.attackInterval *= scale;
        return result;
    }

    public StatValues bonus;
}
