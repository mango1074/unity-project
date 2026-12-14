using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class StoreMenuServiceSave
{
    public bool intakePaused;
    public int openHour, closeHour, lastServiceDate;

    internal bool HasScheduledHours => openHour >= 0 && openHour < closeHour && closeHour <= 24;
    internal bool IsScheduleValid => lastServiceDate >= 0 && ((openHour == 0 && closeHour == 0) || HasScheduledHours);
    public List<StoreMenuBatchSave> batches = new List<StoreMenuBatchSave>();
}

[Serializable]
public sealed class StoreMenuBatchSave
{
    public string recipeId;
    public int limit, sold;
}

public partial class StoreManager
{
    internal const int MaxPortionLimit = 999;
    private sealed class MenuBatch
    {
        internal int Limit, Sold, Pending;
    }

    internal struct MenuSupply
    {
        internal int Prepared, InProgress, Raw, Limit, Sold, Pending, Available;
        internal string Blocker;
    }

    private readonly Dictionary<CookingRecipe, MenuBatch> menuBatches = new Dictionary<CookingRecipe, MenuBatch>();

    private MenuBatch BatchFor(CookingRecipe recipe)
    {
        if (!menuBatches.TryGetValue(recipe, out var batch))
        {
            batch = new MenuBatch();
            menuBatches.Add(recipe, batch);
        }
        return batch;
    }

    internal void ChangePortionLimit(CookingRecipe recipe, int change)
    {
        if (!CanEditDailyMenu || !dailyMenu.Contains(recipe)) return;
        var batch = BatchFor(recipe);
        batch.Limit = Mathf.Clamp(batch.Limit + change, 0, MaxPortionLimit);
        DailyMenuConfirmed = false;
    }

    internal void ReserveMenuOrder(CookingRecipe recipe)
    {
        BatchFor(recipe).Pending++;
    }

    internal void FinishMenuOrder(CookingRecipe recipe, bool sold)
    {
        var batch = BatchFor(recipe);
        batch.Pending = Mathf.Max(0, batch.Pending - 1);
        if (sold) batch.Sold++;
    }

    private void ResetMenuSales(int day, int month, Season season, int year)
    {
        if (UsesDailyMenu) ClearMenuConfirmation();
        if (DailyReportManager.Instance?.IsDayInProgress != true) ClearSoldCounts();
    }

    internal void ClearPreviousDaySales()
    {
        if (lastServiceDate != CurrentServiceDate) ClearSoldCounts();
    }

    private void ClearSoldCounts()
    {
        foreach (var batch in menuBatches.Values) batch.Sold = 0;
    }

    internal StoreMenuServiceSave CaptureMenuService()
    {
        if (!UsesDailyMenu) return null;
        var data = new StoreMenuServiceSave
        {
            intakePaused = IsOrderIntakePaused,
            openHour = scheduledOpenHour ?? openHour, closeHour = scheduledCloseHour ?? closeHour, lastServiceDate = lastServiceDate
        };
        foreach (var pair in menuBatches)
        {
            if (pair.Value.Limit == 0 && pair.Value.Sold == 0) continue;
            data.batches.Add(new StoreMenuBatchSave
            {
                recipeId = pair.Key.RecipeId, limit = pair.Value.Limit, sold = pair.Value.Sold
            });
        }
        return data;
    }

    private void RestoreMenuService(StoreMenuServiceSave data)
    {
        menuBatches.Clear();
        scheduledOpenHour = data?.HasScheduledHours == true ? data.openHour : (int?)null;
        scheduledCloseHour = data?.HasScheduledHours == true ? data.closeHour : (int?)null;
        lastServiceDate = data?.lastServiceDate ?? 0;
        SetRestoredOrderIntakePause(data?.intakePaused == true);
        var database = RecipeBookManager.Instance?.Database;
        if (data == null || database == null) return;
        if (data.batches == null) return;
        foreach (var record in data.batches)
        {
            if (record == null || !database.TryGetRecipe(record.recipeId, out var recipe) || !IsMenuRecipe(recipe)) continue;
            var batch = BatchFor(recipe);
            batch.Limit = Mathf.Clamp(record.limit, 0, MaxPortionLimit);
            batch.Sold = Mathf.Max(0, record.sold);
        }
    }

