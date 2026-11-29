using System.Collections.Generic;
using UnityEngine;

/// 손님이 주문할 요리를 어디에서 고를지 정합니다.
public enum CustomerOrderSource
{
    /// 레시피북에서 해금된 요리만 주문합니다. (플레이어가 만들 수 있는 요리만 나옵니다)
    UnlockedRecipes,
    /// 레시피 데이터베이스의 모든 요리를 주문합니다. (해금 여부를 무시합니다)
    AllRecipes
}

/// 손님 한 명이 요청한 요리 한 건입니다.
public class CustomerOrder
{
    public Item RequestedItem { get; }
    public CookingRecipe Recipe { get; }

    /// 주문을 받은 시각입니다. 2단계의 인내심 계산에서 사용합니다.
    public float OrderedTime { get; }

    /// 주문할 메뉴를 찾지 못해 아무 요리나 받는 주문인지 여부입니다.
    public bool AcceptsAnyDish { get; }

    public Sprite Icon
    {
        get
        {
            if (Recipe != null && Recipe.Icon != null)
            {
                return Recipe.Icon;
            }

            return RequestedItem != null ? RequestedItem.icon : null;
        }
    }

    public string DisplayName
    {
        get
        {
            if (Recipe != null)
            {
                return Recipe.DisplayName;
            }

            if (RequestedItem == null)
            {
                return "아무 요리";
            }

            return string.IsNullOrWhiteSpace(RequestedItem.itemName)
                ? RequestedItem.name
                : RequestedItem.itemName;
        }
    }

    public CustomerOrder(Item requestedItem, CookingRecipe recipe = null, bool acceptsAnyDish = false, float? orderedTime = null)
    {
        RequestedItem = requestedItem;
        Recipe = recipe;
        AcceptsAnyDish = acceptsAnyDish || requestedItem == null;
        OrderedTime = orderedTime ?? Time.time;
    }

    /// 건네받은 아이템이 이 주문을 만족하는지 확인합니다.
    public bool Matches(Item item)
    {
        if (item == null || item.itemType != ItemType.Dish)
        {
            return false;
        }

        if (AcceptsAnyDish)
        {
            return true;
        }

        if (item == RequestedItem)
        {
            return true;
        }

        // 같은 요리를 다른 에셋으로 복제한 경우를 대비해 아이템 ID도 확인합니다.
        return item.itemId > 0 && item.itemId == RequestedItem.itemId;
    }
}

/// 손님이 주문할 요리를 뽑는 곳입니다.
public static class CustomerOrderMenu
{
    private static readonly List<CookingRecipe> recipeCandidates = new List<CookingRecipe>();
    private static readonly List<Item> itemCandidates = new List<Item>();
    private static bool warnedAboutEmptyMenu;
    private static bool warnedAboutNoUnlockedRecipes;

    /// 주문을 하나 만듭니다.
    /// 레시피에서 고르지 못하면 fallbackMenu를 쓰고, 그것도 비어 있으면 아무 요리나 받는 주문이 됩니다.
    public static CustomerOrder CreateRandomOrder(
        CustomerOrderSource source = CustomerOrderSource.UnlockedRecipes,
        IReadOnlyList<Item> fallbackMenu = null)
    {
        CollectRecipeCandidates(source);

        // 해금된 레시피가 하나도 없으면 전체 레시피에서 고릅니다.
        // 이 상태에서는 조리대도 모두 잠겨 있어 어차피 아무것도 만들 수 없고,
        // 주문이 비면 말풍선에 띄울 아이콘조차 없기 때문입니다.
        if (recipeCandidates.Count == 0 && source == CustomerOrderSource.UnlockedRecipes)
        {
            CollectRecipeCandidates(CustomerOrderSource.AllRecipes);

            if (recipeCandidates.Count > 0)
            {
                WarnAboutNoUnlockedRecipes();
            }
        }

        if (recipeCandidates.Count > 0)
        {
            CookingRecipe recipe = recipeCandidates[Random.Range(0, recipeCandidates.Count)];
            return new CustomerOrder(recipe.ResultItem, recipe);
        }

        CollectItemCandidates(fallbackMenu);

        if (itemCandidates.Count > 0)
        {
            Item item = itemCandidates[Random.Range(0, itemCandidates.Count)];
            return new CustomerOrder(item);
        }

        WarnAboutEmptyMenu();
        return new CustomerOrder(null, null, acceptsAnyDish: true);
    }

    private static void CollectRecipeCandidates(CustomerOrderSource source)
    {
        recipeCandidates.Clear();

        RecipeBookManager recipeBook = RecipeBookManager.Instance;

        if (recipeBook == null)
        {
            return;
        }

        if (source == CustomerOrderSource.UnlockedRecipes)
        {
            List<CookingRecipe> unlocked = recipeBook.GetUnlockedRecipes();

            for (int i = 0; i < unlocked.Count; i++)
            {
                AddRecipeCandidate(unlocked[i]);
            }

            return;
        }

        if (recipeBook.Database == null)
        {
            return;
        }

        IReadOnlyList<CookingRecipe> allRecipes = recipeBook.Database.Recipes;

        for (int i = 0; i < allRecipes.Count; i++)
        {
            AddRecipeCandidate(allRecipes[i]);
        }
    }

    private static void AddRecipeCandidate(CookingRecipe recipe)
    {
        if (recipe == null || !recipe.IsValid)
        {
            return;
        }

        Item resultItem = recipe.ResultItem;

        if (resultItem == null || resultItem.itemType != ItemType.Dish)
        {
            return;
        }

        recipeCandidates.Add(recipe);
    }

    private static void CollectItemCandidates(IReadOnlyList<Item> fallbackMenu)
    {
        itemCandidates.Clear();

        if (fallbackMenu == null)
        {
            return;
        }

        for (int i = 0; i < fallbackMenu.Count; i++)
        {
            Item item = fallbackMenu[i];

            if (item == null || item.itemType != ItemType.Dish)
            {
                continue;
            }

            itemCandidates.Add(item);
        }
    }

    private static void WarnAboutNoUnlockedRecipes()
    {
        if (warnedAboutNoUnlockedRecipes)
        {
            return;
        }

        warnedAboutNoUnlockedRecipes = true;

        Debug.LogWarning(
            "[CustomerOrderMenu] 해금된 레시피가 없어 전체 레시피에서 주문을 고릅니다. "
            + "RecipeBookManager의 '전체 레시피 해금' 버튼을 누르면 해금된 요리만 주문합니다.");
    }

    private static void WarnAboutEmptyMenu()
    {
        if (warnedAboutEmptyMenu)
        {
            return;
        }

        warnedAboutEmptyMenu = true;

        Debug.LogWarning(
            "[CustomerOrderMenu] 주문할 요리를 찾지 못했습니다. "
            + "RecipeBookManager와 Recipe Database가 씬에 연결되어 있는지 확인하세요. "
            + "손님은 아무 요리나 받고, 말풍선에는 아이콘이 표시되지 않습니다.");
    }
}
