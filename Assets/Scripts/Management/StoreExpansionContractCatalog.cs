using System;
using UnityEngine;

public enum ExpansionDeliveryKind { AnyDish, DifferentMonsterDishes, SpecificDish }

[Serializable]
public sealed class StoreExpansionContract
{
    [Min(2)] public int targetStage;
    public string title;
    public ExpansionDeliveryKind deliveryKind;
    [Min(1)] public int dishCount = 1;
    public DishGrade minimumGrade = DishGrade.Low;
    public Item specificDish;
    [Range(0f, 10f)] public float minimumRating;
    [Min(0)] public int minimumRatingSamples;
    [Min(0)] public int minimumRank;
    [Range(0, 3)] public int requiredRegions;
}

[CreateAssetMenu(menuName = "Management/Expansion Contracts")]
public sealed class StoreExpansionContractCatalog : ScriptableObject
{
    public StoreExpansionContract[] contracts = Array.Empty<StoreExpansionContract>();
    public Item[] dishes = Array.Empty<Item>();
    public Item[] monsterDishes = Array.Empty<Item>();

    public StoreExpansionContract Find(int stage)
    {
        foreach (var contract in contracts)
            if (contract != null && contract.targetStage == stage) return contract;
        return null;
    }

    public Item FindDish(int id)
    {
        foreach (var dish in dishes)
            if (dish != null && dish.itemId == id) return dish;
        return null;
    }

    public bool Accepts(StoreExpansionContract contract, Item dish, DishGrade grade)
    {
        if (contract == null || dish == null || dish.itemType != ItemType.Dish ||
            grade < contract.minimumGrade || grade > DishGrade.Best) return false;
        if (contract.deliveryKind == ExpansionDeliveryKind.SpecificDish) return dish == contract.specificDish;
        if (contract.deliveryKind == ExpansionDeliveryKind.DifferentMonsterDishes)
            return Array.IndexOf(monsterDishes, dish) >= 0;
        return Array.IndexOf(dishes, dish) >= 0;
    }
}
