using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
[AddComponentMenu("Cooking/Stove Station")]
public class Stove : MonoBehaviour, IInteractable
{
    [Header("UI")]
    [SerializeField] private RectTransform stoveUI;
    [SerializeField] private StoveHUD stoveHUD;
    [FormerlySerializedAs("Outline")]
    [SerializeField] private GameObject outline;

    [Header("Inventory")]
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private PlayerFoodHolder playerFoodHolder;

    [Header("Temperature")]
    [SerializeField] private float maximumTemperature = 200f;
    [SerializeField] private float baseSuccessMinimum = 90f;
    [SerializeField] private float baseSuccessMaximum = 110f;
    [SerializeField] private float levelRangeBonus = 5f;

    [Header("Minigame Price")]
    [SerializeField, Min(0)] private int successBonus = 5;
    [SerializeField, Min(0)] private int failurePenalty = 5;

    private CookingWorkload activeWorkload;
    private float activeHeatTolerance;
    private CookingStationVfx cookingVfx;
    private bool isHeating;
    private bool heatEnded;
    private bool isCookingSuccessful;
    private float currentTemperature;
    private Item ingredientInStove;
    private DishGrade ingredientDishGrade;
    private Item pendingResult;
    private CookingRecipe pendingRecipe;
    private DishGrade cookedResultGrade;
    private int ingredientPriceAdjustment;
    private int cookedPriceAdjustment;

    public float CurrentTemperature => currentTemperature;
    public float MaximumTemperature => maximumTemperature;
    public float SuccessMinimum => Mathf.Max(0, baseSuccessMinimum - GetUpgradeLevel() * levelRangeBonus - activeHeatTolerance);
    public float SuccessMaximum => Mathf.Min(maximumTemperature, baseSuccessMaximum + GetUpgradeLevel() * levelRangeBonus + activeHeatTolerance);

    private void Awake()
    {
        if (inventoryManager == null)
        {
            inventoryManager = FindAnyObjectByType<InventoryManager>();
        }

        if (playerFoodHolder == null)
        {
            playerFoodHolder = FindAnyObjectByType<PlayerFoodHolder>();
        }

        if (stoveHUD != null)
        {
            stoveHUD.Bind(this);
        }

        cookingVfx = CookingStationVfx.Attach(this, ItemProcessType.Stove, stoveHUD != null ? stoveHUD.CookingImage : null);
        ResetStationState();
        Hide();
    }

