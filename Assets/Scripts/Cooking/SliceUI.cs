using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
public class SliceUI : MonoBehaviour, IInteractable, ICookingJobStation
{
    [Header("Inventory")]
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private PlayerFoodHolder playerFoodHolder;

    [Header("UI")]
    [SerializeField] private GameObject cookingUI;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private Image progressFillImage;
    [SerializeField] private Text statusText;
    [SerializeField] private Image foodImage;
    [SerializeField] private GameObject sliceEffectPrefab;
    [SerializeField] private RectTransform sliceEffectArea;
    [SerializeField] private float interactDistance = 2f;
    [SerializeField] private float sliceEffectLifetime = 0.2f;
    [SerializeField] private Vector2 sliceEffectRandomRange = new Vector2(80f, 40f);
    [SerializeField] private Vector2 sliceEffectScaleRange = new Vector2(0.8f, 1.2f);
    [SerializeField] private float sliceEffectRotationRange = 35f;
    [SerializeField] private float completeMessageDuration = 0.5f;
    [SerializeField] private Color lowProgressColor = new Color(0.9f, 0.25f, 0.2f);
    [SerializeField] private Color middleProgressColor = new Color(1f, 0.75f, 0.2f);
    [SerializeField] private Color highProgressColor = new Color(0.25f, 0.85f, 0.35f);

    private CookingStationVfx cookingVfx;
    private CookingToolMotion cookingMotion;
    private int requiredSlices;
    private CookingStationIndicator worldIndicator;
    private string interactionMessage;

    public bool SupportsBackgroundCooking => TavernUiTheme.Active;
    public ItemProcessType JobProcess => ItemProcessType.Slice;
    bool ICookingJobStation.HasPendingWork => isCooking || isShowingCompleteMessage;
    Item ICookingJobStation.PendingOutput => sourceItem != null ? pendingResult : null;
    CookingRecipe ICookingJobStation.PendingRecipe => pendingRecipe;
    bool ICookingJobStation.HasCompletedOutput => resultPrepared;
    float ICookingJobStation.InteractionDistance => interactDistance;
    private int completedSlices;
    private bool isUIOpen;
    private bool isCooking;
    private bool isShowingCompleteMessage;
    private float cookingProgress;
    private Item sourceItem;
    private DishGrade sourceDishGrade;
    private Item pendingResult;
    private CookingRecipe pendingRecipe;
    private int sourcePriceAdjustment;
    private bool resultPrepared;
    private DishGrade preparedGrade;
    private DishGrade uncollectedGradeRoll;

    void ICookingJobStation.ClearLegacyUiForTestCopy()
    {
        cookingUI = null;
        progressSlider = null;
        progressFillImage = null;
        statusText = null;
        foodImage = null;
        sliceEffectArea = null;
    }

    private void Awake()
    {
        cookingVfx = CookingStationVfx.Attach(this, ItemProcessType.Slice, foodImage);
        cookingMotion = CookingToolMotion.Attach(this, ItemProcessType.Slice, foodImage);
        ResetProgress();
        UpdateFoodImage(null, Color.white);
        HideUI();
    }

    private void Update()
    {
        if (CookingStationIndicator.UseWorldControls)
        {
            bool nearby = IsPlayerCloseEnough();
            worldIndicator?.SetNearby(nearby);
            if (nearby && isCooking && !resultPrepared && CookingStationIndicator.WantsCancel(this))
            {
                CancelAndClose();
                if (isCooking) ShowWorldMessage();
            }
            return;
        }

        if (!isUIOpen || isShowingCompleteMessage || Keyboard.current == null || Time.timeScale <= 0f)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (SupportsBackgroundCooking) HideUI();
            else CancelAndClose();
            return;
        }
        if (SupportsBackgroundCooking && isCooking && !resultPrepared && Keyboard.current.xKey.wasPressedThisFrame)
        {
            CancelAndClose();
            return;
        }

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            AddCookingProgress();
            return;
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

        if (!CookingStationIndicator.CanUseWorldControls || isShowingCompleteMessage) return;
        if (!isCooking)
        {
            if (TryStartCooking()) UpdateProgressUI();
            else ShowWorldMessage();
            return;
        }

