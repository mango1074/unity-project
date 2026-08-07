using UnityEngine;

[System.Serializable]
public class ItemProcessResult
{
    public ItemProcessType processType;
    public Item resultItem;
}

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

    [Header("Processing")]
    [SerializeField] private ItemProcessResult[] processResults;

    public bool TryGetProcessResult(ItemProcessType processType, out Item resultItem)
    {
        resultItem = null;

        if (processResults == null)
        {
            return false;
        }

        foreach (ItemProcessResult processResult in processResults)
        {
            if (processResult == null || processResult.processType != processType)
            {
                continue;
            }

            resultItem = processResult.resultItem;
            return resultItem != null;
        }

        return false;
    }
}