    private void Update()
    {
        bool playerIsClose = IsPlayerCloseEnough();

        if (outline != null)
        {
            outline.SetActive(playerIsClose);
        }

        if (!playerIsClose || Keyboard.current == null || !IsUIOpen())
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelAndClose();
        }
    }

    public void Interact()
    {
        if (!IsPlayerCloseEnough() || IsUIOpen())
        {
            return;
        }

        if (Manager.Instance != null && Manager.Instance.isInteracting)
        {
            return;
        }

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = true;
        }

        Show();
    }

    public void OnClick()
    {
        if (Time.timeScale <= 0f) return;
        if (!isHeating && !heatEnded)
        {
            if (!TryLoadIngredient())
            {
                return;
            }

            activeWorkload = CookingWorkload.Resolve(ingredientInStove, ItemProcessType.Stove, this);
            activeHeatTolerance = EquipmentManager.CurrentUtility.heatTolerance;
            currentTemperature = 0f;
            stoveHUD?.FoodImageChange(ingredientInStove);
            stoveHUD?.HeatStart();
            stoveHUD?.ShowMessage($"{ingredientInStove.itemName} · 가열 {activeWorkload.Duration:0.#}초 / 노란 온도 구간에서 중단");
            StartCoroutine(HeatUpRoutine());
            return;
        }

        if (isHeating)
        {
            StopHeating();
            return;
        }

        PullProcessedItem();
    }

    public bool IsSuccessfulTemperature()
    {
        return currentTemperature >= SuccessMinimum && currentTemperature <= SuccessMaximum;
    }

    private bool IsPlayerCloseEnough()
    {
        if (playerFoodHolder == null)
        {
            return false;
        }

        float interactDistance = Manager.Instance != null ? Manager.Instance.interactDistance : 2f;
        return Vector2.Distance(transform.position, playerFoodHolder.transform.position) <= interactDistance;
    }

    private bool IsUIOpen()
    {
        return stoveUI != null && stoveUI.localScale == Vector3.one;
    }

    private void Show()
    {
        if (stoveUI != null)
        {
            stoveUI.localScale = Vector3.one;
        }
    }

    private void Hide()
    {
        if (stoveUI != null)
        {
            stoveUI.localScale = Vector3.zero;
        }
    }

    private bool TryLoadIngredient()
    {
        if (playerFoodHolder == null)
        {
            stoveHUD?.ShowMessage("아이템 홀더가 연결되지 않았습니다");
            return false;
        }

        Item heldItem = playerFoodHolder.HeldItem;

        if (heldItem == null)
        {
            return TryLoadIngredientFromInventory();
        }

        if (!heldItem.TryGetProcessResult(
                ItemProcessType.Stove,
                out Item resultItem,
                out CookingRecipe requiredRecipe))
        {
            stoveHUD?.ShowMessage("가열할 수 없는 아이템입니다");
            return false;
        }

        if (!RecipeBookManager.IsRecipeAvailable(requiredRecipe))
        {
            stoveHUD?.ShowMessage(RecipeBookManager.GetLockedMessage(requiredRecipe));
            return false;
        }

        if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, resultItem, out string missing))
        {
            stoveHUD?.ShowMessage(missing);
            return false;
        }

        if (!playerFoodHolder.TryTakeItem(out ingredientInStove, out ingredientDishGrade, out ingredientPriceAdjustment))
        {
            stoveHUD?.ShowMessage("재료를 가져오지 못했습니다");
            return false;
        }

        pendingResult = resultItem;
        pendingRecipe = requiredRecipe;
        return true;
    }

    private bool TryLoadIngredientFromInventory()
    {
        if (inventoryManager == null)
        {
            stoveHUD?.ShowMessage("가열할 재료가 없습니다");
            return false;
        }

        CookingRecipe firstLockedRecipe = null;
        string missingIngredients = null;

        for (int i = 0; i < inventoryManager.items.Count; i++)
        {
            InventorySlot slot = inventoryManager.items[i];

            if (slot.item == null || slot.count <= 0 ||
                !slot.item.TryGetProcessResult(
                    ItemProcessType.Stove,
                    out Item stoveResult,
                    out CookingRecipe requiredRecipe))
            {
                continue;
            }

            if (!RecipeBookManager.IsRecipeAvailable(requiredRecipe))
            {
                if (firstLockedRecipe == null)
                {
                    firstLockedRecipe = requiredRecipe;
                }

                continue;
            }

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, stoveResult, out string missing))
            {
                missingIngredients ??= missing;
                continue;
            }

            ingredientInStove = slot.item;
            ingredientDishGrade = slot.dishGrade;
            pendingResult = stoveResult;
            pendingRecipe = requiredRecipe;
            ingredientPriceAdjustment = slot.priceAdjustment;
            inventoryManager.RemoveItem(slot.item, slot.dishGrade, slot.priceAdjustment);
            return true;
        }

        stoveHUD?.ShowMessage(missingIngredients ?? (firstLockedRecipe != null
            ? RecipeBookManager.GetLockedMessage(firstLockedRecipe)
            : $"가열할 재료가 없습니다"));
        return false;
    }

    private void StopHeating()
    {
        if (!isHeating || heatEnded)
            return;
        StopAllCoroutines();
        isHeating = false;
        cookingVfx?.Stop();
        heatEnded = true;
        isCookingSuccessful = IsSuccessfulTemperature();

        cookedResultGrade = CreateResultGrade();
        if (isCookingSuccessful && pendingRecipe != null && pendingResult != null &&
            pendingResult.itemType == ItemType.Dish && cookedResultGrade != DishGrade.Failed &&
            cookedResultGrade != DishGrade.None && Manager.Instance != null && Manager.Instance.player != null)
            Manager.Instance.player.GetComponent<PlayerProgression>()?.OnCookingSucceeded();
        cookedPriceAdjustment = ingredientPriceAdjustment + (isCookingSuccessful ? successBonus : -failurePenalty);

        stoveHUD?.HeatStop();

        stoveHUD?.FoodImageChange(pendingResult);
        stoveHUD?.ShowMessage($"온도 판정 {(isCookingSuccessful ? "성공" : "실패")} · 가격 {DishGradeUtility.FormatPrice(pendingResult, cookedResultGrade, cookedPriceAdjustment)}원");
    }

    private void PullProcessedItem()
    {
        if (ingredientInStove == null || !heatEnded)
        {
            return;
        }

        Item outputItem = pendingResult;
        DishGrade outputGrade = cookedResultGrade;

        if (!CookingRecipeIngredients.TryCollect(inventoryManager, pendingRecipe, outputItem, outputGrade,
                cookedPriceAdjustment, TryReturnItem, out string message))
        {
            stoveHUD?.ShowMessage(message);
            return;
        }

        stoveHUD?.FoodImageChange(outputItem);
        ResetStationState();
        CloseUI();
    }

    private void CancelAndClose()
    {
        if (ingredientInStove != null)
        {
            Item itemToReturn = heatEnded ? pendingResult : ingredientInStove;
            DishGrade gradeToReturn = heatEnded
                ? cookedResultGrade
                : ingredientDishGrade;

            if (!CookingRecipeIngredients.TryCollect(inventoryManager, heatEnded ? pendingRecipe : null, itemToReturn,
                    gradeToReturn, heatEnded ? cookedPriceAdjustment : ingredientPriceAdjustment, TryReturnItem, out string message))
            {
                stoveHUD?.ShowMessage(message);
                return;
            }
        }

        ResetStationState();
        CloseUI();
    }

    private bool TryReturnItem(Item item, DishGrade dishGrade, int priceAdjustment)
    {
        if (item == null)
        {
            return true;
        }

        if (playerFoodHolder != null && playerFoodHolder.TryHoldItem(item, dishGrade, priceAdjustment))
        {
            return true;
        }

        if (inventoryManager != null)
        {
            return inventoryManager.TryAddItem(item, dishGrade, priceAdjustment);
        }

        return false;
    }

    private void CloseUI()
    {
        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = false;
        }

        Hide();
    }

    private void ResetStationState()
    {
        cookingVfx?.Stop();
        StopAllCoroutines();
        ingredientPriceAdjustment = 0;
        cookedPriceAdjustment = 0;
        isHeating = false;
        heatEnded = false;
        isCookingSuccessful = false;
        currentTemperature = 0f;
        activeHeatTolerance = 0f;
        ingredientInStove = null;
        ingredientDishGrade = DishGrade.None;
        pendingResult = null;
        pendingRecipe = null;
        cookedResultGrade = DishGrade.None;
        stoveHUD?.StoveHUDReset();
    }

    private DishGrade CreateResultGrade()
    {
        if (pendingResult == null || pendingResult.itemType != ItemType.Dish)
        {
            return DishGrade.None;
        }

        return RecipeBookManager.Instance != null && pendingRecipe != null
            ? RecipeBookManager.Instance.CreateDishGrade(pendingRecipe)
            : DishGrade.Medium;
    }

    private int GetUpgradeLevel()
    {
        return CookingToolUpgradeManager.Instance != null
            ? CookingToolUpgradeManager.Instance.GetLevel(this) : 0;
    }

    private IEnumerator HeatUpRoutine()
    {
        isHeating = true;
        cookingVfx?.PlayLoop();
        float elapsed = 0f;
        while (isHeating && elapsed < activeWorkload.Duration)
        {
            float t = Mathf.Clamp01(elapsed / activeWorkload.Duration);
            switch (ingredientInStove.heatProfile)
            {
                case ItemHeatProfile.Cooling: currentTemperature = maximumTemperature * (1f - t); break;
                case ItemHeatProfile.Accelerating: currentTemperature = maximumTemperature * t * t; break;
                case ItemHeatProfile.Decelerating: currentTemperature = maximumTemperature * (1f - (1f - t) * (1f - t)); break;
                default: currentTemperature = maximumTemperature * t; break;
            }
            yield return null;
            elapsed += Time.deltaTime;
        }
        if (isHeating)
        {
            currentTemperature = ingredientInStove.heatProfile == ItemHeatProfile.Cooling ? 0f : maximumTemperature;
            StopHeating();
        }
    }

}

