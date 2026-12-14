using System;
using System.Collections.Generic;
using UnityEngine;

internal static class CookingRecipeIngredients
{
    // The first ingredient enters the normal preparation chain. Extra ingredients
    // are only used by the step that produces the recipe's finished dish.
    internal static bool CanFinish(InventoryManager inventory, CookingRecipe recipe, Item result, Item inventoryInput,
        out string message)
    {
        message = null;
        var available = InventoryStock(inventory);
        foreach (var station in ActiveStations())
            foreach (var ingredient in ExtraIngredients(station.PendingRecipe, station.PendingOutput))
                RemoveStock(available, ingredient.Item, ingredient.Amount);
        if (inventoryInput != null)
        {
            if (Count(available, inventoryInput) == 0)
            {
                message = $"{inventoryInput.itemName}은(는) 다른 조리에 사용 중입니다.";
                return false;
            }
            RemoveStock(available, inventoryInput, 1);
        }
        foreach (var ingredient in ExtraIngredients(recipe, result))
        {
            int count = Count(available, ingredient.Item);
            if (count < ingredient.Amount)
            {
                message = $"추가 재료가 필요합니다. {ingredient.Item.itemName} {ingredient.Amount - count}개 부족";
                return false;
            }
            RemoveStock(available, ingredient.Item, ingredient.Amount);
        }
        return true;
    }

    internal static IEnumerable<ICookingJobStation> ActiveStations()
    {
        foreach (var station in UnityEngine.Object.FindObjectsByType<SliceUI>(FindObjectsInactive.Exclude))
            if (station.isActiveAndEnabled) yield return station;
        foreach (var station in UnityEngine.Object.FindObjectsByType<Stove>(FindObjectsInactive.Exclude))
            if (station.isActiveAndEnabled) yield return station;
        foreach (var station in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Exclude))
            if (station.isActiveAndEnabled) yield return station;
    }

    internal static IEnumerable<RecipeIngredient> ExtraIngredients(CookingRecipe recipe, Item result)
    {
        if (recipe == null || recipe.ResultItem != result) yield break;
        for (int i = 1; i < recipe.Ingredients.Length; i++)
            if (recipe.Ingredients[i]?.Item != null) yield return recipe.Ingredients[i];
    }

    internal static Item PrimaryIngredient(CookingRecipe recipe) =>
        recipe.Steps.Length > 0 ? recipe.Steps[0]?.InputItem : null;

    internal static bool CanCompleteFrom(CookingRecipe recipe, Item input, ISet<ItemProcessType> stations = null)
    {
        if (input == null) return false;
        bool started = false;
        foreach (var step in recipe.Steps)
        {
            if (!started && step?.InputItem != input) continue;
            started = true;
            if (step == null || step.InputItem != input || step.OutputItem == null ||
                (stations != null && !stations.Contains(step.ProcessType)) ||
                !input.TryGetProcessResult(step.ProcessType, out Item output, out CookingRecipe requiredRecipe) ||
                output != step.OutputItem || !RecipeBookManager.IsRecipeAvailable(requiredRecipe)) return false;
            input = output;
        }
        return started && input == recipe.ResultItem;
    }

    internal static Dictionary<Item, int> InventoryStock(InventoryManager inventory)
    {
        var stock = new Dictionary<Item, int>();
        if (inventory != null)
            foreach (var slot in inventory.items)
                if (slot?.item != null && slot.count > 0) AddStock(stock, slot.item, slot.count);
        return stock;
    }

    internal static int Count(Dictionary<Item, int> stock, Item item) =>
        item != null && stock.TryGetValue(item, out int count) ? count : 0;

    internal static void AddStock(Dictionary<Item, int> stock, Item item, int amount = 1)
    {
        if (item != null) stock[item] = Count(stock, item) + amount;
    }

    internal static void RemoveStock(Dictionary<Item, int> stock, Item item, int count)
    {
        if (item != null) stock[item] = Mathf.Max(0, Count(stock, item) - count);
    }

    internal static DishGrade RollResult(CookingRecipe recipe, Item item, bool successful = true)
    {
        if (item == null || item.itemType != ItemType.Dish) return DishGrade.None;
        return recipe != null && RecipeBookManager.Instance != null
            ? RecipeBookManager.Instance.RollGrade(recipe, successful) : DishGrade.Medium;
    }

    internal static bool HasTimingAssist => StoreTraffic.ServiceRank == 0;

    internal static DishGrade PreviewResult(CookingRecipe recipe, DishGrade roll, bool successful = true)
    {
        if (recipe == null || RecipeBookManager.Instance == null) return roll;
        var grade = RecipeBookManager.Instance.PreviewDishGrade(recipe, roll);
        if (!successful || !HasTimingAssist) return grade;
        return grade switch
        {
            DishGrade.Failed => DishGrade.Low,
            DishGrade.Low => DishGrade.Medium,
            _ => grade
        };
    }

    internal static bool TryCollect(
        InventoryManager inventory, CookingRecipe recipe, Item result, DishGrade grade, int adjustment,
        Func<Item, DishGrade, int, bool> receive, out string message)
    {
        if (!TryPlan(inventory, recipe, result, out var plan, out message)) return false;

        if (plan == null)
        {
            if (receive(result, grade, adjustment)) return true;
            message = "결과 아이템을 받을 공간이 없습니다";
            return false;
        }

        var original = inventory.items;
        inventory.items = plan;
        bool delivered = false;
        try
        {
            delivered = receive(result, grade, adjustment);
        }
        finally
        {
            if (!delivered) inventory.items = original;
        }
        if (!delivered)
        {
            message = "결과 아이템을 받을 공간이 없습니다";
            return false;
        }

        inventory.NotifyItemsChanged();
        return true;
    }

    private static bool TryPlan(InventoryManager inventory, CookingRecipe recipe, Item result,
        out List<InventorySlot> plan, out string message)
    {
        plan = null;
        message = null;
        if (recipe == null || recipe.ResultItem != result || recipe.Ingredients.Length < 2) return true;

        var available = new List<InventorySlot>();
        if (inventory != null)
        {
            foreach (var slot in inventory.items)
                if (slot?.item != null && slot.count > 0)
                    available.Add(new InventorySlot
                    {
                        item = slot.item,
                        count = slot.count,
                        dishGrade = slot.dishGrade,
                        priceAdjustment = slot.priceAdjustment
                    });
        }

        foreach (var ingredient in ExtraIngredients(recipe, result))
        {
            int remaining = ingredient.Amount;
            foreach (var slot in available)
            {
                if (slot.item != ingredient.Item || slot.count == 0) continue;
                int used = Math.Min(slot.count, remaining);
                slot.count -= used;
                remaining -= used;
                if (remaining == 0) break;
            }
            if (remaining > 0)
            {
                message = $"추가 재료가 필요합니다. {ingredient.Item.itemName} {remaining}개 부족";
                return false;
            }
        }

        if (inventory == null) return true;
        available.RemoveAll(slot => slot.count == 0);
        plan = available;
        return true;
    }
}
