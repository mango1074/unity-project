using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class Stove : MonoBehaviour, IInteractable
{
    [SerializeField] private RectTransform stoveUI; // 보이고 안보이게 하기용
    [SerializeField] private StoveHUD stoveHUD;
    [SerializeField] private GameObject Outline;
    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private PlayerFoodHolder playerFoodHolder;

    private WaitForSeconds waitLong;
    private WaitForSeconds waitShort;
    private int waitNum=1;
    private bool isHeating = false;
    private bool HeatEnd = false;
    private bool FoodPulled = false;
    private bool isCookingSuccessful;
    private Item ingredientInStove;
    private Item pendingResult;
    private void Awake()
    {
        waitLong = new WaitForSeconds(0.1f);
        waitShort = new WaitForSeconds(0.001f);
    }
    public void Interact()
    {
        if (!IsPlayerCloseEnough() || stoveUI.localScale == Vector3.one)
        {
            return;
        }
        // 클릭했을 때 화면 안켜져 있으면 UI 띄우고 플레이어 못 움직이게 함
        // (나중에 요리 들고 클릭하면 요리가 들어가는 걸 따로 작성할 예정)
        Manager.Instance.isInteracting = true;
        Show();
    }
    private bool IsPlayerCloseEnough()
    {
        Vector2 playerPos = (Vector2)Manager.Instance.player.transform.position; // 묵시적 형변환 되지만 명확하게 쓰기 위해 명시적 형변환
        Vector2 stovePos = transform.position;
        float distance = Vector2.Distance(playerPos, stovePos);
        if (distance <= Manager.Instance.interactDistance)
        {
            Outline.SetActive(true);
            return true;
        }
        else
        {
            Outline.SetActive(false);
            return false;
        }
    }
    private void Update()
    {
        if (IsPlayerCloseEnough())
        {
            // 1. 키보드가 연결되어 있는지 안전하게 확인
            if (Keyboard.current == null)
            {
                return;
            }
            if (Keyboard.current.escapeKey.wasPressedThisFrame && stoveUI.localScale == Vector3.one)
            {
                Manager.Instance.isInteracting = false;
                Hide();

                if (FoodPulled)
                {
                    stoveHUD.StoveHUDReset();
                    isHeating = false;
                    HeatEnd = false;
                    FoodPulled = false;
                }
            }
        }
    }
    public void Show()
    {
        stoveUI.localScale = Vector3.one;
    }
    public void Hide()
    {
        stoveUI.localScale = Vector3.zero;
    }
    public void OnClick()
    {
        if (isHeating == false && HeatEnd == false)
        {
            if (!TryLoadIngredient())
            {
                return;
            }

            stoveHUD.FoodImageChange(ingredientInStove);
            stoveHUD.HeatStart();
            StartCoroutine(HeatUpRoutine());
        }
        else if (isHeating == true && HeatEnd == false)
        {
            isHeating = false;
            HeatEnd = true;
            isCookingSuccessful = IsSuccessfulTemperature();
            stoveHUD.HeatStop();
        }
        else
        {
            PullProcessedItem();
        }
    }

    private bool TryLoadIngredient()
    {
        if (playerFoodHolder == null)
        {
            stoveHUD.ShowMessage("아이템 홀더가 연결되지 않았습니다");
            return false;
        }

        Item heldItem = playerFoodHolder.HeldItem;

        if (heldItem == null)
        {
            return TryLoadIngredientFromInventory();
        }

        if (!heldItem.TryGetProcessResult(ItemProcessType.Stove, out Item resultItem))
        {
            stoveHUD.ShowMessage("가열할 수 없는 아이템입니다");
            return false;
        }

        if (!playerFoodHolder.TryTakeItem(out ingredientInStove))
        {
            stoveHUD.ShowMessage("재료를 가져오지 못했습니다");
            return false;
        }

        pendingResult = resultItem;
        return true;
    }

    private bool TryLoadIngredientFromInventory()
    {
        if (inventoryManager == null)
        {
            stoveHUD.ShowMessage("가열할 재료가 없습니다");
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

        stoveHUD.ShowMessage("가열할 재료가 없습니다");
        return false;
    }

    private void PullProcessedItem()
    {
        if (FoodPulled || ingredientInStove == null)
        {
            return;
        }

        Item outputItem = isCookingSuccessful ? pendingResult : ingredientInStove;
        bool receivedItem = playerFoodHolder != null && playerFoodHolder.TryHoldItem(outputItem);

        if (!receivedItem && inventoryManager != null)
        {
            inventoryManager.AddItem(outputItem);
            receivedItem = true;
        }

        if (!receivedItem)
        {
            stoveHUD.ShowMessage("결과 아이템을 받을 수 없습니다");
            return;
        }

        stoveHUD.FoodImageChange(outputItem);
        stoveHUD.PullFood();
        FoodPulled = true;
        ingredientInStove = null;
        pendingResult = null;
    }

    private bool IsSuccessfulTemperature()
    {
        float minTemperature = 90f - (Manager.Instance.stoveLevel - 1) * 5f;
        float maxTemperature = 110f + (Manager.Instance.stoveLevel - 1) * 5f;

        return Manager.Instance.temperature >= minTemperature &&
               Manager.Instance.temperature <= maxTemperature;
    }

    // 온도를 지속적으로 올리는 코루틴 함수
    private IEnumerator HeatUpRoutine()
    {
        isHeating = true;

        // itemId는 아이템을 구분하는 번호이고, 가열 방식은 별도의 heatProfile로 정합니다.
        switch (ingredientInStove.heatProfile)
        {
            case ItemHeatProfile.SteadyRise:
            default:
                // 온도가 200도가 될 때까지 반복 실행
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature >= 200)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature += 1f; // 원하는 만큼 온도 증가

                    // 0.1초 동안 실행을 잠시 멈췄다가 다음 줄로 진행
                    yield return waitLong;
                }
                break;
            case ItemHeatProfile.Cooling:
                Manager.Instance.temperature = 200f;
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature <=0)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature -= 1f;

                    yield return waitLong;
                }
                break;
            case ItemHeatProfile.Accelerating:
                waitNum = 100;
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature >= 200)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature += 1f;
                    for (int i=0;i<waitNum; i++) yield return waitShort;
                    if (waitNum>1) waitNum--;
                }
                break;
            case ItemHeatProfile.Decelerating:
                waitNum = 1;
                while (true)
                {
                    if (isHeating == false)
                    {
                        break;
                    }
                    if (Manager.Instance.temperature >= 200)
                    {
                        OnClick(); // 강제 가열 종료
                        break;
                    }
                    Manager.Instance.temperature += 1f;

                    for (int i = 0; i < waitNum; i++) yield return waitShort;
                    waitNum++;
                }
                break;
        }
    }
}
