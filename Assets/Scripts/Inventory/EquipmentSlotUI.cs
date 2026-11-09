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
            TooltipUI.Instance.Hide();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (currentItem == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        EquipmentManager.Instance.Unequip(slotType);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        isHovering = true;

        if (currentItem != null)
            ShowTooltip();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        TooltipUI.Instance.Hide();
    }

    private void ShowTooltip()
    {
        RectTransform rt = GetComponent<RectTransform>();

        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector3 topRight = corners[2];

        Vector3 offset = new Vector3(-65, 40, 0);
        TooltipUI.Instance.Show(EquipmentPresentation.Tooltip(currentItem), topRight + offset);
    }
}