    internal Dictionary<CookingRecipe, MenuSupply> GetMenuSupply()
    {
        var stations = new HashSet<ItemProcessType>();
        var jobs = new List<ICookingJobStation>();
        foreach (var station in CookingRecipeIngredients.ActiveStations())
        {
            stations.Add(station.JobProcess);
            if (station.PendingOutput != null) jobs.Add(station);
        }

        var inventory = FindAnyObjectByType<InventoryManager>();
        var materials = CookingRecipeIngredients.InventoryStock(inventory);
        var prepared = new Dictionary<Item, int>();
        var inProgress = new Dictionary<Item, int>();
        var intermediates = new Dictionary<Item, int>();
        // Consume claimed ingredients from the estimate once, before counting each job's output.
        foreach (var job in jobs)
        {
            var extras = GetExtras(job.PendingRecipe, job.PendingOutput);
            if (!UseExtras(materials, extras)) continue;
            var output = job.PendingOutput;
            var stock = output.itemType != ItemType.Dish ? intermediates : job.HasCompletedOutput ? prepared : inProgress;
            CookingRecipeIngredients.AddStock(stock, output);
        }
        foreach (var pair in materials)
            if (pair.Key.itemType == ItemType.Dish) CookingRecipeIngredients.AddStock(prepared, pair.Key, pair.Value);

        var player = Manager.Instance != null ? Manager.Instance.player : null;
        var holder = player != null ? player.GetComponentInChildren<PlayerFoodHolder>() : null;
        Item held = holder?.HeldItem;
        AddPrepared(prepared, held);
        AddPrepared(prepared, holder?.TrayDish?.item);
        var expansion = StoreExpansionManager.Instance;
        if (Staff?.Counter is TableSlot counter && counter.isActiveAndEnabled) AddPrepared(prepared, counter.CurrentItem);
        if (expansion != null)
        {
            foreach (var table in expansion.GetAvailableTableSlots())
                if (table != null && table.isActiveAndEnabled) AddPrepared(prepared, table.CurrentItem);
        }

        var supply = new Dictionary<CookingRecipe, MenuSupply>(dailyMenu.Count);
        foreach (var recipe in dailyMenu)
        {
            var portions = new Dictionary<Item, int>(materials);
            var remainingIntermediates = new Dictionary<Item, int>(intermediates);
            Item remainingHeld = held;
            // Other orders first use their prepared and in-progress dishes, then claim their actual recipe inputs.
            foreach (var pair in menuBatches)
            {
                if (pair.Key == recipe || pair.Value.Pending == 0) continue;
                var item = pair.Key.ResultItem;
                int needed = Mathf.Max(0, pair.Value.Pending - CookingRecipeIngredients.Count(prepared, item) -
                    CookingRecipeIngredients.Count(inProgress, item));
                if (needed > 0)
                    CountPortions(pair.Key, portions, remainingIntermediates, ref remainingHeld, stations, needed);
            }

            var batch = BatchFor(recipe);
            int finished = CookingRecipeIngredients.Count(prepared, recipe.ResultItem);
            int cooking = CookingRecipeIngredients.Count(inProgress, recipe.ResultItem);
            int raw = CountPortions(recipe, portions, remainingIntermediates, ref remainingHeld, stations);
            int available = Mathf.Max(0, finished + cooking + raw - batch.Pending);
            if (batch.Limit > 0)
                available = Mathf.Min(available, Mathf.Max(0, batch.Limit - batch.Sold - batch.Pending));
            supply.Add(recipe, new MenuSupply
            {
                Prepared = finished, InProgress = cooking, Raw = raw, Pending = batch.Pending,
                Sold = batch.Sold, Limit = batch.Limit, Available = available,
                Blocker = raw == 0 ? MissingStation(recipe, stations) : null
            });
        }
        return supply;
    }

