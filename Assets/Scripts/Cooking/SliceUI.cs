using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
public class SliceUI : MonoBehaviour, IInteractable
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
    [SerializeField] private float progressPerPress = 0.05f;
    [SerializeField] private float progressDecaySpeed = 0.15f;
    [SerializeField] private float sliceEffectLifetime = 0.2f;
    [SerializeField] private Vector2 sliceEffectRandomRange = new Vector2(80f, 40f);
    [SerializeField] private Vector2 sliceEffectScaleRange = new Vector2(0.8f, 1.2f);
    [SerializeField] private float sliceEffectRotationRange = 35f;
    [SerializeField] private float completeMessageDuration = 0.5f;
    [SerializeField] private Color lowProgressColor = new Color(0.9f, 0.25f, 0.2f);
    [SerializeField] private Color middleProgressColor = new Color(1f, 0.75f, 0.2f);
    [SerializeField] private Color highProgressColor = new Color(0.25f, 0.85f, 0.35f);

    private bool isUIOpen;
    private bool isCooking;
    private bool isShowingCompleteMessage;
    private float cookingProgress;
    private Item sourceItem;
    private Item pendingResult;

    private void Awake()
    {
        ResetProgress();
        UpdateFoodImage(null, Color.white);
        HideUI();
    }

    private void Update()
    {
        if (!isUIOpen || isShowingCompleteMessage || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelAndClose();
            return;
        }

        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            AddCookingProgress();
            return;
        }

        DecayCookingProgress();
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

        float distance = Vector2.Distance(transform.position, playerFoodHolder.transform.position);
        return distance <= interactDistance;
    }


    private void AddCookingProgress()
    {
        if (!isCooking && !TryStartCooking())
        {
            return;
        }

        cookingProgress += progressPerPress;
        PlaySliceEffect();
        UpdateProgressUI();

        if (cookingProgress >= 1f)
        {
            CompleteCooking();
            return;
        }

        SetStatus($"손질중... {Mathf.FloorToInt(cookingProgress * 100f)}%");
    }

    private void PlaySliceEffect()
    {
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

    private void DecayCookingProgress()
    {
        if (!isCooking || cookingProgress <= 0f)
        {
            return;
        }

        cookingProgress -= progressDecaySpeed * Time.deltaTime;
        cookingProgress = Mathf.Max(0f, cookingProgress);
        UpdateProgressUI();
        SetStatus($"손질중... {Mathf.RoundToInt(cookingProgress * 100f)}%");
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
            if (!TryTakeSliceIngredientFromInventory(out Item inventoryIngredient, out Item inventoryResult))
            {
                SetStatus("손질할 재료가 없습니다");
                return false;
            }

            sourceItem = inventoryIngredient;
            pendingResult = inventoryResult;
            isCooking = true;
            UpdateFoodImage(sourceItem, Color.white);
            SetStatus("손질 시작! E키를 눌러 손질!");
            return true;
        }

        if (!heldItem.TryGetProcessResult(ItemProcessType.Slice, out Item resultItem))
        {
            SetStatus("손질할 수 없는 아이템입니다");
            return false;
        }

        if (!playerFoodHolder.TryTakeItem(out Item consumedItem))
        {
            SetStatus("재료를 가져오지 못했습니다");
            return false;
        }

        sourceItem = consumedItem;
        pendingResult = resultItem;
        isCooking = true;
        UpdateFoodImage(sourceItem, Color.white);
        SetStatus("손질 시작! E키를 눌러 손질!");
        return true;
    }

    private bool TryTakeSliceIngredientFromInventory(out Item ingredientItem, out Item resultItem)
    {
        ingredientItem = null;
        resultItem = null;

        if (inventoryManager == null)
        {
            return false;
        }

        for (int i = 0; i < inventoryManager.items.Count; i++)
        {
            InventorySlot slot = inventoryManager.items[i];

            if (slot.item == null || slot.count <= 0 ||
                !slot.item.TryGetProcessResult(ItemProcessType.Slice, out Item sliceResult))
            {
                continue;
            }

            inventoryManager.RemoveItem(slot.item);
            ingredientItem = slot.item;
            resultItem = sliceResult;
            return true;
        }

        return false;
    }

    private void CompleteCooking()
    {
        bool receivedResult = playerFoodHolder.TryHoldItem(pendingResult);

        isCooking = false;

        if (receivedResult || inventoryManager != null)
        {
            UpdateFoodImage(pendingResult, Color.white);
        }

        if (!receivedResult && inventoryManager != null)
        {
            inventoryManager.AddItem(pendingResult);
            SetStatus("손이 비어 있지 않아 인벤토리에 보관했습니다");
        }
        else if (!receivedResult)
        {
            SetStatus("결과 아이템을 받을 수 없습니다");
            return;
        }
        else
        {
            SetStatus("완료");
        }

        pendingResult = null;
        sourceItem = null;
        StartCoroutine(HideAfterCompleteMessageRoutine());
    }

    private void CancelAndClose()
    {
        if (isCooking && sourceItem != null && !TryReturnItem(sourceItem))
        {
            SetStatus("재료를 돌려줄 공간이 없어 닫을 수 없습니다");
            return;
        }

        isCooking = false;
        sourceItem = null;
        pendingResult = null;
        UpdateFoodImage(null, Color.white);
        ResetProgress();
        HideUI();
    }

    private bool TryReturnItem(Item item)
    {
        if (item == null)
        {
            return true;
        }

        if (playerFoodHolder != null && playerFoodHolder.TryHoldItem(item))
        {
            return true;
        }

        if (inventoryManager != null)
        {
            inventoryManager.AddItem(item);
            return true;
        }

        return false;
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

        SetStatus("E키를 눌러 손질!");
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

    private void Reset()
    {
        Collider2D interactCollider = GetComponent<Collider2D>();
        interactCollider.isTrigger = true;
    }
}
