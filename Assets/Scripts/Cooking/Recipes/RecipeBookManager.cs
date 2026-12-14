using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[DefaultExecutionOrder(-100)]
[DisallowMultipleComponent]
public partial class RecipeBookManager : MonoBehaviour
{
    [Serializable]
    private class RecipeBookSaveData
    {
        public List<string> unlockedRecipeIds = new List<string>();
        public List<RecipeMasterySaveData> recipeMasteries = new List<RecipeMasterySaveData>();
        public string trackedRecipeId;
        public RecipeResearchProgress research;
    }

    [Serializable]
    private class RecipeMasterySaveData
    {
        public string recipeId;
        public float mastery;
        public int cookCount;
    }

    public static RecipeBookManager Instance { get; private set; }

    [SerializeField] private RecipeDatabase recipeDatabase;
    [SerializeField] private bool requireRecipeUnlockItems;
    [Tooltip("두루마리 없이 처음부터 알고 있는 레시피입니다.")]
    [SerializeField] private List<CookingRecipe> starterRecipes = new List<CookingRecipe>();
    [SerializeField] private string saveFileName = "recipe-book.json";
    [SerializeField] private bool saveAutomatically = true;
    [Min(0.1f)]
    [SerializeField] private float masteryGainPerDish = 5f;

    private readonly HashSet<string> unlockedRecipeIds = new HashSet<string>();
    private string trackedRecipeId;
#if UNITY_EDITOR
    [SerializeField, HideInInspector] private bool resetMasteryOnPlay;
    private bool testMasterySessionActive;
    // 테스트 중 Save()가 호출되어도 원래 숙련도를 덮어쓰지 않습니다.
    private List<RecipeMasterySaveData> savedMasteriesBeforeTest;
    public bool IsTestMasterySession => testMasterySessionActive;

    // 테스트 해금은 Save()가 저장하는 실제 획득 목록과 분리합니다.
    private readonly HashSet<string> testUnlockedRecipeIds = new HashSet<string>();
#endif
    private readonly Dictionary<string, RecipeMasterySaveData> masteryByRecipeId =
        new Dictionary<string, RecipeMasterySaveData>();

    public event Action<CookingRecipe> RecipeUnlocked;
    public event Action RecipeBookChanged;

    public RecipeDatabase Database => recipeDatabase;
    internal bool RequiresRecipeUnlockItems => requireRecipeUnlockItems;
    internal Item RankSpecimen(CookingRecipe recipe)
    {
        if (recipe == null || IsUnlocked(recipe) || !RequiresResearch(recipe) ||
            DailyReportManager.Instance?.EarnedMenu(recipe) != true) return null;
        foreach (var part in recipe.Ingredients)
            if (RecipeResearch.Includes(part?.Item)) return part.Item;
        return null;
    }

    public CookingRecipe TrackedRecipe => recipeDatabase != null &&
        recipeDatabase.TryGetRecipe(trackedRecipeId, out var recipe) && (IsUnlocked(recipe) || IsTrialRecipe(recipe) || RankSpecimen(recipe) != null) ? recipe : null;
    private string SavedTrackedRecipeId => unlockedRecipeIds.Contains(trackedRecipeId) ||
        research.IsApproved(trackedRecipeId) || TrackedRecipe != null ? trackedRecipeId : null;

    internal void ToggleTrackedRecipe(CookingRecipe recipe)
    {
        if (!IsUnlocked(recipe) && !IsTrialRecipe(recipe) && RankSpecimen(recipe) == null) return;
        trackedRecipeId = trackedRecipeId == recipe.RecipeId ? null : recipe.RecipeId;
        if (saveAutomatically) Save();
    }

    internal void TrackRecipe(CookingRecipe recipe)
    {
        if ((!IsUnlocked(recipe) && !IsTrialRecipe(recipe)) || trackedRecipeId == recipe.RecipeId) return;
        trackedRecipeId = recipe.RecipeId;
        if (saveAutomatically) Save();
    }

    public string SavePath => Path.Combine(Application.persistentDataPath, saveFileName);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        if (GameSaveManager.Instance == null) Load();
        AddDefaultRecipes();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    internal static int KitchenRank(CookingRecipe recipe) => !GameplayTestSettings.UsesRestaurantProgression ? 0 :
        recipe?.ResultItem?.itemId switch
        {
            3035 or 3041 or 3045 or 3046 => 2,
            1039 or 1050 => 3,
            _ => 0
        };

