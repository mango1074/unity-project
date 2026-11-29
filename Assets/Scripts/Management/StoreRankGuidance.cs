using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static class StoreRankGuidance
{
    internal static string NextAction(DailyReportManager manager, StoreRankCatalog.Rank target, float rating)
    {
        bool needsVariety = manager.SoldDishVarieties < target.varieties;
        bool needsHighMonster = manager.HighMonsterVarieties < target.highMonsterVarieties;
        if (needsVariety || needsHighMonster)
        {
            var recipe = RecommendRecipe(manager, needsHighMonster, out bool ready);
            if (recipe != null)
            {
                var service = StoreManager.Instance;
                bool listed = service?.DailyMenu.Contains(recipe) == true;
                string preparation;
                if (!ready) preparation = "레시피북에서 재료를 추적하세요.";
                else if (listed) preparation = service.IsStoreOpen ? "이번 영업에 서빙하세요." : "메뉴를 확정하고 서빙하세요.";
                else preparation = service?.IsStoreOpen == true ? "다음 영업 메뉴에 등록하세요." : "오늘의 메뉴에 등록하세요.";
                if (needsHighMonster) preparation += " 상급 이상으로 만들어 판매하세요.";
                return $"지금 할 일 · {recipe.DisplayName} · {preparation}";
            }
            var store = StoreExpansionManager.Instance;
            var tool = store?.GetCookingTool(store.NextCookingToolIndex);
            if (tool != null && store.GetCookingToolRankLock(store.NextCookingToolIndex) == null)
                return $"지금 할 일 · 경영 NPC에게 {tool.DisplayName}을(를) 구매하고 만들 수 있는 메뉴를 늘리세요.";
            return "지금 할 일 · 사용 중인 도구로 만들 수 있는 레시피를 해금하고 새 메뉴를 판매하세요.";
        }
        if (manager.BestRush < target.rushServes)
            return GameplayTestSettings.UsesRestaurantProgression
                ? "지금 할 일 · 저녁 혼잡 시간(17~20시)에 요리를 미리 준비해 손님 인내심이 절반이 되기 전에 서빙하세요."
                : "지금 할 일 · 점심(11~14시) 또는 저녁(17~20시)에 요리를 미리 준비해 손님 인내심이 절반이 되기 전에 서빙하세요.";
        if (manager.LifetimeSales < target.sales)
            return $"지금 할 일 · 오늘의 메뉴에 판매 가능한 요리를 올려 {target.sales - manager.LifetimeSales}접시 더 서빙하세요.";
        if (rating < target.rating)
            return "지금 할 일 · 자신 있는 요리를 메뉴에 올리고 높은 등급으로 조리해 제때 서빙하세요.";
        if (manager.CompletedServiceDays < target.days)
            return $"지금 할 일 · 메뉴를 확정하고 {target.days - manager.CompletedServiceDays}일 더 영업한 뒤 정산을 마치세요.";
        return "현재 승급 조건을 달성했어요. 경영 탭에서 해금 보상을 확인하세요.";
    }

    internal static string ToolRequirement(ItemProcessType process)
    {
        var store = StoreExpansionManager.Instance;
        for (int i = 0; store != null && i < store.CookingToolCount; i++)
        {
            var tool = store.GetCookingTool(i);
            if (tool?.ToolRoot == null) continue;
            foreach (var component in tool.ToolRoot.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!(component is ICookingJobStation station) || station.JobProcess != process) continue;
                string rank = store.GetCookingToolRankLock(i);
                return rank == null ? "경영 NPC의 설비 구매에서 설치" : $"{rank} 랭크에서 해금";
            }
        }
        return "도구 설치 필요";
    }

    private static CookingRecipe RecommendRecipe(DailyReportManager manager, bool highMonster, out bool ready)
    {
        ready = false;
        var book = RecipeBookManager.Instance;
        if (book?.Database == null) return null;
        var stations = new HashSet<ItemProcessType>();
        foreach (var station in CookingRecipeIngredients.ActiveStations()) stations.Add(station.JobProcess);
        var inventory = Object.FindAnyObjectByType<InventoryManager>();
        var materials = CookingRecipeIngredients.InventoryStock(inventory);
        var sources = Object.FindAnyObjectByType<RecipeBookUI>(FindObjectsInactive.Include)?.IngredientSources;
        var held = inventory?.ItemHolder?.HeldItem;
        CookingRecipe bestReady = null;
        CookingRecipe bestAfterGathering = null;
        foreach (var recipe in book.Database.Recipes)
        {
            if (!StoreManager.IsMenuRecipe(recipe) || (highMonster
                ? manager.HasSoldHighMonsterDish(recipe.ResultItem) ||
                    StoreExpansionManager.Instance?.IsRankMonsterDish(recipe.ResultItem.itemId) != true
                : manager.HasSoldDish(recipe.ResultItem))) continue;

            if (!highMonster && (held == recipe.ResultItem ||
                CookingRecipeIngredients.Count(materials, recipe.ResultItem) > 0))
            {
                ready = true;
                return recipe;
            }

            var input = CookingRecipeIngredients.PrimaryIngredient(recipe);
            if (!CookingRecipeIngredients.CanCompleteFrom(recipe, input, stations)) continue;
            bool hasInput = held == input || CookingRecipeIngredients.Count(materials, input) > 0;
            if (hasInput && CookingRecipeIngredients.CanFinish(inventory, recipe, recipe.ResultItem,
                held == input ? null : input, out _))
            {
                if (bestReady == null || recipe.Steps.Length < bestReady.Steps.Length) bestReady = recipe;
            }
            else if ((bestAfterGathering == null || recipe.Steps.Length < bestAfterGathering.Steps.Length) &&
                HasIngredientSources(recipe, sources, materials, held))
                bestAfterGathering = recipe;
        }
        ready = bestReady != null;
        return bestReady ?? bestAfterGathering;
    }

    private static bool HasIngredientSources(CookingRecipe recipe, RecipeIngredientSources sources,
        Dictionary<Item, int> materials, Item held)
    {
        foreach (var ingredient in recipe.Ingredients)
        {
            int heldCount = ingredient.Item == held ? 1 : 0;
            if (CookingRecipeIngredients.Count(materials, ingredient.Item) + heldCount >= ingredient.Amount) continue;
            if (sources == null || sources.GetLocations(ingredient.Item).Count == 0) return false;
        }
        return true;
    }
}
