using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

[DisallowMultipleComponent]
[AddComponentMenu("Cooking/Stove Station")]
public class Stove : MonoBehaviour, IInteractable, ICookingJobStation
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

    private float heatingDuration;
    private float heatingElapsed;
    private CookingStationIndicator worldIndicator;
    private string interactionMessage;

    public bool SupportsBackgroundCooking => TavernUiTheme.Active;
    public ItemProcessType JobProcess => ItemProcessType.Stove;
    bool ICookingJobStation.HasPendingWork => isHeating || heatEnded;
    Item ICookingJobStation.PendingOutput => ingredientInStove != null ? pendingResult : null;
    CookingRecipe ICookingJobStation.PendingRecipe => pendingRecipe;
    bool ICookingJobStation.HasCompletedOutput => heatEnded;
    float ICookingJobStation.InteractionDistance => Manager.Instance != null ? Manager.Instance.interactDistance : 2f;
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
    private DishGrade uncollectedGradeRoll;
    private int ingredientPriceAdjustment;
    private int cookedPriceAdjustment;

    public float CurrentTemperature => currentTemperature;
    public float MaximumTemperature => maximumTemperature;
    public float SuccessMinimum => Mathf.Max(0, baseSuccessMinimum - GetUpgradeLevel() * levelRangeBonus - activeHeatTolerance);
    public float SuccessMaximum => Mathf.Min(maximumTemperature, baseSuccessMaximum + GetUpgradeLevel() * levelRangeBonus + activeHeatTolerance);

    void ICookingJobStation.ClearLegacyUiForTestCopy()
    {
        stoveUI = null;
        stoveHUD = null;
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

        if (CookingStationIndicator.UseWorldControls)
        {
            worldIndicator?.SetNearby(playerIsClose);
            if (playerIsClose && isHeating && CookingStationIndicator.WantsCancel(this))
            {
                CancelAndClose();
                if (isHeating) ShowWorldMessage(interactionMessage);
            }
            return;
        }

        if (!playerIsClose || Keyboard.current == null || !IsUIOpen() || Time.timeScale <= 0f ||
            (SupportsBackgroundCooking && DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing))
        {
            return;
        }

        var keyboard = Keyboard.current;
        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            if (SupportsBackgroundCooking) CloseUI();
            else CancelAndClose();
            return;
        }
        if (!SupportsBackgroundCooking) return;
        if (isHeating && keyboard.xKey.wasPressedThisFrame) CancelAndClose();
        else if (keyboard.eKey.wasPressedThisFrame) OnClick();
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

        if (CookingStationIndicator.UseWorldControls)
        {
            if (!CookingStationIndicator.CanUseWorldControls) return;
            if (isHeating && HeatProgress < GetWorldPickupWindow().x)
            {
                ShowWorldMessage("아직 가열 중이에요");
                return;
            }

            bool stopping = isHeating;
            bool collecting = stopping || heatEnded;
            OnClick();
            if (stopping && heatEnded) PullProcessedItem();
            if (heatEnded || (!collecting && !isHeating)) ShowWorldMessage(interactionMessage);
            return;
        }

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = true;
        }

        Show();
    }

    private void SetStatus(string message)
    {
        interactionMessage = message;
        stoveHUD?.ShowMessage(message);
    }

    private void ShowWorldMessage(string message)
    {
        worldIndicator ??= new CookingStationIndicator(this, stoveHUD?.MessageFont);
        worldIndicator.SetNearby(true);
        worldIndicator.ShowMessage(message);
    }

    public void OnClick()
    {
        if (Time.timeScale <= 0f || (SupportsBackgroundCooking && DailyReportManager.Instance != null &&
            DailyReportManager.Instance.IsClosingOrShowing)) return;
        if (!isHeating && !heatEnded)
        {
            if (!TryLoadIngredient())
            {
                return;
            }

            heatingDuration = CookingWorkload.Resolve(ingredientInStove, ItemProcessType.Stove, this).Duration;
            if (SupportsBackgroundCooking) heatingDuration += 6f;
            heatingElapsed = 0f;
            activeHeatTolerance = EquipmentManager.CurrentUtility.heatTolerance;
            currentTemperature = 0f;
            stoveHUD?.FoodImageChange(ingredientInStove);
            stoveHUD?.HeatStart();
            ShowHeatingInstruction();
            StartCoroutine(HeatUpRoutine());
            Sfx.Play(SfxId.CookStart);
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
        if (!SupportsBackgroundCooking) return;
        if (isHeating) ShowHeatingInstruction();
        else if (heatEnded) ShowHeatingResult();
        else SetStatus("E 가열 시작 · Esc 닫기");
    }

    private void ShowHeatingInstruction()
    {
        SetStatus(SupportsBackgroundCooking
            ? "노란 온도 구간에서 E · Esc 자리 비우기 · X 취소"
            : $"{ingredientInStove.itemName} · 가열 {heatingDuration:0.#}초 / 노란 온도 구간에서 중단");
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
            SetStatus("아이템 홀더가 연결되지 않았습니다");
            return false;
        }

        Item heldItem = playerFoodHolder.HeldItem;

        if (heldItem == null)
        {
            SetStatus("가열할 재료를 손에 들고 클릭하세요");
            return false;
        }

        if (!heldItem.TryGetProcessResult(
                ItemProcessType.Stove,
                out Item resultItem,
                out CookingRecipe requiredRecipe))
        {
            SetStatus("가열할 수 없는 아이템입니다");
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

        if (!playerFoodHolder.TryTakeItem(out ingredientInStove, out ingredientDishGrade, out ingredientPriceAdjustment))
        {
            SetStatus("재료를 가져오지 못했습니다");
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
            SetStatus("가열할 재료가 없습니다");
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

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, stoveResult, slot.item, out string missing))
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

        SetStatus(missingIngredients ?? (firstLockedRecipe != null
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
        bool inWindow = IsSuccessfulTemperature() || CookingStationIndicator.UseWorldControls &&
            IsPastTarget && HeatProgress <= GetWorldPickupWindow().y;
        isCookingSuccessful = inWindow && (!SupportsBackgroundCooking || heatingElapsed < heatingDuration);

        uncollectedGradeRoll = CookingRecipeIngredients.RollResult(pendingRecipe, pendingResult, isCookingSuccessful);
        cookedResultGrade = GetResultGrade();
        cookedPriceAdjustment = ingredientPriceAdjustment + (isCookingSuccessful ? successBonus : -failurePenalty);

        stoveHUD?.HeatStop();
        Sfx.Play(isCookingSuccessful ? SfxId.CookSuccess : SfxId.CookFail);

        stoveHUD?.FoodImageChange(pendingResult);
        ShowHeatingResult();
        UpdateIndicator();
    }

    private void ShowHeatingResult()
    {
        var price = DishGradeUtility.FormatPrice(pendingResult, GetResultGrade(), cookedPriceAdjustment);
        string result = isCookingSuccessful ? "성공" : "실패";
        if (SupportsBackgroundCooking && !isCookingSuccessful && IsPastTarget && heatingElapsed < heatingDuration)
            result = "타이밍 지남";
        SetStatus($"온도 판정 {result} · 가격 {price}원" +
            (SupportsBackgroundCooking ? "\nE 결과 가져가기 · Esc 닫기" : ""));
    }

    private void PullProcessedItem()
    {
        if (ingredientInStove == null || !heatEnded)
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

        stoveHUD?.FoodImageChange(outputItem);
        cookedResultGrade = outputGrade;
        RecordCollectedResult();
        Sfx.Play(SfxId.CookCollect);
        ResetStationState();
        CloseUI();
    }

    private void CancelAndClose()
    {
        if (ingredientInStove != null)
        {
            Item itemToReturn = heatEnded ? pendingResult : ingredientInStove;
            DishGrade gradeToReturn = heatEnded
                ? GetResultGrade()
                : ingredientDishGrade;

            if (!CookingRecipeIngredients.TryCollect(inventoryManager, heatEnded ? pendingRecipe : null, itemToReturn,
                    gradeToReturn, heatEnded ? cookedPriceAdjustment : ingredientPriceAdjustment, TryReturnItem, out string message))
            {
                SetStatus(message);
                return;
            }
            if (heatEnded)
            {
                cookedResultGrade = gradeToReturn;
                RecordCollectedResult();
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
        if (IsUIOpen() && Manager.Instance != null)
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
        heatingDuration = 0f;
        heatingElapsed = 0f;
        activeHeatTolerance = 0f;
        worldIndicator?.Show(CookingStationPhase.Waiting, 0f);
        ingredientInStove = null;
        ingredientDishGrade = DishGrade.None;
        pendingResult = null;
        pendingRecipe = null;
        uncollectedGradeRoll = DishGrade.None;
        cookedResultGrade = DishGrade.None;
        stoveHUD?.StoveHUDReset();
    }

    private DishGrade GetResultGrade()
    {
        if (uncollectedGradeRoll == DishGrade.None) return cookedResultGrade;
        DishGrade result = CookingRecipeIngredients.PreviewResult(pendingRecipe, uncollectedGradeRoll, isCookingSuccessful);
        if (FirstDayTutorial.GuidedGrill(pendingRecipe))
        {
            if (heatingElapsed >= heatingDuration) return DishGrade.Failed;
            if (!isCookingSuccessful) return DishGrade.Low;
            return result < DishGrade.Medium ? DishGrade.Medium : result;
        }
        if (SupportsBackgroundCooking && !isCookingSuccessful && result != DishGrade.None)
        {
            if (!IsPastTarget || heatingElapsed >= heatingDuration)
                return DishGrade.Failed;
            if (result > DishGrade.Low) result--;
        }
        return result;
    }

    private void RecordCollectedResult()
    {
        if (uncollectedGradeRoll == DishGrade.None || pendingRecipe == null) return;
        uncollectedGradeRoll = DishGrade.None;
        if (FirstDayTutorial.GuidedGrill(pendingRecipe))
            GameSaveManager.Instance.Discoveries.CountGuidedGrill();
        RecipeBookManager.Instance?.RecordCollectedDish(pendingRecipe, cookedResultGrade, isCookingSuccessful);
    }

    private int GetUpgradeLevel()
    {
        return CookingToolUpgradeManager.Instance != null
            ? CookingToolUpgradeManager.Instance.GetLevel(this) : 0;
    }

    private bool IsCooling => ingredientInStove != null && ingredientInStove.heatProfile == ItemHeatProfile.Cooling;
    private bool IsPastTarget => IsCooling ? currentTemperature < SuccessMinimum : currentTemperature > SuccessMaximum;

    private float HeatProgress => heatingDuration > 0f ? Mathf.Clamp01(heatingElapsed / heatingDuration) : 0f;

    private Vector2 GetWorldPickupWindow()
    {
        float start = ProgressAtTemperature(IsCooling ? SuccessMaximum : SuccessMinimum);
        float end = ProgressAtTemperature(IsCooling ? SuccessMinimum : SuccessMaximum);
        float grace = heatingDuration > 0f ? CookingStationIndicator.PickupGraceSeconds / heatingDuration : 0f;
        return new Vector2(start, Mathf.Clamp01(end + grace));
    }

    private float ProgressAtTemperature(float temperature)
    {
        float ratio = Mathf.Clamp01(temperature / Mathf.Max(1f, maximumTemperature));
        return ingredientInStove.heatProfile switch
        {
            ItemHeatProfile.Cooling => 1f - ratio,
            ItemHeatProfile.Accelerating => Mathf.Sqrt(ratio),
            ItemHeatProfile.Decelerating => 1f - Mathf.Sqrt(1f - ratio),
            _ => ratio
        };
    }

    private float TemperatureAt(float progress)
    {
        float t = Mathf.Clamp01(progress);
        return ingredientInStove.heatProfile switch
        {
            ItemHeatProfile.Cooling => maximumTemperature * (1f - t),
            ItemHeatProfile.Accelerating => maximumTemperature * t * t,
            ItemHeatProfile.Decelerating => maximumTemperature * (1f - (1f - t) * (1f - t)),
            _ => maximumTemperature * t
        };
    }

    private IEnumerator HeatUpRoutine()
    {
        isHeating = true;
        cookingVfx?.PlayLoop();
        while (isHeating && heatingElapsed < heatingDuration)
        {
            currentTemperature = TemperatureAt(heatingElapsed / heatingDuration);
            UpdateIndicator();
            yield return null;
            if (!SupportsBackgroundCooking || DailyReportManager.Instance == null ||
                !DailyReportManager.Instance.IsClosingOrShowing)
                heatingElapsed = Mathf.Min(heatingDuration, heatingElapsed + Time.deltaTime);
        }
        if (isHeating)
        {
            currentTemperature = TemperatureAt(1f);
            StopHeating();
        }
    }

    private void UpdateIndicator()
    {
        if (!SupportsBackgroundCooking) return;
        worldIndicator ??= new CookingStationIndicator(this, stoveHUD?.MessageFont);
        bool worldControls = CookingStationIndicator.UseWorldControls;
        worldIndicator.SetNearby(IsPlayerCloseEnough());
        Vector2? timingWindow = worldControls && !heatEnded ? GetWorldPickupWindow() : (Vector2?)null;
        CookingStationPhase phase;
        if (heatEnded)
        {
            if (isCookingSuccessful) phase = CookingStationPhase.Complete;
            else if (IsPastTarget && heatingElapsed < heatingDuration) phase = CookingStationPhase.LowerGrade;
            else phase = CookingStationPhase.Failed;
        }
        else if (IsSuccessfulTemperature() || timingWindow is Vector2 window && HeatProgress >= window.x && HeatProgress <= window.y)
            phase = CookingStationPhase.Ready;
        else if (IsPastTarget) phase = CookingStationPhase.Late;
        else
        {
            float futureTemperature = TemperatureAt((heatingElapsed + 1.5f) / heatingDuration);
            bool approaching = IsCooling ? futureTemperature <= SuccessMaximum : futureTemperature >= SuccessMinimum;
            phase = approaching ? CookingStationPhase.ReadySoon : CookingStationPhase.Baking;
        }
        worldIndicator.Show(phase, HeatProgress, timingWindow);
    }

    SavedCookingJob ICookingJobStation.CaptureCookingJob(SaveAssetCatalog catalog)
    {
        if (ingredientInStove == null || pendingResult == null || (!isHeating && !heatEnded)) return null;
        var job = SavedCookingJob.Pack(catalog, ingredientInStove, ingredientDishGrade, ingredientPriceAdjustment,
            pendingResult, cookedResultGrade, cookedPriceAdjustment, pendingRecipe);
        job.progress = heatingElapsed / heatingDuration;
        job.duration = heatingDuration;
        job.timingBonus = activeHeatTolerance;
        job.complete = heatEnded;
        job.uncollectedGradeRoll = uncollectedGradeRoll;
        job.successful = isCookingSuccessful;
        return job;
    }

    void ICookingJobStation.RestoreCookingJob(SavedCookingJob job, SaveAssetCatalog catalog)
    {
        ResetStationState();
        ingredientInStove = catalog.Resolve(job.ingredient.id);
        ingredientDishGrade = job.ingredient.grade;
        ingredientPriceAdjustment = job.ingredient.adjustment;
        pendingResult = catalog.Resolve(job.result.id);
        pendingRecipe = job.ResolveRecipe();
        heatingDuration = job.duration;
        heatingElapsed = job.progress * heatingDuration;
        activeHeatTolerance = job.timingBonus;
        currentTemperature = TemperatureAt(job.progress);
        heatEnded = job.complete;
        isCookingSuccessful = job.successful;
        cookedResultGrade = job.result.grade;
        uncollectedGradeRoll = job.uncollectedGradeRoll;
        cookedPriceAdjustment = job.result.adjustment;
        if (heatEnded)
        {
            stoveHUD?.HeatStop();
            stoveHUD?.FoodImageChange(pendingResult);
            ShowHeatingResult();
            UpdateIndicator();
        }
        else
        {
            stoveHUD?.FoodImageChange(ingredientInStove);
            stoveHUD?.HeatStart();
            ShowHeatingInstruction();
            StartCoroutine(HeatUpRoutine());
        }
    }
}

