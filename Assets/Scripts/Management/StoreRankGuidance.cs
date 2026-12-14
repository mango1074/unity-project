using System.Collections.Generic;
using System.Linq;
using UnityEngine;

internal static class StoreRankGuidance
{
    internal static string ProgressHint(DailyReportManager manager)
    {
        var save = GameSaveManager.Instance;
        if (manager == null || save == null || manager.CompletedServiceDays == 0 ||
            !GameplayTestSettings.UsesRestaurantProgression) return null;
        if (manager.RankIndex == 0 && IntroHint(manager) is string hint) return hint;
        var book = RecipeBookManager.Instance;
        if (manager.RankIndex <= 1 && book?.Database != null && save.Discoveries.FirstBossCleared &&
            book.Database.TryGetRecipe("monster_crimson_loin_steak", out var steak) && steak != null &&
            !manager.HasSoldDish(steak.ResultItem)) return EarlyHint(manager, book);
        var store = StoreExpansionManager.Instance;
        if (manager.RankIndex == 1 && store != null && store.NextCookingToolIndex == 2)
        {
            if (store.CurrentStage == 1 && !store.IsConstructionPending)
                return $"오븐 준비 · 증축 조건을 확인하고 2단계 공사를 신청하세요. ({store.GetNextExpansionCost():N0}원)";
            if (store.CurrentStage >= 2 && store.TryGetNextCookingToolInfo(out var name, out int price, out _, out _))
                return $"설비 구매 · {name}을 구매해 새 메뉴를 준비하세요. ({price:N0}원)";
        }
        return null;
    }

    internal static bool HasHunterGear(DiscoveryJournal journal) =>
        journal.HasFoundItem(2100) || journal.HasFoundItem(2103) ||
        journal.HasFoundItem(2106) || journal.HasFoundItem(2109);

    internal static string EarlyHint(DailyReportManager manager, RecipeBookManager book)
    {
        var journal = GameSaveManager.Instance.Discoveries;
        var store = StoreExpansionManager.Instance;
        if (!journal.FirstBossCleared)
            return !HasHunterGear(journal)
                ? "방패좀비의 등껍질과 좀비의 송곳니로 사냥꾼 장비를 준비해 보세요. 장비 없이도 첫 보스에 도전할 수 있어요."
                : "첫 동굴에서 네 차례의 습격을 버틴 뒤 칼 든 좀비를 처치하세요.";
        if (book.Database.TryGetRecipe("monster_crimson_loin_steak", out var steak) && steak != null)
        {
            if (!book.IsUnlocked(steak))
                return RecipeResearch.HasSpecimen(CookingRecipeIngredients.PrimaryIngredient(steak), Object.FindAnyObjectByType<InventoryManager>())
                    ? "개인 방 연구대에서 심홍 등심을 두 가지 방법으로 관찰하세요."
                    : "칼 든 좀비가 떨어뜨린 심홍 등심을 가방에 챙기세요.";
            if (!manager.HasSoldDish(steak.ResultItem))
                return "심홍 스테이크를 오늘의 메뉴에 올리고 도마에서 손질한 심홍 등심을 화로에 구워 판매하세요.";
        }
        if (manager.RankIndex == 0) return "승급 조건 보기에서 동네 맛집까지 남은 조건을 확인하세요.";
        if (store == null) return "경영 메뉴에서 식당 증축과 설비를 확인하세요.";
        if (store.IsConstructionPending && store.CurrentStage == 1) return "다음 날 공사가 끝나면 오븐을 구매할 수 있어요.";
        if (store.CurrentStage == 1 && store.DeliveredDishCount < store.RequiredDeliveryCount)
            return $"첫 증축 · 서로 다른 하급 이상 몬스터 요리를 납품하세요. ({store.DeliveredDishCount}/{store.RequiredDeliveryCount})";
        if (store.CurrentStage == 1) return $"첫 홀 증축을 신청하세요. ({store.GetNextExpansionCost():N0}원)";
        if (!store.IsCookingToolPurchased(2)) return "조리 도구 공방에서 오븐을 구매하세요.";
        if (book.Database.TryGetRecipe("monster_crimson_loin_roast", out var roast) && roast != null && !manager.HasSoldDish(roast.ResultItem))
            return "심홍 통구이를 메뉴에 올리고 심홍 등심을 오븐에 바로 구워 판매하세요.";
        return HasHunterGear(journal) ? "초반 목표 달성! 다음 승급 조건을 확인하세요." : "대장간에서 사냥꾼 장비를 제작해 보세요.";
    }

    internal static string IntroHint(DailyReportManager manager)
    {
        var journal = GameSaveManager.Instance.Discoveries;
        var bag = Object.FindAnyObjectByType<InventoryManager>();
        if (!journal.HasFoundItem(4001))
        {
            int fangs = bag?.items?.Where(s => s?.item?.itemId == 3103).Sum(s => s.count) ?? 0;
            int money = MoneyManager.Instance?.CurrentMoney ?? 0;
            string next = fangs < 2 ? (bag?.ItemHolder?.HeldItem?.itemId == 3103
                    ? "손에 든 송곳니를 가방에 넣으세요." : "동굴에서 좀비를 사냥하세요.")
                : money < 200 ? "버섯구이를 판매하세요." : "마을 대장간에서 추천 흉갑을 만드세요.";
            return $"가방 속 송곳니 {fangs}/2개 · 소지금 {money:N0}/200원 · {next}";
        }
        if (!journal.WoreHunterChest) return "인벤토리에서 견습 사냥꾼 흉갑을 작업복 칸에 장착하세요.";
        if (!journal.DefeatedShield) return "첫 동굴에서 방패좀비를 처치하세요.";
        var book = RecipeBookManager.Instance;
        if (book?.Database == null || !book.Database.TryGetRecipe("monster_carapace_skewer", out var recipe))
            return "레시피북에서 마수살 꼬치를 확인하세요.";
        var meat = CookingRecipeIngredients.PrimaryIngredient(recipe);
        if (!journal.HasFoundItem(3004) || (!book.IsUnlocked(recipe) && !RecipeResearch.HasSpecimen(meat, bag)))
            return "방패좀비가 떨어뜨린 단단한 마수살을 챙기세요.";
        if (!book.IsUnlocked(recipe)) return "개인 방 연구대에서 단단한 마수살을 두 가지 방법으로 관찰하세요.";
        return manager.HasSoldDish(recipe.ResultItem) ? null : "도마에서 마수살을 손질한 뒤 화로에 굽고 오늘의 메뉴로 판매하세요.";
    }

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
        if (manager.BossDishVarieties < target.bossDishVarieties)
            return "달빛 포자 버섯찜과 여왕의 꿀푸딩을 각각 한 번 이상 판매하세요. 보스 재료를 연구하면 배울 수 있어요.";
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
