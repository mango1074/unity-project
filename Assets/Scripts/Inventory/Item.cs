using UnityEngine;

[System.Serializable]
public class ItemProcessResult
{
    public ItemProcessType processType;
    public Item resultItem;
    [Tooltip("이 가공 결과를 만들기 위해 필요한 레시피입니다. 비워 두면 항상 만들 수 있습니다.")]
    public CookingRecipe requiredRecipe;
    public CookingProcessSettings workload = new CookingProcessSettings();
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
    [SerializeField] private CookingRecipe recipeToUnlock;
    public CookingRecipe RecipeToUnlock => recipeToUnlock;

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
    public EquipmentRarity equipmentRarity;
    public EquipmentDiscipline equipmentDiscipline;
    [Tooltip("착용 외형의 천/금속 색입니다. 장신구는 표시하지 않습니다.")]
    public Color equipmentTint = Color.white;
    [Tooltip("착용할 때 덧그릴 그림입니다. 비우면 아이템 아이콘을 사용합니다.")]
    public Sprite equipmentVisualSprite;
    public Vector2 equipmentVisualOffset;
    public Vector2 equipmentVisualScale = Vector2.one;
    public float defenceBonus;
    [Tooltip("추가 장비 능력치입니다. 방어력은 기존 Defence Bonus와 합산됩니다.")]
    public StatValues equipmentBonus;
    public EquipmentUtilityBonus equipmentUtility;

    // 강화품은 원본 에셋을 수정하지 않는 런타임 변형입니다.
    [SerializeField, HideInInspector] internal Item enhancementBase;
    [SerializeField, HideInInspector] internal int enhancementLevel;

    [Header("Processing")]
    [SerializeField] private ItemProcessResult[] processResults;

    public CookingProcessSettings GetCookingSettings(ItemProcessType process)
    {
        if (processResults != null)
            foreach (var result in processResults)
                if (result != null && result.processType == process)
                    return result.workload ?? new CookingProcessSettings();
        return new CookingProcessSettings();
    }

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

