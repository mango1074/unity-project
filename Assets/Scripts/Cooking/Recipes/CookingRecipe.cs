using System;
using UnityEngine;

[Serializable]
public class RecipeIngredient
{
    [SerializeField] private Item item;
    [Min(1)]
    [SerializeField] private int amount = 1;

    public Item Item => item;
    public int Amount => Mathf.Max(1, amount);
}

[Serializable]
public class CookingRecipeStep
{
    [SerializeField] private Item inputItem;
    [SerializeField] private ItemProcessType processType;
    [SerializeField] private Item outputItem;

    public Item InputItem => inputItem;
    public ItemProcessType ProcessType => processType;
    public Item OutputItem => outputItem;
}

[CreateAssetMenu(fileName = "New Cooking Recipe", menuName = "Cooking/Recipe")]
public class CookingRecipe : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string recipeId;
    [SerializeField] private string displayName;
    [TextArea(2, 5)]
    [SerializeField] private string description;
    [SerializeField] private Sprite icon;

    [Header("Result")]
    [SerializeField] private Item resultItem;
    [SerializeField] private RecipeIngredient[] ingredients;
    [SerializeField] private CookingRecipeStep[] steps;

    [Header("Unlock")]
    [Tooltip("체크하면 새 게임에서도 처음부터 알고 있는 레시피가 됩니다.")]
    [SerializeField] private bool unlockedByDefault;

    public string RecipeId => recipeId;
    public string DisplayName => string.IsNullOrWhiteSpace(displayName)
        ? (resultItem != null ? resultItem.itemName : name)
        : displayName;
    public string Description => description;
    public Sprite Icon => icon != null ? icon : (resultItem != null ? resultItem.icon : null);
    public Item ResultItem => resultItem;
    public RecipeIngredient[] Ingredients => ingredients ?? Array.Empty<RecipeIngredient>();
    public CookingRecipeStep[] Steps => steps ?? Array.Empty<CookingRecipeStep>();
    public bool UnlockedByDefault => unlockedByDefault;
    public bool IsValid => !string.IsNullOrWhiteSpace(recipeId) && resultItem != null;

    private void OnValidate()
    {
        recipeId = recipeId == null ? string.Empty : recipeId.Trim();
    }
}
