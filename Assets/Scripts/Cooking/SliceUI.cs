using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[RequireComponent(typeof(Collider2D))]
public class SliceUI : MonoBehaviour, IInteractable
{
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private PlayerFoodHolder playerFoodHolder;
    [SerializeField] private FoodData slicedFoodResult;
    [SerializeField] private GameObject cookingUI;
    [SerializeField] private Slider progressSlider;
    [SerializeField] private Image progressFillImage;
    [SerializeField] private Text statusText;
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

    private void Awake()
    {
        ResetProgress();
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
            HideUI();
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
        if (!IsPlayerCloseEnough())
        {
            return;
        }

        ShowUI();
    }


    private bool IsPlayerCloseEnough()
    {
        if (playerInventory == null)
        {
            return false;
        }

        float distance = Vector2.Distance(transform.position, playerInventory.transform.position);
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
        if (playerInventory == null)
        {
            SetStatus("인벤토리 없음");
            return false;
        }

        if (playerFoodHolder != null && playerFoodHolder.HasFood)
        {
            SetStatus("손에 든 음식을 먼저 내려놓으세요");
            return false;
        }

        if (!playerInventory.UseIngredient())
        {
            SetStatus("재료 부족");
            return false;
        }

        isCooking = true;
        SetStatus("손질 시작! E키를 눌러 손질!");
        return true;
    }

    private void CompleteCooking()
    {
        playerInventory.AddCookedFood();
        TryHoldSlicedFood();

        isCooking = false;
        SetStatus("완료");
        StartCoroutine(HideAfterCompleteMessageRoutine());
    }

    private void TryHoldSlicedFood()
    {
        if (playerFoodHolder == null || slicedFoodResult == null)
        {
            return;
        }

        playerFoodHolder.TryHoldFood(slicedFoodResult);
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

    private void Reset()
    {
        Collider2D interactCollider = GetComponent<Collider2D>();
        interactCollider.isTrigger = true;
    }
}
