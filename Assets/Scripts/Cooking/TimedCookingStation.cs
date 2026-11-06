using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum TimedCookingStyle
{
    StopAtRightTime,
    FlipThenStop
}

[RequireComponent(typeof(Collider2D))]
public class TimedCookingStation : MonoBehaviour, IInteractable
{
    [Header("Station")]
    [SerializeField] private string stationName = "조리대";
    [SerializeField] private ItemProcessType processType = ItemProcessType.Oven;
    [SerializeField] private TimedCookingStyle cookingStyle = TimedCookingStyle.StopAtRightTime;

    [Header("Inventory")]
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private PlayerFoodHolder playerFoodHolder;

    [Header("Cooking UI")]
    [SerializeField] private GameObject cookingUI;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private Image progressFillImage;
    [SerializeField] private Text statusText;
    [SerializeField] private Image foodImage;

    [Header("Timing")]
    [Range(0f, 1f)]
    [SerializeField] private float successStart = 0.65f;
    [Range(0f, 1f)]
    [SerializeField] private float successEnd = 0.85f;
    [Range(0f, 1f)]
    [SerializeField] private float flipStart = 0.3f;
    [Range(0f, 1f)]
    [SerializeField] private float flipEnd = 0.5f;

    [Header("Minigame Price")]
    [SerializeField, Min(0)] private int successBonus = 5;
    [SerializeField, Min(0)] private int failurePenalty = 5;

    [Header("Interaction")]
    [Min(0.1f)]
    [SerializeField] private float interactDistance = 2f;

    [Header("Progress Colors")]
    [SerializeField] private Color waitingColor = new Color(0.35f, 0.7f, 1f);
    [SerializeField] private Color actionColor = new Color(1f, 0.8f, 0.2f);
    [SerializeField] private Color successColor = new Color(0.25f, 0.85f, 0.35f);
    [SerializeField] private Color failedColor = new Color(0.9f, 0.25f, 0.2f);

    private CookingStationVfx cookingVfx;
    private CookingToolMotion cookingMotion;
    private CookingWorkload activeWorkload;
    private float activeTimingBonus;
    private int attemptedFlips;
    private float waterFillElapsed;
    private bool IsFillingWater => processType == ItemProcessType.Boil &&
        isCooking && waterFillElapsed < activeWorkload.WaterFillDuration;
    private bool isUIOpen;
    private bool isCooking;
    private bool isCookingComplete;
    private int successfulActions;
    private int failedActions;
    private int ingredientPriceAdjustment;
    private int cookedPriceAdjustment;
    private bool isCookingSuccessful;
    private float cookingProgress;
    private Item ingredientInStation;
    private DishGrade ingredientDishGrade;
    private Item pendingResult;
    private CookingRecipe pendingRecipe;
    private DishGrade cookedResultGrade;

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