        bool collecting = resultPrepared;
        AddCookingProgress();
        if (collecting && resultPrepared) ShowWorldMessage();
    }

    private void ShowWorldMessage()
    {
        worldIndicator ??= new CookingStationIndicator(this, statusText?.font);
        worldIndicator.SetNearby(true);
        worldIndicator.ShowMessage(interactionMessage);
    }

    private bool IsPlayerCloseEnough()
    {
        if (playerFoodHolder == null)
        {
            return false;
        }

        float distance = Vector2.Distance(transform.position, playerFoodHolder.transform.position);
        return distance <= interactDistance;
    }


    private void AddCookingProgress()
    {
        if (resultPrepared) { CompleteCooking(); return; }
        if (cookingMotion != null && cookingMotion.IsActing) return;
        if (!isCooking && !TryStartCooking()) return;
        completedSlices++;
        cookingProgress = Mathf.Clamp01((float)completedSlices / requiredSlices);
        cookingMotion?.Chop();
        Sfx.Play(SfxId.Chop);
        PlaySliceEffect();
        UpdateProgressUI();
        if (completedSlices >= requiredSlices)
        {
            if (CookingStationIndicator.UseWorldControls) PrepareResult();
            else CompleteCooking();
            return;
        }
        SetStatus($"손질 {completedSlices} / {requiredSlices}회");
    }

    private void PlaySliceEffect()
    {
        if (cookingVfx != null && cookingVfx.HasFrames)
        {
            cookingVfx.PlayOnce();
            return;
        }

        if (sliceEffectPrefab == null || sliceEffectArea == null)
        {
            return;
        }

        GameObject effect = Instantiate(sliceEffectPrefab, sliceEffectArea);
        RectTransform effectRect = effect.GetComponent<RectTransform>();

        if (effectRect != null)
        {
            effectRect.anchoredPosition = new Vector2(
                Random.Range(-sliceEffectRandomRange.x, sliceEffectRandomRange.x),
                Random.Range(-sliceEffectRandomRange.y, sliceEffectRandomRange.y)
            );

            effectRect.localRotation = Quaternion.Euler(
                0f,
                0f,
                Random.Range(-sliceEffectRotationRange, sliceEffectRotationRange)
            );

            float randomScale = Random.Range(sliceEffectScaleRange.x, sliceEffectScaleRange.y);
            effectRect.localScale = Vector3.one * randomScale;
        }

        if (sliceEffectLifetime > 0f)
        {
            Destroy(effect, sliceEffectLifetime);
        }
    }



    private bool TryStartCooking()
    {
        if (playerFoodHolder == null)
        {
            SetStatus("아이템 홀더 없음");
            return false;
        }

        Item heldItem = playerFoodHolder.HeldItem;

        if (heldItem == null)
        {
            if (!TryTakeSliceIngredientFromInventory(
                    out Item inventoryIngredient,
                    out DishGrade inventoryIngredientGrade,
                    out Item inventoryResult,
                    out CookingRecipe inventoryRecipe))
            {
                return false;
            }

            sourceItem = inventoryIngredient;
            sourceDishGrade = inventoryIngredientGrade;
            pendingResult = inventoryResult;
            pendingRecipe = inventoryRecipe;
            isCooking = true;
            requiredSlices = CookingWorkload.Resolve(sourceItem, ItemProcessType.Slice, this).SliceActions;
            completedSlices = 0;
            cookingMotion?.Begin(sourceItem);
            UpdateFoodImage(sourceItem, Color.white);
            SetStatus("손질 시작! E키를 눌러 손질!");
            return true;
        }

        if (!heldItem.TryGetProcessResult(
                ItemProcessType.Slice,
                out Item resultItem,
                out CookingRecipe requiredRecipe))
        {
            SetStatus("손질할 수 없는 아이템입니다");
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

        if (!playerFoodHolder.TryTakeItem(out Item consumedItem, out DishGrade consumedGrade, out sourcePriceAdjustment))
        {
            SetStatus("재료를 가져오지 못했습니다");
            return false;
        }

        sourceItem = consumedItem;
        sourceDishGrade = consumedGrade;
        pendingResult = resultItem;
        pendingRecipe = requiredRecipe;
        isCooking = true;
        requiredSlices = CookingWorkload.Resolve(sourceItem, ItemProcessType.Slice, this).SliceActions;
        completedSlices = 0;
        cookingMotion?.Begin(sourceItem);
        UpdateFoodImage(sourceItem, Color.white);
        SetStatus("손질 시작! E키를 눌러 손질!");
        return true;
    }

    private bool TryTakeSliceIngredientFromInventory(
        out Item ingredientItem,
        out DishGrade ingredientGrade,
        out Item resultItem,
        out CookingRecipe recipe)
    {
        ingredientItem = null;
        ingredientGrade = DishGrade.None;
        resultItem = null;
        recipe = null;

        if (inventoryManager == null)
        {
            SetStatus($"손질할 재료가 없습니다");
            return false;
        }

        CookingRecipe firstLockedRecipe = null;
        string missingIngredients = null;

        for (int i = 0; i < inventoryManager.items.Count; i++)
        {
            InventorySlot slot = inventoryManager.items[i];

            if (slot.item == null || slot.count <= 0 ||
                !slot.item.TryGetProcessResult(
                    ItemProcessType.Slice,
                    out Item sliceResult,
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

            if (!CookingRecipeIngredients.CanFinish(inventoryManager, requiredRecipe, sliceResult, slot.item, out string missing))
            {
                missingIngredients ??= missing;
                continue;
            }

            sourcePriceAdjustment = slot.priceAdjustment;
            inventoryManager.RemoveItem(slot.item, slot.dishGrade, slot.priceAdjustment);
            ingredientItem = slot.item;
            ingredientGrade = slot.dishGrade;
            resultItem = sliceResult;
            recipe = requiredRecipe;
            return true;
        }

        SetStatus(missingIngredients ?? (firstLockedRecipe != null
            ? RecipeBookManager.GetLockedMessage(firstLockedRecipe)
            : $"손질할 재료가 없습니다"));
        return false;
    }

    private void PrepareResult()
    {
        if (resultPrepared || pendingResult == null) return;
        uncollectedGradeRoll = CookingRecipeIngredients.RollResult(pendingRecipe, pendingResult);
        resultPrepared = true;
        preparedGrade = GetResultGrade();
    }

    private void CompleteCooking()
    {
        if (!isCooking || pendingResult == null)
            return;
        PrepareResult();
        preparedGrade = GetResultGrade();
        if (!CookingRecipeIngredients.TryCollect(inventoryManager, pendingRecipe, pendingResult, preparedGrade,
                sourcePriceAdjustment, TryReturnItem, out string message))
        {
            SetStatus(message);
            return;
        }

        isCooking = false;
        UpdateProgressUI();
        RecordCollectedResult();
        Sfx.Play(SfxId.CookCollect);
        UpdateFoodImage(pendingResult, Color.white);
        SetStatus(GetGradeResultMessage(preparedGrade));

        pendingResult = null;
        pendingRecipe = null;
        sourceItem = null;
        sourceDishGrade = DishGrade.None;
        StartCoroutine(HideAfterCompleteMessageRoutine());
    }

    private void CancelAndClose()
    {
        if (isCooking && sourceItem != null && !CookingRecipeIngredients.TryCollect(
                inventoryManager, resultPrepared ? pendingRecipe : null, resultPrepared ? pendingResult : sourceItem,
                resultPrepared ? GetResultGrade() : sourceDishGrade, sourcePriceAdjustment, TryReturnItem, out string message))
        {
            SetStatus(message);
            return;
        }

        if (resultPrepared)
        {
            preparedGrade = GetResultGrade();
            RecordCollectedResult();
        }
        isCooking = false;
        sourceItem = null;
        sourceDishGrade = DishGrade.None;
        pendingResult = null;
        pendingRecipe = null;
        UpdateFoodImage(null, Color.white);
        ResetProgress();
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

    private DishGrade GetResultGrade()
    {
        if (uncollectedGradeRoll == DishGrade.None) return preparedGrade;
        DishGrade result = CookingRecipeIngredients.PreviewResult(pendingRecipe, uncollectedGradeRoll);
        return result;
    }

    private void RecordCollectedResult()
    {
        if (uncollectedGradeRoll == DishGrade.None || pendingRecipe == null) return;
        uncollectedGradeRoll = DishGrade.None;
        RecipeBookManager.Instance?.RecordCollectedDish(pendingRecipe, preparedGrade, true);
    }

    private int GetUpgradeLevel()
    {
        return CookingToolUpgradeManager.Instance != null
            ? CookingToolUpgradeManager.Instance.GetLevel(this) : 0;
    }

    private static string GetGradeResultMessage(DishGrade grade)
    {
        return grade == DishGrade.None
            ? "손질 완료"
            : $"{DishGradeUtility.GetName(grade)} {DishGradeUtility.GetStars(grade)} 완성!";
    }

    private void ShowUI()
    {
        isUIOpen = true;
        if (cookingUI != null)
            foreach (var label in cookingUI.GetComponentsInChildren<Text>(true))
            {
                if (label.name == "HintText") label.text = "E키를 한 번씩 눌러 재료를 손질하세요";
                if (SupportsBackgroundCooking && label.name == "CloseHintText")
                    label.text = resultPrepared ? "Esc 자리 비우기" : "Esc 자리 비우기 · X 손질 취소";
            }

        if (Manager.Instance != null)
        {
            Manager.Instance.isInteracting = true;
        }

        if (cookingUI != null)
        {
            cookingUI.SetActive(true);
        }

        if (isCooking)
        {
            cookingMotion?.Begin(sourceItem);
            SetStatus(resultPrepared ? "E 결과 가져가기" : $"손질 {completedSlices} / {requiredSlices}회");
        }
        else SetStatus("E키를 눌러 손질!");
    }

    private void HideUI()
    {
        cookingVfx?.Stop();
        cookingMotion?.ResetMotion();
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

    private IEnumerator HideAfterCompleteMessageRoutine()
    {
        isShowingCompleteMessage = true;

        yield return new WaitForSeconds(completeMessageDuration);

        isShowingCompleteMessage = false;
        UpdateFoodImage(null, Color.white);
        ResetProgress();
        HideUI();
    }

    private void ResetProgress()
    {
        completedSlices = 0;
        requiredSlices = 0;
        cookingMotion?.ResetMotion();
        sourcePriceAdjustment = 0;
        resultPrepared = false;
        uncollectedGradeRoll = DishGrade.None;
        preparedGrade = DishGrade.None;
        cookingProgress = 0f;
        UpdateProgressUI();
    }

    private void UpdateProgressUI()
    {
        float progress = Mathf.Clamp01(cookingProgress);

        if (progressSlider != null)
        {
            progressSlider.value = progress;
        }

        UpdateProgressColor(progress);
        if (!SupportsBackgroundCooking) return;
        if (isCooking) worldIndicator ??= new CookingStationIndicator(this, statusText?.font);
        worldIndicator?.SetNearby(IsPlayerCloseEnough());
        worldIndicator?.Show(isCooking
            ? (resultPrepared || completedSlices >= requiredSlices ? CookingStationPhase.Complete : CookingStationPhase.Paused)
            : CookingStationPhase.Waiting, progress, completedActions: completedSlices,
            requiredActions: requiredSlices);
    }

    private void UpdateProgressColor(float progress)
    {
        if (progressFillImage == null)
        {
            return;
        }

        if (progress < 0.5f)
        {
            progressFillImage.color = Color.Lerp(lowProgressColor, middleProgressColor, progress / 0.5f);
            return;
        }

        progressFillImage.color = Color.Lerp(middleProgressColor, highProgressColor, (progress - 0.5f) / 0.5f);
    }

    private void SetStatus(string message)
    {
        interactionMessage = message;
        if (statusText != null)
        {
            statusText.text = message;
        }
    }

    private void UpdateFoodImage(Item item, Color color)
    {
        if (foodImage == null)
        {
            return;
        }

        foodImage.sprite = item != null ? item.icon : null;
        foodImage.color = color;
        foodImage.preserveAspect = true;
        foodImage.enabled = item != null && item.icon != null;
    }

    SavedCookingJob ICookingJobStation.CaptureCookingJob(SaveAssetCatalog catalog)
    {
        if (!isCooking || sourceItem == null || pendingResult == null) return null;
        var job = SavedCookingJob.Pack(catalog, sourceItem, sourceDishGrade, sourcePriceAdjustment,
            pendingResult, preparedGrade, sourcePriceAdjustment, pendingRecipe);
        job.requiredActions = requiredSlices;
        job.completedActions = completedSlices;
        job.complete = resultPrepared;
        job.uncollectedGradeRoll = uncollectedGradeRoll;
        return job;
    }

    void ICookingJobStation.RestoreCookingJob(SavedCookingJob job, SaveAssetCatalog catalog)
    {
        ResetProgress();
        sourceItem = catalog.Resolve(job.ingredient.id);
        sourceDishGrade = job.ingredient.grade;
        sourcePriceAdjustment = job.ingredient.adjustment;
        pendingResult = catalog.Resolve(job.result.id);
        pendingRecipe = job.ResolveRecipe();
        requiredSlices = job.requiredActions;
        completedSlices = job.completedActions;
        resultPrepared = job.complete;
        preparedGrade = job.result.grade;
        uncollectedGradeRoll = job.uncollectedGradeRoll;
        cookingProgress = (float)completedSlices / requiredSlices;
        isCooking = true;
        if (CookingStationIndicator.UseWorldControls) cookingMotion?.Begin(sourceItem);
        UpdateFoodImage(sourceItem, Color.white);
        UpdateProgressUI();
    }

    private void Reset()
    {
        Collider2D interactCollider = GetComponent<Collider2D>();
        interactCollider.isTrigger = true;
    }
}

