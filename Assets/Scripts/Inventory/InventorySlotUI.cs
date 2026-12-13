using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text countText;

    private InventoryManager inventoryManager;
    private int displayIndex;
    private Item currentItem;
    private DishGrade currentDishGrade;
    private int currentPriceAdjustment;
    private bool isHovering;

    public void SetInventoryManager(InventoryManager manager, int index)
    {
        inventoryManager = manager;
        displayIndex = index;
    }

    private void Awake()
    {
        var background = GetComponent<Image>();
        if (background != itemIcon)
            TavernUiTheme.SkinInset(background);
    }

    public void Setup(Item item, int count)
    {
        Setup(item, count, DishGrade.None);
    }

    public void Setup(Item item, int count, DishGrade dishGrade, int priceAdjustment = 0)
    {
        currentItem = item;
        currentDishGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
        currentPriceAdjustment = priceAdjustment;

        if (item == null)
        {
            itemIcon.sprite = null;
            itemIcon.enabled = false;

            countText.gameObject.SetActive(false);

            // 빈 슬롯이 됐는데 마우스가 그 위에 있다면 툴팁도 꺼주기ㅣ
            if (isHovering)
                TooltipUI.Instance?.Hide((RectTransform)transform);

            return;
        }

        itemIcon.sprite = item.icon;
        itemIcon.type = Image.Type.Simple;
        itemIcon.preserveAspect = true;
        itemIcon.useSpriteMesh = false;
        itemIcon.enabled = true;

        countText.text = count.ToString();
        countText.gameObject.SetActive(count >= 1);

        if (isHovering)
            ShowTooltip();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;

        if (currentItem == null)
            return;

        ShowTooltip();
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();

    private void OnDisable() => ClearHover();

    private void ClearHover()
    {
        isHovering = false;
        TooltipUI.Instance?.Hide((RectTransform)transform);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (inventoryManager == null)
            return;

        if (eventData.button == PointerEventData.InputButton.Middle && inventoryManager.UsesCursorSelection)
        {
            inventoryManager.ClickInventorySlot(displayIndex, takeToHand: true);
            return;
        }

        if (eventData.button == PointerEventData.InputButton.Left)
        {
            var keyboard = Keyboard.current;
            if (currentItem != null && currentItem.itemType == ItemType.Equipment && keyboard != null &&
                (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed))
            {
                inventoryManager.QuickEquipAt(displayIndex);
                return;
            }

            if (inventoryManager.UsesCursorSelection)
            {
                inventoryManager.ClickInventorySlot(displayIndex);
                return;
            }

            var playerFoodHolder = inventoryManager.ItemHolder;
            if (playerFoodHolder == null) return;
            bool sameStack = playerFoodHolder.HeldItem == currentItem &&
                playerFoodHolder.HeldDishGrade == currentDishGrade &&
                playerFoodHolder.HeldPriceAdjustment == currentPriceAdjustment;
            if (currentItem == null || sameStack)
                playerFoodHolder.TryPutHeldItemInInventory(inventoryManager);
            else
                inventoryManager.TryExchangeHeldItem(playerFoodHolder, currentItem, currentDishGrade, currentPriceAdjustment);
        }
        else if (eventData.button == PointerEventData.InputButton.Right &&
                 currentItem != null && currentItem.itemType == ItemType.Equipment && EquipmentManager.Instance != null)
        {
            EquipmentManager.Instance.Equip(currentItem);
        }
    }

private void ShowTooltip() =>
        TooltipUI.Instance?.Show(currentItem, (RectTransform)transform, currentDishGrade, currentPriceAdjustment);
}
