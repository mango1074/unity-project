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

    private WaitForSeconds waitLong;
    private WaitForSeconds waitShort;
    private int waitNum = 1;
    private bool isHeating;
    private bool heatEnded;
    private bool isCookingSuccessful;
    private float currentTemperature;
    private Item ingredientInStove;
    private Item pendingResult;

    public float CurrentTemperature => currentTemperature;
    public float MaximumTemperature => maximumTemperature;
    public float SuccessMinimum => baseSuccessMinimum - (GetStoveLevel() - 1) * levelRangeBonus;
    public float SuccessMaximum => baseSuccessMaximum + (GetStoveLevel() - 1) * levelRangeBonus;

    private void Awake()
    {
        waitLong = new WaitForSeconds(0.1f);
        waitShort = new WaitForSeconds(0.001f);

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
        if (!isHeating && !heatEnded)
        {
            if (!TryLoadIngredient())
            {
                return;
            }

            currentTemperature = 0f;
            stoveHUD?.FoodImageChange(ingredientInStove);
            stoveHUD?.HeatStart();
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

        if (!heldItem.TryGetProcessResult(ItemProcessType.Stove, out Item resultItem))
        {
            stoveHUD?.ShowMessage("가열할 수 없는 아이템입니다");
            return false;
        }

        if (!playerFoodHolder.TryTakeItem(out ingredientInStove))
        {
            stoveHUD?.ShowMessage("재료를 가져오지 못했습니다");
            return false;
        }

        pendingResult = resultItem;
        return true;
    }

    private bool TryLoadIngredientFromInventory()
    {
        if (inventoryManager == null)
        {
            stoveHUD?.ShowMessage("가열할 재료가 없습니다");
            return false;
        }

        for (int i = 0; i < inventoryManager.items.Count; i++)
        {
            InventorySlot slot = inventoryManager.items[i];

            if (slot.item == null || slot.count <= 0 ||
                !slot.item.TryGetProcessResult(ItemProcessType.Stove, out Item stoveResult))
            {
                continue;
            }

            ingredientInStove = slot.item;
            pendingResult = stoveResult;
            inventoryManager.RemoveItem(slot.item);
            return true;
        }

        stoveHUD?.ShowMessage("가열할 재료가 없습니다");
        return false;
    }

    private void StopHeating()
    {
        isHeating = false;
        heatEnded = true;
        isCookingSuccessful = IsSuccessfulTemperature();
        stoveHUD?.HeatStop();
    }

    private void PullProcessedItem()
    {
        if (ingredientInStove == null)
        {
            return;
        }

        Item outputItem = isCookingSuccessful ? pendingResult : ingredientInStove;

        if (!TryReturnItem(outputItem))
        {
            stoveHUD?.ShowMessage("결과 아이템을 받을 수 없습니다");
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
            Item itemToReturn = heatEnded && isCookingSuccessful ? pendingResult : ingredientInStove;

            if (!TryReturnItem(itemToReturn))
            {
                stoveHUD?.ShowMessage("재료를 돌려줄 공간이 없어 닫을 수 없습니다");
                return;
            }
        }

        ResetStationState();
        CloseUI();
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
        isHeating = false;
        heatEnded = false;
        isCookingSuccessful = false;
        currentTemperature = 0f;
        waitNum = 1;
        ingredientInStove = null;
        pendingResult = null;
        stoveHUD?.StoveHUDReset();
    }

    private int GetStoveLevel()
    {
        return Manager.Instance != null ? Mathf.Max(1, Manager.Instance.stoveLevel) : 1;
    }

    private IEnumerator HeatUpRoutine()
    {
        isHeating = true;

        switch (ingredientInStove.heatProfile)
        {
            case ItemHeatProfile.Cooling:
                currentTemperature = maximumTemperature;

                while (isHeating && currentTemperature > 0f)
                {
                    currentTemperature -= 1f;
                    yield return waitLong;
                }
                break;

            case ItemHeatProfile.Accelerating:
                waitNum = 100;

                while (isHeating && currentTemperature < maximumTemperature)
                {
                    currentTemperature += 1f;

                    for (int i = 0; i < waitNum; i++)
                    {
                        yield return waitShort;
                    }

                    waitNum = Mathf.Max(1, waitNum - 1);
                }
                break;

            case ItemHeatProfile.Decelerating:
                waitNum = 1;

                while (isHeating && currentTemperature < maximumTemperature)
                {
                    currentTemperature += 1f;

                    for (int i = 0; i < waitNum; i++)
                    {
                        yield return waitShort;
                    }

                    waitNum++;
                }
                break;

            case ItemHeatProfile.SteadyRise:
            default:
                while (isHeating && currentTemperature < maximumTemperature)
                {
                    currentTemperature += 1f;
                    yield return waitLong;
                }
                break;
        }

        if (isHeating)
        {
            currentTemperature = Mathf.Clamp(currentTemperature, 0f, maximumTemperature);
            StopHeating();
        }
    }
}
