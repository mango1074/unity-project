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

    public bool TryEatHeldFood()
    {
        if (health.IsDead || holder == null || holder.HeldItem == null || foods == null) return false;
        if (Manager.Instance != null && (Manager.Instance.isInteracting || Manager.Instance.isAttacking)) return false;
        FoodBuffData effect = FindFoodEffect(holder.HeldItem);
        if (effect == null) return false; // 등록하지 않은 재료나 요리는 실수로 소모하지 않습니다.
        if (!holder.TryTakeItem(out Item food, out _)) return false;
        stats.SetModifier("Food:" + food.itemId, effect.bonus, effect.DurationSeconds);
        health.Heal(effect.healAmount);
        Debug.Log(food.itemName + " 섭취: " + effect.DurationSeconds + "초 동안 음식 효과가 적용됩니다.", this);
        return true;
    }

    [ContextMenu("Test/Eat Held Food")]
    private void TestEat() { if (Application.isPlaying) TryEatHeldFood(); }
}
