using System;
using System.Collections.Generic;

internal static class CookingRecipeIngredients
{
    // The first ingredient enters the normal preparation chain. Extra ingredients
    // are only used by the step that produces the recipe's finished dish.
    internal static bool CanFinish(InventoryManager inventory, CookingRecipe recipe, Item result, out string message) =>
        TryPlan(inventory, recipe, result, out _, out message);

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

        for (int i = 1; i < recipe.Ingredients.Length; i++)
        {
            var ingredient = recipe.Ingredients[i];
            if (ingredient?.Item == null) continue;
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