    private static void AddPrepared(Dictionary<Item, int> stock, Item item)
    {
        if (item != null && item.itemType == ItemType.Dish) CookingRecipeIngredients.AddStock(stock, item);
    }

    private static Dictionary<Item, int> GetExtras(CookingRecipe recipe, Item output)
    {
        var extras = new Dictionary<Item, int>();
        foreach (var ingredient in CookingRecipeIngredients.ExtraIngredients(recipe, output))
            CookingRecipeIngredients.AddStock(extras, ingredient.Item, ingredient.Amount);
        return extras;
    }

    private static bool UseExtras(Dictionary<Item, int> materials, Dictionary<Item, int> extras)
    {
        foreach (var pair in extras)
            if (CookingRecipeIngredients.Count(materials, pair.Key) < pair.Value) return false;
        foreach (var pair in extras)
            CookingRecipeIngredients.RemoveStock(materials, pair.Key, pair.Value);
        return true;
    }

    private static int CountPortions(CookingRecipe recipe, Dictionary<Item, int> inventory,
        Dictionary<Item, int> intermediates, ref Item held, ISet<ItemProcessType> stations, int limit = int.MaxValue)
    {
        var extras = GetExtras(recipe, recipe.ResultItem);
        int portions = 0;
        var counted = new HashSet<Item>();
        // Use later ingredients first so a reserved order doesn't consume raw stock other recipes could still use.
        for (int i = recipe.Steps.Length - 1; i >= 0 && portions < limit; i--)
        {
            var input = recipe.Steps[i]?.InputItem;
            if (input == null || input.itemType == ItemType.Dish || !counted.Add(input) ||
                !CookingRecipeIngredients.CanCompleteFrom(recipe, input, stations)) continue;

            int outsideInventory = CookingRecipeIngredients.Count(intermediates, input) + (held == input ? 1 : 0);
            int insideInventory = CookingRecipeIngredients.Count(inventory, input);
            int outsidePortions = CountFromStock(inventory, extras, input, false, Math.Min(limit - portions, outsideInventory));
            if (held == input && outsidePortions > 0)
            {
                held = null;
                CookingRecipeIngredients.RemoveStock(intermediates, input, outsidePortions - 1);
            }
            else
            {
                CookingRecipeIngredients.RemoveStock(intermediates, input, outsidePortions);
            }
            portions += outsidePortions;
            portions += CountFromStock(inventory, extras, input, true, Math.Min(limit - portions, insideInventory));
        }
        return portions;
    }

    private static int CountFromStock(Dictionary<Item, int> stock, Dictionary<Item, int> extras,
        Item primary, bool primaryInInventory, int limit)
    {
        if (limit <= 0) return 0;
        int primaryCost = (primaryInInventory ? 1 : 0) + CookingRecipeIngredients.Count(extras, primary);
        int portions = primaryCost > 0 ? Math.Min(limit, CookingRecipeIngredients.Count(stock, primary) / primaryCost) : limit;
        foreach (var pair in extras)
            if (pair.Key != primary) portions = Math.Min(portions, CookingRecipeIngredients.Count(stock, pair.Key) / pair.Value);

        if (primaryInInventory) CookingRecipeIngredients.RemoveStock(stock, primary, portions);
        foreach (var pair in extras)
            CookingRecipeIngredients.RemoveStock(stock, pair.Key, portions * pair.Value);
        return portions;
    }

    private static string MissingStation(CookingRecipe recipe, ISet<ItemProcessType> stations)
    {
        foreach (var step in recipe.Steps)
        {
            if (step == null || stations.Contains(step.ProcessType)) continue;
            return step.ProcessType switch
            {
                ItemProcessType.Slice => "도마 필요",
                ItemProcessType.Stove => "화로 필요",
                ItemProcessType.Oven => "오븐 필요",
                ItemProcessType.Fry => "프라이팬 필요",
                ItemProcessType.Boil => "냄비 필요",
                _ => "조리 도구 필요"
            };
        }
        return null;
    }
}
