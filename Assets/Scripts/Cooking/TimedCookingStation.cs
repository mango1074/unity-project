using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum TimedCookingStyle
{
    StopAtRightTime,
    FlipThenStop
}

[RequireComponent(typeof(Collider2D))]
public class TimedCookingStation : MonoBehaviour, IInteractable, ICookingJobStation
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

    private const float CookingTravelAllowance = 6f;
    private const float CookingWarningSeconds = 1.5f;
    private OvenCookingView ovenView;
    private CookingStationIndicator worldIndicator;
    private string interactionMessage;
    private float backgroundDuration;

    public bool SupportsBackgroundCooking => TavernUiTheme.Active &&
        (processType == ItemProcessType.Oven || processType == ItemProcessType.Boil || processType == ItemProcessType.Fry);
    public ItemProcessType JobProcess => processType;
    bool ICookingJobStation.HasPendingWork => isCooking || isCookingComplete;
    Item ICookingJobStation.PendingOutput => ingredientInStation != null ? pendingResult : null;
    CookingRecipe ICookingJobStation.PendingRecipe => pendingRecipe;
    bool ICookingJobStation.HasCompletedOutput => isCookingComplete;
    float ICookingJobStation.InteractionDistance => interactDistance;
    private bool NeedsFlip => cookingStyle == TimedCookingStyle.FlipThenStop && attemptedFlips < activeWorkload.FlipActions;
    private float CookingDuration => SupportsBackgroundCooking ? backgroundDuration : activeWorkload.Duration;
    private float FinalTargetStart => Mathf.Clamp01(successStart - activeTimingBonus);
    private float FinalTargetEnd => Mathf.Clamp01(successEnd + activeTimingBonus +
        (CookingStationIndicator.UseWorldControls && CookingDuration > 0f
            ? CookingStationIndicator.PickupGraceSeconds / CookingDuration : 0f));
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
    private DishGrade uncollectedGradeRoll;

    void ICookingJobStation.ClearLegacyUiForTestCopy()
    {
        cookingUI = null;
        progressSlider = null;
        progressFillImage = null;
        statusText = null;
        foodImage = null;
    }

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
        if (CookingStationIndicator.UseWorldControls)
        {
            bool nearby = IsPlayerCloseEnough();
            worldIndicator?.SetNearby(nearby);
            if (nearby && isCooking && CookingStationIndicator.WantsCancel(this))
            {
                CancelAndClose();
                if (isCooking) ShowWorldMessage(interactionMessage);
                return;
            }
        }
        if (Time.timeScale <= 0f) return;
        bool canLeave = SupportsBackgroundCooking;
        if (canLeave && DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing)
            return;

        if (!isUIOpen)
        {
            if (canLeave && isCooking) AdvanceCookingProgress();
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (canLeave) HideUI();
            else CancelAndClose();
            return;
        }
        if (canLeave && isCooking && keyboard.xKey.wasPressedThisFrame)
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

        if (!CookingStationIndicator.UseWorldControls)
        {
            ShowUI();
            return;
        }

        if (!CookingStationIndicator.CanUseWorldControls) return;
        if (isCookingComplete)
        {
            PullProcessedItem();
            if (isCookingComplete) ShowWorldMessage(interactionMessage);
            return;
        }
        if (!isCooking)
        {
            if (!TryStartCooking()) ShowWorldMessage(interactionMessage);
            return;
        }
        if (IsFillingWater) return;
        if (!NeedsFlip && cookingProgress < FinalTargetStart)
        {
            ShowWorldMessage("아직 조리 중이에요");
            return;
        }

        HandleCookingAction();
        if (!isCookingComplete) return;
        PullProcessedItem();
        if (isCookingComplete) ShowWorldMessage(interactionMessage);
    }

    private void ShowWorldMessage(string message)
    {
        worldIndicator ??= new CookingStationIndicator(this, statusText?.font);
        worldIndicator.SetNearby(true);
        worldIndicator.ShowMessage(message);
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
        if (SupportsBackgroundCooking)
        {
            int extraFlips = cookingStyle == TimedCookingStyle.FlipThenStop ? activeWorkload.FlipActions - 1 : 0;
            backgroundDuration = activeWorkload.Duration + CookingTravelAllowance + extraFlips * 2f;
        }
        activeTimingBonus = EquipmentManager.CurrentUtility.cookingWindow;
        cookingMotion?.Begin(ingredient);
        if (processType != ItemProcessType.Boil) cookingVfx?.PlayLoop();

        UpdateFoodImage(ingredientInStation, Color.white);
        UpdateProgressUI();
        SetStatus(GetCookingInstruction());
        Sfx.Play(SfxId.CookStart);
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

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, resultItem, null, out string missing))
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

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, inventoryResult, slot.item, out string missing))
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
            UpdateProgressUI();
            SetStatus($"물 채우는 중... {waterFillElapsed / activeWorkload.WaterFillDuration:P0}");
            if (!IsFillingWater) cookingVfx?.PlayLoop();
            return;
        }
        cookingProgress = Mathf.Clamp01(cookingProgress + Time.deltaTime / CookingDuration);
        while (NeedsFlip)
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
        if (NeedsFlip)
        {
            float start, end;
            GetFlipWindow(attemptedFlips, out start, out end);
            bool inTime = IsInRange(cookingProgress, start, end);
            attemptedFlips++;
            RecordAction(inTime);
            cookingMotion?.Flip();
            Sfx.Play(SfxId.CookFlip);
            UpdateProgressUI();
            SetStatus(inTime ? $"뒤집기 성공! {attemptedFlips}/{activeWorkload.FlipActions}"
                : $"뒤집기 타이밍 실패 {attemptedFlips}/{activeWorkload.FlipActions} · 계속 조리할 수 있습니다");
            UpdateProgressUI();
            return;
        }
        FinishCooking(cookingProgress >= FinalTargetStart && cookingProgress <= FinalTargetEnd);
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
        Sfx.Play(isCookingSuccessful ? SfxId.CookSuccess : SfxId.CookFail);
        uncollectedGradeRoll = CookingRecipeIngredients.RollResult(pendingRecipe, pendingResult, isCookingSuccessful);
        cookedResultGrade = GetResultGrade();
        cookedPriceAdjustment = ingredientPriceAdjustment + successfulActions * successBonus - failedActions * failurePenalty;
        UpdateFoodImage(pendingResult, Color.white);
        UpdateProgressUI();
        SetStatus(GetCompleteInstruction());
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
        DishGrade outputGrade = GetResultGrade();

        if (!CookingRecipeIngredients.TryCollect(inventoryManager, pendingRecipe, outputItem, outputGrade,
                cookedPriceAdjustment, TryReturnItem, out string message))
        {
            SetStatus(message);
            return;
        }

        cookedResultGrade = outputGrade;
        RecordCollectedResult();
        Sfx.Play(SfxId.CookCollect);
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
                ? GetResultGrade()
                : ingredientDishGrade;

            if (!CookingRecipeIngredients.TryCollect(inventoryManager, isCookingComplete ? pendingRecipe : null, itemToReturn,
                    gradeToReturn, isCookingComplete ? cookedPriceAdjustment : ingredientPriceAdjustment, TryReturnItem, out string message))
            {
                SetStatus(message);
                return;
            }
            if (isCookingComplete)
            {
                cookedResultGrade = gradeToReturn;
                RecordCollectedResult();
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

    private string GetCompleteInstruction()
    {
        string price = DishGradeUtility.FormatPrice(pendingResult, GetResultGrade(), cookedPriceAdjustment);
        return SupportsBackgroundCooking
            ? $"E 결과 가져가기 · 가격 {price}원"
            : $"성공 {successfulActions} / 실패 {failedActions} · 가격 {price}원\nE키로 완성 요리 꺼내기";
    }

    private string GetCookingInstruction()
    {
        if (SupportsBackgroundCooking) return GetProgressMessage();
        if (IsFillingWater) return $"{stationName}에 물을 채웁니다";
        return cookingStyle == TimedCookingStyle.FlipThenStop
            ? $"{stationName} · {activeWorkload.Duration:0.#}초 · 뒤집기 {activeWorkload.FlipActions}회 / 노란 구간에서 E"
            : $"{stationName} · {activeWorkload.Duration:0.#}초 / 초록 구간에서 E";
    }

    private string GetProgressMessage()
    {
        if (SupportsBackgroundCooking)
        {
            if (IsFillingWater) return $"물 채우는 중... {waterFillElapsed / activeWorkload.WaterFillDuration:P0}";
            GetActionWindow(out float start, out float end);
            string action = NeedsFlip ? $"뒤집기 {attemptedFlips + 1}/{activeWorkload.FlipActions}" : "꺼내기";
            if (cookingProgress > end) return $"E {action} · 타이밍 지남";
            if (cookingProgress >= start) return $"E 지금 {action}";
            return $"{action}까지 {(start - cookingProgress) * CookingDuration:0.0}초";
        }

        float remaining = (1f - cookingProgress) * CookingDuration;
        if (NeedsFlip)
            return $"{remaining:0.0}초 남음 · 뒤집기 {attemptedFlips}/{activeWorkload.FlipActions} · 노란 구간에서 E";
        return $"{remaining:0.0}초 남음 · 초록 구간에서 E로 꺼내기";
    }

    private void ShowUI()
    {
        if (ovenView == null && SupportsBackgroundCooking && processType == ItemProcessType.Oven)
            ovenView = OvenCookingView.Attach(progressSlider, progressFillImage, statusText);

        isUIOpen = true;

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = true;
        }

        if (cookingUI != null)
        {
            cookingUI.SetActive(true);
        }

        if (SupportsBackgroundCooking && processType != ItemProcessType.Oven && cookingUI != null)
        {
            foreach (var label in cookingUI.GetComponentsInChildren<Text>(true))
            {
                if (label.name == "CloseHintText") label.text = "Esc 자리 비우기 · X 조리 취소";
                else if (label.name == "HintText") label.gameObject.SetActive(false);
            }
        }

        if (isCookingComplete) SetStatus(GetCompleteInstruction());
        else if (isCooking) SetStatus(GetProgressMessage());
        else SetStatus(SupportsBackgroundCooking ? $"E {stationName} 조리 시작" : $"E키를 눌러 {stationName} 조리를 시작하세요");
        UpdateProgressUI();
    }

    private void HideUI()
    {
        if (isUIOpen && Manager.Instance != null)
        {
            Manager.Instance.isInteracting = false;
        }
        isUIOpen = false;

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
        backgroundDuration = 0f;
        ingredientInStation = null;
        ingredientDishGrade = DishGrade.None;
        pendingResult = null;
        pendingRecipe = null;
        uncollectedGradeRoll = DishGrade.None;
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

        if (SupportsBackgroundCooking)
        {
            CookingStationPhase phase = GetCookingStationPhase();
            if (worldIndicator == null && phase != CookingStationPhase.Waiting)
                worldIndicator = new CookingStationIndicator(this, statusText?.font);
            if (worldIndicator != null)
            {
                Vector2? target = null;
                if (CookingStationIndicator.UseWorldControls && isCooking && !IsFillingWater)
                {
                    GetActionWindow(out float start, out float end);
                    target = new Vector2(start, end);
                }
                worldIndicator.SetNearby(IsPlayerCloseEnough());
                worldIndicator.Show(phase, IsFillingWater ? waterFillElapsed / activeWorkload.WaterFillDuration : cookingProgress,
                    target, NeedsFlip, attemptedFlips, NeedsFlip ? activeWorkload.FlipActions : 0);
            }
            if (ovenView != null)
            {
                ovenView.Refresh(phase, isCooking, FinalTargetStart, FinalTargetEnd);
                return;
            }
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

        if (NeedsFlip)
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

    SavedCookingJob ICookingJobStation.CaptureCookingJob(SaveAssetCatalog catalog)
    {
        if (ingredientInStation == null || pendingResult == null || (!isCooking && !isCookingComplete))
            return null;
        var job = SavedCookingJob.Pack(catalog, ingredientInStation, ingredientDishGrade, ingredientPriceAdjustment,
            pendingResult, cookedResultGrade, cookedPriceAdjustment, pendingRecipe);
        job.progress = cookingProgress;
        job.duration = backgroundDuration;
        job.timingBonus = activeTimingBonus;
        job.complete = isCookingComplete;
        job.uncollectedGradeRoll = uncollectedGradeRoll;
        job.successful = isCookingSuccessful;
        job.requiredActions = activeWorkload.FlipActions;
        job.completedActions = attemptedFlips;
        job.successfulActions = successfulActions;
        job.failedActions = failedActions;
        job.waterDuration = activeWorkload.WaterFillDuration;
        job.waterElapsed = waterFillElapsed;
        return job;
    }

    void ICookingJobStation.RestoreCookingJob(SavedCookingJob job, SaveAssetCatalog catalog)
    {
        ResetStationState();
        ingredientInStation = catalog.Resolve(job.ingredient.id);
        ingredientDishGrade = job.ingredient.grade;
        ingredientPriceAdjustment = job.ingredient.adjustment;
        pendingResult = catalog.Resolve(job.result.id);
        pendingRecipe = job.ResolveRecipe();
        cookingProgress = job.progress;
        backgroundDuration = job.duration;
        activeTimingBonus = job.timingBonus;
        activeWorkload = CookingWorkload.RestoreTimed(job.requiredActions, job.waterDuration);
        attemptedFlips = job.completedActions;
        successfulActions = job.successfulActions;
        failedActions = job.failedActions;
        waterFillElapsed = job.waterElapsed;
        isCooking = !job.complete;
        isCookingComplete = job.complete;
        isCookingSuccessful = job.successful;
        cookedResultGrade = job.result.grade;
        uncollectedGradeRoll = job.uncollectedGradeRoll;
        cookedPriceAdjustment = job.result.adjustment;
        if (isCooking)
        {
            cookingMotion?.Begin(ingredientInStation);
            if (processType == ItemProcessType.Boil && activeWorkload.WaterFillDuration > 0f)
                cookingMotion?.SetWaterFill(waterFillElapsed / activeWorkload.WaterFillDuration);
            if (!IsFillingWater) cookingVfx?.PlayLoop();
        }
        UpdateFoodImage(isCooking ? ingredientInStation : pendingResult, Color.white);
        UpdateProgressUI();
    }

    private void GetActionWindow(out float start, out float end)
    {
        if (!NeedsFlip)
        {
            start = FinalTargetStart;
            end = FinalTargetEnd;
            return;
        }
        GetFlipWindow(attemptedFlips, out start, out end);
        start = Mathf.Clamp01(start - activeTimingBonus);
        end = Mathf.Clamp01(end + activeTimingBonus);
    }

    private CookingStationPhase GetCookingStationPhase()
    {
        if (isCookingComplete)
        {
            if (isCookingSuccessful) return CookingStationPhase.Complete;
            return cookingProgress >= FinalTargetStart && cookingProgress < 1f
                ? CookingStationPhase.LowerGrade : CookingStationPhase.Failed;
        }
        if (!isCooking) return CookingStationPhase.Waiting;
        if (IsFillingWater) return CookingStationPhase.Preparing;
        GetActionWindow(out float start, out float end);
        if (cookingProgress > end) return CookingStationPhase.Late;
        if (cookingProgress >= start) return CookingStationPhase.Ready;
        return (start - cookingProgress) * CookingDuration <= CookingWarningSeconds
            ? CookingStationPhase.ReadySoon : CookingStationPhase.Baking;
    }

    private void SetStatus(string message)
    {
        interactionMessage = message;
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

    private DishGrade GetResultGrade()
    {
        if (uncollectedGradeRoll == DishGrade.None) return cookedResultGrade;
        DishGrade result = CookingRecipeIngredients.PreviewResult(pendingRecipe, uncollectedGradeRoll, isCookingSuccessful);
        if (SupportsBackgroundCooking && !isCookingSuccessful && result != DishGrade.None)
        {
            if (GetCookingStationPhase() != CookingStationPhase.LowerGrade)
                return DishGrade.Failed;
            if (result > DishGrade.Low) result--;
        }
        return result;
    }

    private void RecordCollectedResult()
    {
        if (uncollectedGradeRoll == DishGrade.None || pendingRecipe == null) return;
        uncollectedGradeRoll = DishGrade.None;
        RecipeBookManager.Instance?.RecordCollectedDish(pendingRecipe, cookedResultGrade, isCookingSuccessful);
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