    internal static string KitchenLock(CookingRecipe recipe)
    {
        int required = KitchenRank(recipe);
        var reports = DailyReportManager.Instance;
        return reports != null && reports.RankIndex < required ? reports.RankTitle(required) + " 필요" : null;
    }

    private static bool SuppliedWithTool(CookingRecipe recipe)
    {
        if (!GameplayTestSettings.UsesRestaurantProgression || recipe?.ResultItem == null) return false;
        int tool = recipe.ResultItem.itemId switch
        {
            1041 => 1, 1051 => 2, 1047 => 3, 1053 or 1002 or 1046 => 4, _ => -1
        };
        var store = StoreExpansionManager.Instance;
        return tool >= 0 && store != null && store.IsCookingToolPurchased(tool) &&
            (tool != 1 || store.IsCookingToolPurchased(0));
    }

    internal void RefreshKitchenUnlocks()
    {
        if (!GameplayTestSettings.UsesRestaurantProgression || recipeDatabase == null) return;
        foreach (var dish in recipeDatabase.Recipes)
        {
            if (dish == null || !dish.IsValid || unlockedRecipeIds.Contains(dish.RecipeId)) continue;
            if (SuppliedWithTool(dish) || (KitchenRank(dish) > 0 && KitchenLock(dish) == null && HasResearchedIngredient(dish)))
                UnlockRecipe(dish);
        }
    }

    public bool IsUnlocked(CookingRecipe recipe)
    {
        if (!IsListedRecipe(recipe)) return false;
#if UNITY_EDITOR
        if (recipe != null && testUnlockedRecipeIds.Contains(recipe.RecipeId))
        {
            return true;
        }
#endif
        return recipe != null && unlockedRecipeIds.Contains(recipe.RecipeId);
    }

#if UNITY_EDITOR
    public void TestUnlockRecipe(CookingRecipe recipe)
    {
        if (!Application.isPlaying || recipe == null || !recipe.IsValid)
            return;

        if (testUnlockedRecipeIds.Add(recipe.RecipeId))
            RecipeBookChanged?.Invoke();
    }

    [ContextMenu("Test/Unlock All Recipes (Play Mode)")]
    public void TestUnlockAllRecipes()
    {
        if (!Application.isPlaying || recipeDatabase == null)
            return;

        foreach (CookingRecipe recipe in recipeDatabase.Recipes)
        {
            if (recipe != null && recipe.IsValid)
                testUnlockedRecipeIds.Add(recipe.RecipeId);
        }

        RecipeBookChanged?.Invoke();
    }

    public void TestClearRecipeUnlocks()
    {
        if (!Application.isPlaying)
            return;

        testUnlockedRecipeIds.Clear();
        RecipeBookChanged?.Invoke();
    }

    [ContextMenu("Test/Reset Mastery (This Play Only)")]
    public void TestResetMastery()
    {
        if (!Application.isPlaying)
            return;

        if (!testMasterySessionActive)
        {
            // 딕셔너리를 비운 뒤 요리하면 새 데이터가 생성되므로 이 목록은 바뀌지 않습니다.
            savedMasteriesBeforeTest = new List<RecipeMasterySaveData>(masteryByRecipeId.Values);
            testMasterySessionActive = true;
        }

        masteryByRecipeId.Clear();
        RecipeBookChanged?.Invoke();
    }
#endif

    public bool UnlockRecipe(CookingRecipe recipe)
    {
        if (KitchenLock(recipe) != null) return false;
        if (GameplayTestSettings.UsesRestaurantProgression && IsResearchRecipe(recipe) && !HasResearchedIngredient(recipe))
            return false;
        if (!IsListedRecipe(recipe) || !recipe.IsValid || !unlockedRecipeIds.Add(recipe.RecipeId))
        {
            return false;
        }

        if (saveAutomatically)
        {
            Save();
        }

        RecipeUnlocked?.Invoke(recipe);
        RecipeBookChanged?.Invoke();
        return true;
    }

    public List<CookingRecipe> GetUnlockedRecipes()
    {
        List<CookingRecipe> result = new List<CookingRecipe>();

        if (recipeDatabase == null)
        {
            return result;
        }

        for (int i = 0; i < recipeDatabase.Recipes.Count; i++)
        {
            CookingRecipe recipe = recipeDatabase.Recipes[i];

            if (IsUnlocked(recipe))
            {
                result.Add(recipe);
            }
        }

        return result;
    }

    public float GetMastery(CookingRecipe recipe)
    {
        if (recipe == null || !masteryByRecipeId.TryGetValue(recipe.RecipeId, out RecipeMasterySaveData data))
        {
            return 0f;
        }

        return Mathf.Clamp(data.mastery, 0f, 100f);
    }

