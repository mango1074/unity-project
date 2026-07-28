using UnityEngine;

[CreateAssetMenu(fileName = "New Item", menuName = "Inventory/Item")]
public class Item : ScriptableObject
{
    [Header("Main Info")]
    public ItemType itemType;
    public int itemId;
    public string itemName;

    [TextArea(3, 5)]
    public string description;

    public Sprite icon;

    [Header("Item Effect")]
    public ItemEffectType effectType;
    public int price;
    public float heal;
    public float effectRate;
}
