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
        TryEatHeldFood();
    }

    public bool TryEatHeldFood()
    {
        if (health.IsDead || holder == null || holder.HeldItem == null || foods == null) return false;
        if (Manager.Instance != null && (Manager.Instance.isInteracting || Manager.Instance.isAttacking)) return false;
        FoodBuffData effect = System.Array.Find(foods, f => f != null && f.food == holder.HeldItem);
        if (effect == null) return false; // 등록하지 않은 재료나 요리는 실수로 소모하지 않습니다.
        if (!holder.TryTakeItem(out Item food, out _)) return false;
        stats.SetModifier("Food:" + food.itemId, effect.bonus, Mathf.Max(1, effect.duration));
        health.Heal(effect.healAmount);
        Debug.Log(food.itemName + " 섭취: " + effect.duration + "초 동안 음식 효과가 적용됩니다.", this);
        return true;
    }

    [ContextMenu("Test/Eat Held Food")]
    private void TestEat() { if (Application.isPlaying) TryEatHeldFood(); }
}
