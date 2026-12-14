using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

[RequireComponent(typeof(PlayerStats), typeof(PlayerHealth))]
[DisallowMultipleComponent]
public class PlayerFoodConsumer : MonoBehaviour
{
    [SerializeField] private FoodBuffData[] foods;
    public System.Collections.Generic.IReadOnlyList<FoodBuffData> Foods => foods;
    private PlayerFoodHolder holder;
    private PlayerStats stats;
    private PlayerHealth health;

    private void Awake()
    {
        holder = GetComponentInChildren<PlayerFoodHolder>();
        stats = GetComponent<PlayerStats>();
        health = GetComponent<PlayerHealth>();
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.fKey.wasPressedThisFrame) return;
        var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (selected != null && (selected.GetComponent<TMPro.TMP_InputField>() != null ||
            selected.GetComponent<UnityEngine.UI.InputField>() != null)) return;
        if (holder != null && holder.HeldItem is TownReturnStone)
            TryUseReturnStone();
        else if (holder != null && holder.HeldItem != null && holder.HeldItem.RecipeToUnlock != null)
            TryLearnHeldRecipe();
        else
            TryEatHeldFood();
    }

    public bool TryUseReturnStone()
    {
        if (holder == null || !(holder.HeldItem is TownReturnStone) || health.IsDead ||
            Time.timeScale <= 0f || NpcServicePause.BlocksWorldInput || !CLickTeleport.CanTravel() ||
            Manager.Instance == null || Manager.Instance.isAttacking) return false;

        return TryGetComponent<PlayerRecovery>(out var recovery) && recovery.TryBeginReturn(holder);
    }

    public bool TryLearnHeldRecipe()
    {
        var recipe = holder != null && holder.HeldItem != null ? holder.HeldItem.RecipeToUnlock : null;
        if (recipe == null || health.IsDead || Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput) return false;
        var manager = Manager.Instance;
        if (manager != null && (!manager.CanAct || manager.isAttacking)) return false;

        var book = RecipeBookManager.Instance;
        if (book == null) return false;
        if (book.IsUnlocked(recipe))
        {
            GameSaveManager.Instance?.SetNotice($"이미 배운 레시피예요 · {recipe.DisplayName}");
            return false;
        }

        if (book.RequiresResearch(recipe))
        {
            GameSaveManager.Instance?.SetNotice("이 요리는 개인 방 연구대에서 시험 조리로 발견해요.");
            return false;
        }
        if (!holder.TryTakeItem(out var item, out var grade, out var adjustment)) return false;
        if (!book.UnlockRecipe(recipe))
        {
            holder.TryHoldItem(item, grade, adjustment);
            return false;
        }

        GameSaveManager.Instance?.SetNotice($"레시피 획득 · {recipe.DisplayName}");
        return true;
    }

    internal FoodBuffData FindFoodEffect(Item item) => item == null || foods == null ? null :
        System.Array.Find(foods, effect => effect != null && effect.food == item);

    internal const float EatDelay = 3f;
    private float nextMeal;
    private readonly FoodBuffData[] activeFoods = new FoodBuffData[3];
    private readonly DishGrade[] activeGrades = new DishGrade[3];
    internal float MealCooldown => Mathf.Clamp(nextMeal - Time.time, 0f, EatDelay);
    internal DishGrade ActiveGrade(FoodBuffData effect) =>
        activeFoods[(int)effect.Slot] == effect ? activeGrades[(int)effect.Slot] : DishGrade.Medium;

    private void ApplyMeal(FoodBuffData effect, DishGrade grade, float seconds)
    {
        int index = (int)effect.Slot;
        var previous = activeFoods[index];
        activeFoods[index] = effect;
        activeGrades[index] = grade;
        if (previous != null && previous.food != effect.food)
            stats.RemoveModifier("Food:" + previous.food.itemId);
        stats.SetModifier("Food:" + effect.food.itemId, effect.Bonus(grade), seconds);
    }

    internal void RestoreMeals(GameSaveData data, SaveAssetCatalog catalog)
    {
        nextMeal = Time.time + Mathf.Clamp(data.mealCooldown, 0f, EatDelay);
        for (int i = 0; i < activeFoods.Length; i++)
        {
            if (activeFoods[i] != null) stats.RemoveModifier("Food:" + activeFoods[i].food.itemId);
            activeFoods[i] = null;
        }
        // 이전 저장에서 같은 칸에 여러 효과가 있으면 남은 시간이 가장 긴 효과를 유지한다.
        foreach (var saved in data.foodBuffs)
        {
            var effect = FindFoodEffect(catalog.Resolve(saved.itemId));
            if (effect == null) continue;
            var grade = DishGradeUtility.NormalizeForItem(effect.food, saved.grade);
            float remaining = Mathf.Min(saved.remaining, effect.Duration(grade));
            var current = activeFoods[(int)effect.Slot];
            if (current != null && stats.GetRemainingSeconds("Food:" + current.food.itemId) >= remaining) continue;
            ApplyMeal(effect, grade, remaining);
        }
    }

    public bool TryEatHeldFood()
    {
        if (health.IsDead || holder == null || holder.HeldItem == null || foods == null) return false;
        if (Manager.Instance != null && (Manager.Instance.isInteracting || Manager.Instance.isAttacking)) return false;
        if (Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput || NpcServicePause.BlocksWorldInput) return false;
        if (MealCooldown > 0)
        {
            GameSaveManager.Instance?.SetNotice($"다음 식사까지 {Mathf.CeilToInt(MealCooldown)}초");
            return false;
        }
        FoodBuffData effect = FindFoodEffect(holder.HeldItem);
        if (effect == null) return false; // 등록하지 않은 재료나 요리는 실수로 소모하지 않습니다.
        if (!holder.TryTakeItem(out Item food, out var grade)) return false;
        nextMeal = Time.time + EatDelay;
        ApplyMeal(effect, grade, effect.Duration(grade));
        health.Heal(effect.Healing(grade));
        GameSaveManager.Instance?.SetNotice($"{effect.SlotName} · {food.itemName} · {effect.Duration(grade)}초");
        return true;
    }

    [ContextMenu("Test/Eat Held Food")]
    private void TestEat() { if (Application.isPlaying) TryEatHeldFood(); }
}
