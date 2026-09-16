using UnityEngine;

[CreateAssetMenu(menuName = "Combat/Food Buff", fileName = "FoodBuff")]
public class FoodBuffData : ScriptableObject
{
    public Item food;
    [Min(0)] public float healAmount;
    [Min(1)] public float duration = 60;
    public StatValues bonus;
}