    public int GetCookCount(CookingRecipe recipe)
    {
        if (recipe == null || !masteryByRecipeId.TryGetValue(recipe.RecipeId, out RecipeMasterySaveData data))
        {
            return 0;
        }

        return Mathf.Max(0, data.cookCount);
    }

    public DishGradeChances GetGradeChances(CookingRecipe recipe) => GetGradeChances(recipe, true);

    private DishGradeChances GetGradeChances(CookingRecipe recipe, bool successful)
    {
        float masteryRate = GetMastery(recipe) / 100f;

        DishGradeChances chances = new DishGradeChances
        {
            failed = Mathf.Lerp(30f, 2f, masteryRate),
            low = Mathf.Lerp(45f, 8f, masteryRate),
            medium = Mathf.Lerp(20f, 25f, masteryRate),
            high = Mathf.Lerp(5f, 40f, masteryRate),
            best = Mathf.Lerp(0f, 25f, masteryRate)
        };

        if (GameplayTestSettings.UsesRestaurantProgression && TavernUiTheme.IsMainScene(gameObject.scene.path))
        {
            // 낮아진 실패 확률만큼 중급으로 이전해 합계를 100%로 유지한다.
            float transfer = 15f * (1f - masteryRate);
            chances.failed -= transfer;
            chances.medium += transfer;
        }

        PlayerProgression progression = Manager.Instance != null && Manager.Instance.player != null
            ? Manager.Instance.player.GetComponent<PlayerProgression>() : null;
        if (successful && StoreTraffic.ServiceRank >= 1)
        {
            // Linear interpolation through the novice, practiced and mastered distributions.
            float Curve(float start, float middle, float end) => masteryRate <= .5f
                ? Mathf.Lerp(start, middle, masteryRate * 2f)
                : Mathf.Lerp(middle, end, masteryRate * 2f - 1f);
            chances.failed = 0;
            chances.low = Curve(20, 10, 3);
            chances.medium = Curve(60, 45, 22);
            chances.high = Curve(18, 35, 45);
            chances.best = Curve(2, 10, 30);
        }
        float quality = (progression?.CookingQualityBonus ?? 0f) + EquipmentManager.CurrentUtility.qualityPoints;
        float remaining = Mathf.Min(quality,
            chances.failed + chances.low + chances.medium);
        float shifted = remaining;
        float reduction = Mathf.Min(chances.failed, remaining);
        chances.failed -= reduction;
        remaining -= reduction;
        reduction = Mathf.Min(chances.low, remaining);
        chances.low -= reduction;
        remaining -= reduction;
        chances.medium = Mathf.Max(0f, chances.medium - remaining);
        chances.high += shifted * 0.6f;
        chances.best += shifted * 0.4f;
        return chances;
    }

    public DishGrade CreateDishGrade(CookingRecipe recipe)
    {
        if (recipe == null)
        {
            return DishGrade.Medium;
        }

        DishGrade grade = PreviewDishGrade(recipe, RollGrade(recipe));
        PlayerProgression.Current?.Skills?.RecordDish(recipe, grade);
        RecordSuccessfulCooking(recipe);
        return grade;
    }

    internal DishGrade RollGrade(CookingRecipe recipe, bool successful = true)
    {
        var grade = RollDishGrade(GetGradeChances(recipe, successful));
        return grade == DishGrade.Failed && IsTrialRecipe(recipe) ? DishGrade.Low : grade;
    }

    internal DishGrade PreviewDishGrade(CookingRecipe recipe, DishGrade roll) =>
        PlayerProgression.Current?.Skills?.PreviewDish(recipe, roll, GetMastery(recipe), GetCookCount(recipe)) ?? roll;

    internal void RecordCollectedDish(CookingRecipe recipe, DishGrade grade, bool successful)
    {
        if (grade > DishGrade.Failed && IsTrialRecipe(recipe) && UnlockRecipe(recipe))
            GameSaveManager.Instance?.SetNotice($"새 레시피 기록 · {recipe.DisplayName}");

        var player = PlayerProgression.Current;
        player?.Skills?.RecordDish(recipe, grade);
        if (successful && grade > DishGrade.Failed)
        {
            RecordSuccessfulCooking(recipe);
            player?.OnCookingSucceeded();
        }
        else
        {
            player?.Skills?.RecordRecipe(recipe);
        }
    }