        cookingVfx = CookingStationVfx.Attach(this, processType, foodImage);
        cookingMotion = CookingToolMotion.Attach(this, processType, foodImage);
        ResetStationState();
        HideUI();
    }

    private void Update()
    {
        if (!isUIOpen || Keyboard.current == null || Time.timeScale <= 0f)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelAndClose();
            return;
        }

        if (isCookingComplete)
        {
            if (Keyboard.current.eKey.wasPressedThisFrame)
            {
                PullProcessedItem();
            }

            return;
        }

        if (!isCooking)
        {
            if (Keyboard.current.eKey.wasPressedThisFrame)
            {
                TryStartCooking();
            }

            return;
        }

        AdvanceCookingProgress();

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            HandleCookingAction();
        }
    }

    public void Interact()
    {
        if (!IsPlayerCloseEnough() || isUIOpen)
        {
            return;
        }

        if (Manager.Instance != null && Manager.Instance.isInteracting)
        {
            return;
        }

        ShowUI();
    }

    private bool IsPlayerCloseEnough()
    {
        if (playerFoodHolder == null)
        {
            return false;
        }

        return Vector2.Distance(transform.position, playerFoodHolder.transform.position) <= interactDistance;
    }

    private bool TryStartCooking()
    {
        if (!TryTakeIngredient(
                out Item ingredient,
                out DishGrade ingredientGrade,
                out Item resultItem,
                out CookingRecipe recipe))
        {
            return false;
        }

        ingredientInStation = ingredient;
        ingredientDishGrade = ingredientGrade;
        pendingResult = resultItem;
        pendingRecipe = recipe;
        cookingProgress = 0f;
        attemptedFlips = 0;
        waterFillElapsed = 0f;
        successfulActions = 0;
        failedActions = 0;
        isCookingSuccessful = false;
        isCookingComplete = false;
        isCooking = true;
        activeWorkload = CookingWorkload.Resolve(ingredient, processType, this);
        activeTimingBonus = EquipmentManager.CurrentUtility.cookingWindow;
        cookingMotion?.Begin(ingredient);
        if (processType != ItemProcessType.Boil) cookingVfx?.PlayLoop();

        UpdateFoodImage(ingredientInStation, Color.white);
        UpdateProgressUI();
        SetStatus(GetCookingInstruction());
        return true;
    }

    private bool TryTakeIngredient(
        out Item ingredient,
        out DishGrade ingredientGrade,
        out Item resultItem,
        out CookingRecipe recipe)
    {
        ingredient = null;
        ingredientGrade = DishGrade.None;
        resultItem = null;
        recipe = null;

        if (playerFoodHolder != null && playerFoodHolder.HeldItem != null)
        {
            Item heldItem = playerFoodHolder.HeldItem;

            if (!heldItem.TryGetProcessResult(
                    processType,
                    out resultItem,
                    out CookingRecipe requiredRecipe))
            {
                SetStatus($"{heldItem.itemName}은(는) {stationName}에서 조리할 수 없습니다");
                return false;
            }

            if (!RecipeBookManager.IsRecipeAvailable(requiredRecipe))
            {
                SetStatus(RecipeBookManager.GetLockedMessage(requiredRecipe));
                return false;
            }

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, resultItem, out string missing))
            {
                SetStatus(missing);
                return false;
            }

            recipe = requiredRecipe;
            return playerFoodHolder.TryTakeItem(out ingredient, out ingredientGrade, out ingredientPriceAdjustment);
        }

        if (inventoryManager == null)
        {
            SetStatus($"{stationName}에서 조리할 재료가 없습니다");
            return false;
        }

        CookingRecipe firstLockedRecipe = null;
        string missingIngredients = null;

        for (int i = 0; i < inventoryManager.items.Count; i++)
        {
            InventorySlot slot = inventoryManager.items[i];

            if (slot.item == null || slot.count <= 0 ||
                !slot.item.TryGetProcessResult(
                    processType,
                    out Item inventoryResult,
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

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, inventoryResult, out string missing))
            {
                missingIngredients ??= missing;
                continue;
            }

            ingredient = slot.item;
            ingredientGrade = slot.dishGrade;
            resultItem = inventoryResult;
            recipe = requiredRecipe;
            ingredientPriceAdjustment = slot.priceAdjustment;
            inventoryManager.RemoveItem(slot.item, slot.dishGrade, slot.priceAdjustment);
            return true;
        }

        SetStatus(missingIngredients ?? (firstLockedRecipe != null
            ? RecipeBookManager.GetLockedMessage(firstLockedRecipe)
            : $"{stationName}에서 조리할 재료가 없습니다"));
        return false;
    }

    private void AdvanceCookingProgress()
    {
        if (IsFillingWater)
        {
            waterFillElapsed = Mathf.Min(activeWorkload.WaterFillDuration, waterFillElapsed + Time.deltaTime);
            cookingMotion?.SetWaterFill(waterFillElapsed / activeWorkload.WaterFillDuration);
            SetStatus($"물 채우는 중... {waterFillElapsed / activeWorkload.WaterFillDuration:P0}");
            if (!IsFillingWater) cookingVfx?.PlayLoop();
            return;
        }
        cookingProgress = Mathf.Clamp01(cookingProgress + Time.deltaTime / activeWorkload.Duration);
        while (cookingStyle == TimedCookingStyle.FlipThenStop && attemptedFlips < activeWorkload.FlipActions)
        {
            float start, end;
            GetFlipWindow(attemptedFlips, out start, out end);
            if (cookingProgress <= Mathf.Min(1f, end + activeTimingBonus)) break;
            attemptedFlips++;
            RecordAction(false);
        }
        UpdateProgressUI();
        if (cookingProgress >= 1f)
        {
            FinishCooking(false);
            return;
        }
        SetStatus(GetProgressMessage());
    }

    private void GetFlipWindow(int index, out float start, out float end)
    {
        if (activeWorkload.FlipActions <= 1) { start = flipStart; end = flipEnd; return; }
        float slot = 0.5f / activeWorkload.FlipActions;
        start = 0.12f + index * slot;
        end = start + slot * 0.8f;
    }

    private void HandleCookingAction()
    {
        if (!isCooking || isCookingComplete || IsFillingWater) return;
        if (cookingMotion != null && cookingMotion.IsActing) return;
        if (cookingStyle == TimedCookingStyle.FlipThenStop && attemptedFlips < activeWorkload.FlipActions)
        {
            float start, end;
            GetFlipWindow(attemptedFlips, out start, out end);
            bool inTime = IsInRange(cookingProgress, start, end);
            attemptedFlips++;
            RecordAction(inTime);
            cookingMotion?.Flip();
            SetStatus(inTime ? $"뒤집기 성공! {attemptedFlips}/{activeWorkload.FlipActions}"
                : $"뒤집기 타이밍 실패 {attemptedFlips}/{activeWorkload.FlipActions} · 계속 조리할 수 있습니다");
            UpdateProgressUI();
            return;
        }
        FinishCooking(IsInRange(cookingProgress, successStart, successEnd));
    }

    private void FinishCooking(bool successful)
    {
        if (!isCooking || isCookingComplete)
            return;

        while (cookingStyle == TimedCookingStyle.FlipThenStop && attemptedFlips < activeWorkload.FlipActions)
        {
            attemptedFlips++;
            RecordAction(false);
        }
        RecordAction(successful);
        isCooking = false;
        cookingVfx?.Stop();
        cookingMotion?.StopAction();
        isCookingComplete = true;
        isCookingSuccessful = failedActions == 0;
        cookedResultGrade = CreateResultGrade();
        if (isCookingSuccessful && pendingRecipe != null && pendingResult != null &&
            pendingResult.itemType == ItemType.Dish && cookedResultGrade != DishGrade.Failed &&
            cookedResultGrade != DishGrade.None && Manager.Instance != null && Manager.Instance.player != null)
            Manager.Instance.player.GetComponent<PlayerProgression>()?.OnCookingSucceeded();
        cookedPriceAdjustment = ingredientPriceAdjustment + successfulActions * successBonus - failedActions * failurePenalty;
        UpdateFoodImage(pendingResult, Color.white);
        UpdateProgressUI();
        SetStatus($"성공 {successfulActions} / 실패 {failedActions} · 가격 {DishGradeUtility.FormatPrice(pendingResult, cookedResultGrade, cookedPriceAdjustment)}원\nE키로 완성 요리 꺼내기");
    }

    private void RecordAction(bool successful)
    {
        if (successful) successfulActions++;
        else failedActions++;
    }

    private void PullProcessedItem()
    {
        if (ingredientInStation == null || !isCookingComplete)
        {
            return;
        }

        Item outputItem = pendingResult;
        DishGrade outputGrade = cookedResultGrade;

        if (!CookingRecipeIngredients.TryCollect(inventoryManager, pendingRecipe, outputItem, outputGrade,
                cookedPriceAdjustment, TryReturnItem, out string message))
        {
            SetStatus(message);
            return;
        }

        ResetStationState();
        HideUI();
    }

    private void CancelAndClose()
    {
        if (ingredientInStation != null)
        {
            Item itemToReturn = isCookingComplete
                ? pendingResult
                : ingredientInStation;
            DishGrade gradeToReturn = isCookingComplete
                ? cookedResultGrade
                : ingredientDishGrade;

            if (!CookingRecipeIngredients.TryCollect(inventoryManager, isCookingComplete ? pendingRecipe : null, itemToReturn,
                    gradeToReturn, isCookingComplete ? cookedPriceAdjustment : ingredientPriceAdjustment, TryReturnItem, out string message))
            {
                SetStatus(message);
                return;
            }
        }

        ResetStationState();
        HideUI();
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

    private string GetCookingInstruction()
    {
        if (IsFillingWater) return $"{stationName}에 물을 채웁니다";
        return cookingStyle == TimedCookingStyle.FlipThenStop
            ? $"{stationName} · {activeWorkload.Duration:0.#}초 · 뒤집기 {activeWorkload.FlipActions}회 / 노란 구간에서 E"
            : $"{stationName} · {activeWorkload.Duration:0.#}초 / 초록 구간에서 E";
    }

    private string GetProgressMessage()
    {
        float remaining = (1f - cookingProgress) * activeWorkload.Duration;
        if (cookingStyle == TimedCookingStyle.FlipThenStop && attemptedFlips < activeWorkload.FlipActions)
            return $"{remaining:0.0}초 남음 · 뒤집기 {attemptedFlips}/{activeWorkload.FlipActions} · 노란 구간에서 E";
        return $"{remaining:0.0}초 남음 · 초록 구간에서 E로 꺼내기";
    }

    private void ShowUI()
    {
        isUIOpen = true;

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = true;
        }

        if (cookingUI != null)
        {
            cookingUI.SetActive(true);
        }

        SetStatus($"E키를 눌러 {stationName} 조리를 시작하세요");
        UpdateProgressUI();
    }

    private void HideUI()
    {
        isUIOpen = false;

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = false;
        }

        if (cookingUI != null)
        {
            cookingUI.SetActive(false);
        }
    }

    private void ResetStationState()
    {
        cookingVfx?.Stop();
        cookingMotion?.ResetMotion();
        isCooking = false;
        isCookingComplete = false;
        attemptedFlips = 0;
        waterFillElapsed = 0f;
        successfulActions = 0;
        failedActions = 0;
        ingredientPriceAdjustment = 0;
        cookedPriceAdjustment = 0;
        isCookingSuccessful = false;
        cookingProgress = 0f;
        activeTimingBonus = 0f;
        ingredientInStation = null;
        ingredientDishGrade = DishGrade.None;
        pendingResult = null;
        pendingRecipe = null;
        cookedResultGrade = DishGrade.None;
        UpdateFoodImage(null, Color.white);
        UpdateProgressUI();
    }

    private void UpdateFoodImage(Item item, Color color)
    {
        if (foodImage == null)
        {
            return;
        }

        foodImage.sprite = item != null ? item.icon : null;
        foodImage.color = color;
        foodImage.enabled = item != null && item.icon != null;
    }

    private void UpdateProgressUI()
    {
        if (progressSlider != null)
        {
            progressSlider.value = cookingProgress;
        }

        if (progressFillImage == null)
        {
            return;
        }

        if (isCookingComplete && !isCookingSuccessful)
        {
            progressFillImage.color = failedColor;
            return;
        }

        if (cookingStyle == TimedCookingStyle.FlipThenStop && attemptedFlips < activeWorkload.FlipActions)
        {
            float start, end;
            GetFlipWindow(attemptedFlips, out start, out end);
            if (IsInRange(cookingProgress, start, end))
            {
                progressFillImage.color = actionColor;
                return;
            }
        }

        if (IsInRange(cookingProgress, successStart, successEnd))
        {
            progressFillImage.color = successColor;
            return;
        }

        progressFillImage.color = cookingProgress > successEnd + activeTimingBonus ? failedColor : waitingColor;
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
            return;
        }

        Debug.Log($"[{stationName}] {message}", this);
    }

    private bool IsInRange(float value, float minimum, float maximum)
    {
        return value >= Mathf.Max(0, minimum - activeTimingBonus) && value <= Mathf.Min(1, maximum + activeTimingBonus);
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

    private void OnValidate()
    {
        successEnd = Mathf.Max(successStart, successEnd);
        flipEnd = Mathf.Max(flipStart, flipEnd);
    }

    private void Reset()
    {
        Collider2D stationCollider = GetComponent<Collider2D>();
        stationCollider.isTrigger = true;
    }
}

