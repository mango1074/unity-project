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
    [Min(0.1f)]
    [SerializeField] private float totalDuration = 8f;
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

    private bool isUIOpen;
    private bool isCooking;
    private bool isCookingComplete;
    private bool hasFlipped;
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

        ResetStationState();
        HideUI();
    }

    private void Update()
    {
        if (!isUIOpen || Keyboard.current == null)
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
            SetStatus($"{stationName}에서 조리할 재료가 없습니다");
            return false;
        }

        ingredientInStation = ingredient;
        ingredientDishGrade = ingredientGrade;
        pendingResult = resultItem;
        pendingRecipe = recipe;
        cookingProgress = 0f;
        hasFlipped = false;
        successfulActions = 0;
        failedActions = 0;
        isCookingSuccessful = false;
        isCookingComplete = false;
        isCooking = true;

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

            recipe = requiredRecipe;
            return playerFoodHolder.TryTakeItem(out ingredient, out ingredientGrade, out ingredientPriceAdjustment);
        }

        if (inventoryManager == null)
        {
            return false;
        }

        CookingRecipe firstLockedRecipe = null;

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

            ingredient = slot.item;
            ingredientGrade = slot.dishGrade;
            resultItem = inventoryResult;
            recipe = requiredRecipe;
            ingredientPriceAdjustment = slot.priceAdjustment;
            inventoryManager.RemoveItem(slot.item, slot.dishGrade, slot.priceAdjustment);
            return true;
        }

        if (firstLockedRecipe != null)
        {
            SetStatus(RecipeBookManager.GetLockedMessage(firstLockedRecipe));
        }

        return false;
    }

    private void AdvanceCookingProgress()
    {
        int upgradeLevel = CookingToolUpgradeManager.Instance != null
            ? CookingToolUpgradeManager.Instance.GetLevel(this) : 0;
        cookingProgress += Time.deltaTime / Mathf.Max(0.1f, totalDuration * (1f + upgradeLevel * 0.2f));
        cookingProgress = Mathf.Clamp01(cookingProgress);
        if (cookingStyle == TimedCookingStyle.FlipThenStop && !hasFlipped && cookingProgress > flipEnd)
        {
            hasFlipped = true;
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

    private void HandleCookingAction()
    {
        if (!isCooking || isCookingComplete)
            return;

        if (cookingStyle == TimedCookingStyle.FlipThenStop && !hasFlipped)
        {
            bool flippedInTime = IsInRange(cookingProgress, flipStart, flipEnd);
            hasFlipped = true;
            RecordAction(flippedInTime);

            SetStatus(flippedInTime
                ? "잘 뒤집었습니다! 초록 구간에서 E키를 누르세요"
                : "뒤집는 타이밍을 놓쳤습니다. 그래도 끝까지 조리해 보세요");
            UpdateProgressUI();
            return;
        }

        bool stoppedInTime = IsInRange(cookingProgress, successStart, successEnd);
        FinishCooking(stoppedInTime);
    }

    private void FinishCooking(bool successful)
    {
        if (!isCooking || isCookingComplete)
            return;

        if (cookingStyle == TimedCookingStyle.FlipThenStop && !hasFlipped)
        {
            hasFlipped = true;
            RecordAction(false);
        }
        RecordAction(successful);
        isCooking = false;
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

        if (!TryReturnItem(outputItem, outputGrade, cookedPriceAdjustment))
        {
            SetStatus("결과 아이템을 받을 공간이 없습니다");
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

            if (!TryReturnItem(itemToReturn, gradeToReturn, isCookingComplete ? cookedPriceAdjustment : ingredientPriceAdjustment))
            {
                SetStatus("재료를 돌려줄 공간이 없어 닫을 수 없습니다");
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
        if (cookingStyle == TimedCookingStyle.FlipThenStop)
        {
            return $"{stationName} 조리 시작! 노란 구간에서 E키로 뒤집으세요";
        }

        return $"{stationName} 조리 시작! 초록 구간에서 E키를 누르세요";
    }

    private string GetProgressMessage()
    {
        int percent = Mathf.RoundToInt(cookingProgress * 100f);

        if (cookingStyle == TimedCookingStyle.FlipThenStop && !hasFlipped)
        {
            return $"{stationName} 조리중... {percent}% / 노란 구간에서 뒤집기";
        }

        return $"{stationName} 조리중... {percent}% / 초록 구간에서 꺼내기";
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
        isCooking = false;
        isCookingComplete = false;
        hasFlipped = false;
        successfulActions = 0;
        failedActions = 0;
        ingredientPriceAdjustment = 0;
        cookedPriceAdjustment = 0;
        isCookingSuccessful = false;
        cookingProgress = 0f;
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

        if (cookingStyle == TimedCookingStyle.FlipThenStop && !hasFlipped &&
            IsInRange(cookingProgress, flipStart, flipEnd))
        {
            progressFillImage.color = actionColor;
            return;
        }

        if (IsInRange(cookingProgress, successStart, successEnd))
        {
            progressFillImage.color = successColor;
            return;
        }

        progressFillImage.color = cookingProgress > successEnd ? failedColor : waitingColor;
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

    private static bool IsInRange(float value, float minimum, float maximum)
    {
        return value >= minimum && value <= maximum;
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
