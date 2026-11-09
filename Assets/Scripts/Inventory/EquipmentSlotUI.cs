using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class EquipmentSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private EquipmentSlotType slotType;

    internal EquipmentSlotType SlotType => slotType;

    private Item currentItem;
    private bool isHovering;

    private void Awake()
    {
        var background = GetComponent<Image>();
        if (background != itemIcon)
            TavernUiTheme.SkinInset(background);
    }

    public void Setup(Item item)
    {
        currentItem = item;

        itemIcon.gameObject.SetActive(item != null);
        itemIcon.sprite = item != null ? item.icon : null;
        itemIcon.enabled = item != null;

        if (!isHovering)
            return;

        if (currentItem != null)
            ShowTooltip();
        else
            TooltipUI.Instance?.Hide((RectTransform)transform);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            EquipmentManager.Instance?.ClickSlot(slotType);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;

        if (currentItem != null)
            ShowTooltip();
    }

    public void OnPointerExit(PointerEventData eventData) => ClearHover();

    private void OnDisable() => ClearHover();

    private void ClearHover()
    {
        isHovering = false;
        TooltipUI.Instance?.Hide((RectTransform)transform);
    }

    private void ShowTooltip() => TooltipUI.Instance?.Show(currentItem, (RectTransform)transform);
}
