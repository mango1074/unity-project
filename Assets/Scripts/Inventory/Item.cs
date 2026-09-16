using UnityEngine;

[System.Serializable]
public class ItemProcessResult
{
    public ItemProcessType processType;
    public Item resultItem;
    [Tooltip("이 가공 결과를 만들기 위해 필요한 레시피입니다. 비워 두면 항상 만들 수 있습니다.")]
    public CookingRecipe requiredRecipe;
}

[CreateAssetMenu(fileName = "New Item", menuName = "Inventory/Item")]
public class Item : ScriptableObject
{
    [Header("Main Info")]
    public ItemType itemType;
    [Min(0)]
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

    [Header("Cooking")]
    [Tooltip("가열할 때 온도가 변하는 방식을 정합니다. 아이템 ID와는 별개의 설정입니다.")]
    public ItemHeatProfile heatProfile;

    [Header("Equipment")]
    [Tooltip("itemType가 Equipment일 때 장착되는 부위입니다.")]
    public EquipmentSlotType equipmentSlot;
    public float defenceBonus;
    [Tooltip("추가 장비 능력치입니다. 방어력은 기존 Defence Bonus와 합산됩니다.")]
    public StatValues equipmentBonus;

    [Header("Processing")]
    [SerializeField] private ItemProcessResult[] processResults;

    [Header("Quality")]
    [Tooltip("이 요리가 손님에게 서빙되었을 때 가게 평점에 반영되는 품질 등급입니다.")]
    public DishQuality quality = DishQuality.Good;

    public bool TryGetProcessResult(ItemProcessType processType, out Item resultItem)
    {
        return TryGetProcessResult(processType, out resultItem, out _);
    }

    public bool TryGetProcessResult(
        ItemProcessType processType,
        out Item resultItem,
        out CookingRecipe requiredRecipe)
    {
        resultItem = null;
        requiredRecipe = null;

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
            requiredRecipe = processResult.requiredRecipe;
            return resultItem != null;
        }

        return false;
    }
}