    public void RecordSuccessfulCooking(CookingRecipe recipe)
    {
        if (recipe == null || !recipe.IsValid)
        {
            return;
        }

        if (!masteryByRecipeId.TryGetValue(recipe.RecipeId, out RecipeMasterySaveData data))
        {
            data = new RecipeMasterySaveData { recipeId = recipe.RecipeId };
            masteryByRecipeId.Add(recipe.RecipeId, data);
        }

        float multiplier = PlayerProgression.Current?.Skills?.GetMasteryMultiplier(recipe) ?? 1f;
        multiplier *= 1f + EquipmentManager.CurrentUtility.masteryRate;
        data.mastery = Mathf.Clamp(data.mastery + masteryGainPerDish * multiplier, 0f, 100f);
        data.cookCount++;

        if (saveAutomatically)
        {
            Save();
        }

        RecipeBookChanged?.Invoke();
    }

    public void Save()
    {
        if (GameSaveManager.Instance != null) return;
        try
        {
            RecipeBookSaveData data = new RecipeBookSaveData
            {
                unlockedRecipeIds = new List<string>(unlockedRecipeIds),
                recipeMasteries = new List<RecipeMasterySaveData>(masteryByRecipeId.Values),
                trackedRecipeId = SavedTrackedRecipeId,
                research = research
            };
#if UNITY_EDITOR
            if (testMasterySessionActive)
                data.recipeMasteries = savedMasteriesBeforeTest;
#endif

            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"레시피 저장에 실패했습니다: {exception.Message}", this);
        }
    }

    public void Load()
    {
        if (GameSaveManager.Instance != null) return;
        LoadFromDisk();
#if UNITY_EDITOR
        // 테스트 중 다시 불러와도 저장 데이터와 이번 Play의 숙련도는 분리합니다.
        if (Application.isPlaying && (resetMasteryOnPlay || testMasterySessionActive))
        {
            savedMasteriesBeforeTest = new List<RecipeMasterySaveData>(masteryByRecipeId.Values);
            testMasterySessionActive = true;
            masteryByRecipeId.Clear();
        }
#endif
    }

    private void LoadFromDisk()
    {
        trackedRecipeId = null;
        research = default;
        unlockedRecipeIds.Clear();
        masteryByRecipeId.Clear();

        if (!File.Exists(SavePath))
        {
            return;
        }

        try
        {
            RecipeBookSaveData data = JsonUtility.FromJson<RecipeBookSaveData>(File.ReadAllText(SavePath));

            if (data?.unlockedRecipeIds == null)
            {
                return;
            }

            trackedRecipeId = data.trackedRecipeId;
            if (data.research.IsValid) research = data.research;
            for (int i = 0; i < data.unlockedRecipeIds.Count; i++)
            {
                string recipeId = data.unlockedRecipeIds[i];

                if (!string.IsNullOrWhiteSpace(recipeId))
                {
                    unlockedRecipeIds.Add(recipeId);
                }
            }

            if (data.recipeMasteries == null)
            {
                return;
            }

            for (int i = 0; i < data.recipeMasteries.Count; i++)
            {
                RecipeMasterySaveData masteryData = data.recipeMasteries[i];

                if (masteryData == null || string.IsNullOrWhiteSpace(masteryData.recipeId))
                {
                    continue;
                }

                masteryData.mastery = Mathf.Clamp(masteryData.mastery, 0f, 100f);
                masteryData.cookCount = Mathf.Max(0, masteryData.cookCount);
                masteryByRecipeId[masteryData.recipeId] = masteryData;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"레시피 불러오기에 실패했습니다: {exception.Message}", this);
        }
    }

    public string CaptureSaveJson()
    {
        var data = new RecipeBookSaveData
        {
            unlockedRecipeIds = new List<string>(unlockedRecipeIds),
            recipeMasteries = new List<RecipeMasterySaveData>(masteryByRecipeId.Values),
            trackedRecipeId = SavedTrackedRecipeId,
            research = research
        };
#if UNITY_EDITOR
        if (testMasterySessionActive) data.recipeMasteries = savedMasteriesBeforeTest;
#endif
        return JsonUtility.ToJson(data);
    }

    public static bool IsValidSaveJson(string json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        try
        {
            var data = JsonUtility.FromJson<RecipeBookSaveData>(json);
            if (data?.unlockedRecipeIds == null || data.recipeMasteries == null || !data.research.IsValid) return false;
            foreach (var entry in data.recipeMasteries)
                if (entry == null || string.IsNullOrWhiteSpace(entry.recipeId) || float.IsNaN(entry.mastery) ||
                    float.IsInfinity(entry.mastery) || entry.mastery < 0 || entry.mastery > 100 || entry.cookCount < 0) return false;
            return true;
        }
        catch { return false; }
    }

    public void RestoreSaveJson(string json)
    {
        trackedRecipeId = null;
        research = default;
        unlockedRecipeIds.Clear();
        masteryByRecipeId.Clear();
#if UNITY_EDITOR
        testUnlockedRecipeIds.Clear();
        testMasterySessionActive = false;
        savedMasteriesBeforeTest = null;
#endif
        if (!string.IsNullOrEmpty(json))
        {
            var data = JsonUtility.FromJson<RecipeBookSaveData>(json);
            trackedRecipeId = data.trackedRecipeId;
            if (data.research.IsValid) research = data.research;
            foreach (string id in data.unlockedRecipeIds) unlockedRecipeIds.Add(id);
            foreach (var entry in data.recipeMasteries) masteryByRecipeId[entry.recipeId] = entry;
        }
        AddDefaultRecipes();
        RecipeBookChanged?.Invoke();
    }

    private bool IsListedRecipe(CookingRecipe recipe) =>
        recipe != null && recipeDatabase != null &&
        recipeDatabase.TryGetRecipe(recipe.RecipeId, out var listed) && listed == recipe;

    internal bool IsListedDish(Item item)
    {
        if (recipeDatabase == null) return true;
        foreach (var recipe in recipeDatabase.Recipes)
            if (recipe != null && recipe.ResultItem == item) return true;
        return false;
    }

    public static bool IsRecipeAvailable(CookingRecipe recipe)
    {
        return recipe == null || (Instance != null && (Instance.IsUnlocked(recipe) || Instance.IsTrialRecipe(recipe)));
    }

    public static string GetLockedMessage(CookingRecipe recipe)
    {
        if (recipe != null && Instance != null && !Instance.IsListedRecipe(recipe))
            return "현재 조리 목록에서 제외된 요리입니다";
        if (KitchenLock(recipe) is string locked) return locked;
        if (Instance?.RequiresResearch(recipe) == true)
            return GameplayTestSettings.UsesRestaurantProgression
                ? "개인 방 연구대에서 몬스터 재료의 관찰 두 가지를 완료하세요."
                : "개인 방의 연구대에서 시험 조리를 먼저 준비하세요.";
        if (Instance?.IsResearchRecipe(recipe) == true)
            return "연구대에서 시험 조리를 준비하거나 레시피 두루마리를 배우세요.";
        string recipeName = recipe != null ? recipe.DisplayName : "해당 요리";
        return $"{recipeName} 레시피가 필요합니다";
    }

    private void AddDefaultRecipes()
    {
        // 이전 저장에서도 이미 끝낸 재료 연구는 재실험 없이 조합 요리까지 복구한다.
        if (GameplayTestSettings.UsesRestaurantProgression && recipeDatabase != null)
            foreach (var recipe in recipeDatabase.Recipes)
                if (recipe != null && recipe.IsValid && (SuppliedWithTool(recipe) ||
                    (KitchenRank(recipe) == 0 && HasResearchedIngredient(recipe)))) unlockedRecipeIds.Add(recipe.RecipeId);
        foreach (CookingRecipe recipe in starterRecipes)
            if (recipe != null && recipe.IsValid && IsListedRecipe(recipe)) unlockedRecipeIds.Add(recipe.RecipeId);

        if (requireRecipeUnlockItems) return;
        if (recipeDatabase == null)
        {
            Debug.LogWarning("Recipe Database가 연결되지 않았습니다.", this);
            return;
        }

        for (int i = 0; i < recipeDatabase.Recipes.Count; i++)
        {
            CookingRecipe recipe = recipeDatabase.Recipes[i];

            if (recipe != null && recipe.UnlockedByDefault)
            {
                unlockedRecipeIds.Add(recipe.RecipeId);
            }
        }
    }

    private static DishGrade RollDishGrade(DishGradeChances chances)
    {
        float roll = UnityEngine.Random.Range(0f, 100f);

        if (roll < chances.failed)
        {
            return DishGrade.Failed;
        }

        roll -= chances.failed;
        if (roll < chances.low)
        {
            return DishGrade.Low;
        }

        roll -= chances.low;
        if (roll < chances.medium)
        {
            return DishGrade.Medium;
        }

        roll -= chances.medium;
        if (roll < chances.high)
        {
            return DishGrade.High;
        }

        return DishGrade.Best;
    }
}
