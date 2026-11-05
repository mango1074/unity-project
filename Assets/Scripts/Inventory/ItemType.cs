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
    Head = 0,
    Chest = 1,
    // Index 2 retains the old third equipment slot for save compatibility.
    Accessory = 2,
    Feet = 3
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
