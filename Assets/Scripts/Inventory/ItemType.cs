public enum ItemType
{
    Ingredient,
    PreparedIngredient,
    Dish,
    Consumable,
    Equipment
}

public enum EquipmentSlotType
{
    Head,
    Chest,
    Legs,
    Feet
}

public enum ItemEffectType
{
    None,
    Sell,
    Heal,
    SpeedBoost,
    Shield
}

public enum ItemProcessType
{
    Slice = 0,
    Stove = 1,
    Oven = 2,
    Fry = 3,
    Boil = 4
}

public enum ItemHeatProfile
{
    SteadyRise,
    Cooling,
    Accelerating,
    Decelerating
}
