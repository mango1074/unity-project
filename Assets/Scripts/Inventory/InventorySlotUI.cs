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
    private Image slotBackground;
    private Image paperSurface;
    private Color defaultBackgroundColor = Color.white;
    private bool tutorialBlinking;

    public void SetInventoryManager(InventoryManager manager, int index)
    {
        inventoryManager = manager;
        displayIndex = index;
    }

    private void Awake()
    {
        slotBackground = GetComponent<Image>();
        if (slotBackground != null && slotBackground != itemIcon)
        {
            TavernUiTheme.SkinInset(slotBackground);
            defaultBackgroundColor = slotBackground.color;
        }
        if (countText != null) countText.color = Color.black;
    }

    internal void SetHotbarNumber(int number)
    {
        if (transform.Find("HotbarNumber") != null) return;
        var rect = new GameObject("HotbarNumber", typeof(RectTransform), typeof(Text)).GetComponent<RectTransform>();
        rect.SetParent(transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(6, -4);
        rect.sizeDelta = new Vector2(20, 16);
        var label = rect.GetComponent<Text>();
        label.font = GameFonts.Regular;
        label.fontSize = 12;
        label.color = Color.black;
        label.alignment = TextAnchor.UpperLeft;
        label.text = number.ToString();
        label.raycastTarget = false;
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

            UpdateTutorialHighlight();
            return;
        }

        itemIcon.sprite = item.icon;
        itemIcon.type = Image.Type.Simple;
        itemIcon.preserveAspect = true;
        itemIcon.useSpriteMesh = false;
        itemIcon.enabled = true;

        countText.text = count.ToString();
        countText.color = Color.black;
        countText.gameObject.SetActive(count >= 1);

        if (isHovering)
            ShowTooltip();
        UpdateTutorialHighlight();
    }

    private void Update() => UpdateTutorialHighlight();

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;

        if (currentItem == null)
            return;

        ShowTooltip();
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();

    private void OnDisable()
    {
        ClearHover();
        ResetTutorialHighlight();
    }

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
        else if (eventData.button == PointerEventData.InputButton.Right && currentItem != null)
        {
            if (currentItem.itemType == ItemType.Equipment)
                EquipmentManager.Instance?.Equip(currentItem);
            else if (inventoryManager.UsesCursorSelection)
                inventoryManager.ClickInventorySlot(displayIndex, takeToHand: true);
        }
    }

    private void UpdateTutorialHighlight()
    {
        Item target = inventoryManager != null && inventoryManager.IsJournalVisible ? FirstDayTutorial.HoldTarget : null;
        bool shouldBlink = target != null && currentItem == target && inventoryManager.CursorStack?.item != target;
        if (!shouldBlink)
        {
            if (tutorialBlinking) ResetTutorialHighlight();
            return;
        }
        if (paperSurface == null) paperSurface = transform.Find("PaperSurface")?.GetComponent<Image>();
        tutorialBlinking = true;
        if (paperSurface != null) paperSurface.color = FirstDayTutorial.BlinkColor(TavernUiTheme.SlotPaper);
        else if (slotBackground != null) slotBackground.color = FirstDayTutorial.BlinkColor(defaultBackgroundColor);
    }

    private void ResetTutorialHighlight()
    {
        if (!tutorialBlinking) return;
        tutorialBlinking = false;
        if (paperSurface != null) paperSurface.color = TavernUiTheme.SlotPaper;
        else if (slotBackground != null) slotBackground.color = defaultBackgroundColor;
    }

private void ShowTooltip() =>
        TooltipUI.Instance?.Show(currentItem, (RectTransform)transform, currentDishGrade, currentPriceAdjustment);
}
