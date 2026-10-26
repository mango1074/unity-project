// Method body executed by Unity MCP in a fresh, unsaved Play session only.
if (!Application.isPlaying) throw new System.Exception("Play mode required");
var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
System.Action<bool, string> check = (ok, message) => { if (!ok) throw new System.Exception(message); };
var gm = GameSaveManager.Instance;
check(gm != null && !gm.HasSession && !(bool)typeof(GameSaveManager).GetField("startedOnce", flags).GetValue(gm), "Not a fresh temporary session");
// First-session NewGame only clears runtime recipe collections and hides the menu.
// It does not call SaveGame, GameSaveStore.Write, or modify any save slot.
gm.NewGame();
Application.runInBackground = true;
Time.timeScale = 0;
var holder = UnityEngine.Object.FindAnyObjectByType<PlayerFoodHolder>();
var player = Manager.Instance.player;
var inventory = UnityEngine.Object.FindAnyObjectByType<InventoryManager>();
var consumer = player.GetComponent<PlayerFoodConsumer>();
var stats = player.GetComponent<PlayerStats>();
var book = RecipeBookManager.Instance;
var db = book.Database;
var stove = UnityEngine.Object.FindObjectsByType<Stove>(FindObjectsInactive.Include)[0];
var slice = UnityEngine.Object.FindObjectsByType<SliceUI>(FindObjectsInactive.Include)[0];
stove.gameObject.SetActive(true);
slice.gameObject.SetActive(true);
Item discarded;
holder.TryTakeItem(out discarded);
var nightcap = UnityEditor.AssetDatabase.LoadAssetAtPath<Item>("Assets/Data/Items/Ingredients/Monsters/SlimeCore.asset");
player.transform.position = stove.transform.position;
check(holder.TryHoldItem(nightcap), "Cannot hold raw material");
stove.Interact();
stove.OnClick();
check(holder.HeldItem == nightcap && !(bool)typeof(Stove).GetField("isHeating", flags).GetValue(stove), "Locked recipe consumed an ingredient");
typeof(Stove).GetMethod("CancelAndClose", flags).Invoke(stove, null);
holder.TryTakeItem(out discarded);
typeof(RecipeBookManager).GetField("saveAutomatically", flags).SetValue(book, false);
book.TestResetMastery();
book.TestUnlockAllRecipes();
var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<SaveAssetCatalog>(SaveAssetCatalogBuilder.CatalogPath);
var results = new System.Collections.Generic.List<object>();
foreach (var recipe in db.Recipes)
{
    if (recipe == null || recipe.ResultItem == null || recipe.ResultItem.itemId < 3016 || recipe.ResultItem.itemId > 3025) continue;
    check(book.IsUnlocked(recipe), "Test recipe unlock failed: " + recipe.DisplayName);
    check(holder.TryHoldItem(recipe.Ingredients[0].Item), "Hand not empty: " + recipe.DisplayName);
    foreach (var step in recipe.Steps)
    {
        check(holder.HeldItem == step.InputItem, "Wrong step input: " + recipe.DisplayName);
        if (step.ProcessType == ItemProcessType.Slice)
        {
            player.transform.position = slice.transform.position;
            slice.Interact();
            var add = typeof(SliceUI).GetMethod("AddCookingProgress", flags);
            for (int press = 0; press < 50 && holder.HeldItem != step.OutputItem; press++) add.Invoke(slice, null);
            check(holder.HeldItem == step.OutputItem, "Slicing failed: " + recipe.DisplayName);
            slice.StopAllCoroutines();
            typeof(SliceUI).GetField("isShowingCompleteMessage", flags).SetValue(slice, false);
            typeof(SliceUI).GetMethod("CancelAndClose", flags).Invoke(slice, null);
        }
        else if (step.ProcessType == ItemProcessType.Stove)
        {
            player.transform.position = stove.transform.position;
            stove.Interact();
            stove.OnClick();
            check(holder.HeldItem == null, "Stove did not load ingredient: " + recipe.DisplayName);
            typeof(Stove).GetField("currentTemperature", flags).SetValue(stove, (stove.SuccessMinimum + stove.SuccessMaximum) * 0.5f);
            stove.OnClick();
            stove.OnClick();
        }
        else
        {
            TimedCookingStation station = null;
            foreach (var candidate in UnityEngine.Object.FindObjectsByType<TimedCookingStation>(FindObjectsInactive.Include))
                if ((ItemProcessType)typeof(TimedCookingStation).GetField("processType", flags).GetValue(candidate) == step.ProcessType) station = candidate;
            check(station != null, "Missing cooking station");
            station.gameObject.SetActive(true);
            player.transform.position = station.transform.position;
            station.Interact();
            check((bool)typeof(TimedCookingStation).GetMethod("TryStartCooking", flags).Invoke(station, null), "Cooking did not start: " + recipe.DisplayName);
            var action = typeof(TimedCookingStation).GetMethod("HandleCookingAction", flags);
            if ((TimedCookingStyle)typeof(TimedCookingStation).GetField("cookingStyle", flags).GetValue(station) == TimedCookingStyle.FlipThenStop)
            {
                float start = (float)typeof(TimedCookingStation).GetField("flipStart", flags).GetValue(station);
                float end = (float)typeof(TimedCookingStation).GetField("flipEnd", flags).GetValue(station);
                typeof(TimedCookingStation).GetField("cookingProgress", flags).SetValue(station, (start + end) * 0.5f);
                action.Invoke(station, null);
            }
            float successStart = (float)typeof(TimedCookingStation).GetField("successStart", flags).GetValue(station);
            float successEnd = (float)typeof(TimedCookingStation).GetField("successEnd", flags).GetValue(station);
            typeof(TimedCookingStation).GetField("cookingProgress", flags).SetValue(station, (successStart + successEnd) * 0.5f);
            action.Invoke(station, null);
            typeof(TimedCookingStation).GetMethod("PullProcessedItem", flags).Invoke(station, null);
        }
        check(holder.HeldItem == step.OutputItem, "Wrong cooking result: " + recipe.DisplayName);
    }
    Item food = holder.HeldItem;
    DishGrade grade = holder.HeldDishGrade;
    int adjustment = holder.HeldPriceAdjustment;
    int expectedAdjustment = recipe.Steps[recipe.Steps.Length - 1].ProcessType == ItemProcessType.Fry ? 10 : 5;
    check(food == recipe.ResultItem && grade != DishGrade.None && adjustment == expectedAdjustment, "Grade or price adjustment lost: " + recipe.DisplayName);
    string savedId = catalog.GetId(food);
    check(catalog.Resolve(savedId) == food, "Save catalog cannot resolve: " + recipe.DisplayName);
    string price = DishGradeUtility.FormatPrice(food, grade, adjustment);
    check(price.Contains("(+"), "Missing extra-price text: " + recipe.DisplayName);
    check(consumer.TryEatHeldFood(), "Cannot eat: " + recipe.DisplayName);
    check(holder.HeldItem == null && stats.GetRemainingSeconds("Food:" + food.itemId) > 0, "Food effect missing: " + recipe.DisplayName);
    results.Add(new { recipe = recipe.DisplayName, steps = recipe.Steps.Length, grade = grade.ToString(), adjustment = adjustment, price = price, eaten = true, savedId = savedId });
}
UnityEditor.EditorWindow.GetWindow(System.Type.GetType("UnityEditor.GameView,UnityEditor")).Focus();
return new { lockedRecipeGuard = true, completed = results.Count, results = results };
