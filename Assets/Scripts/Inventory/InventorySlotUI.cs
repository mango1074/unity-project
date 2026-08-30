using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text countText;

    private InventoryManager inventoryManager;
    private Item currentItem;
    private bool isHovering;

    public void SetInventoryManager(InventoryManager manager)
    {
        inventoryManager = manager;
    }

    public void Setup(Item item, int count)
    {
        currentItem = item;

        if (item == null)
        {
            itemIcon.sprite = null;
            itemIcon.enabled = false;

            countText.gameObject.SetActive(false);

            // 빈 슬롯이 됐는데 마우스가 그 위에 있다면 툴팁도 꺼주기ㅣ
            if (isHovering)
                TooltipUI.Instance.Hide();

            return;
        }

        itemIcon.sprite = item.icon;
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

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        TooltipUI.Instance.Hide();
    }

    public void OnPointerClick(PointerEventData eventData)
{
    if (currentItem == null || inventoryManager == null)
        return;

    if (eventData.button != PointerEventData.InputButton.Left)
        return;

    if (currentItem.itemType == ItemType.Equipment)
        EquipmentManager.Instance.Equip(currentItem);
    else
        inventoryManager.DropItem(currentItem);
}

    private void ShowTooltip()
    {
        RectTransform rt = GetComponent<RectTransform>();

        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector3 topRight = corners[2];

        Vector3 offset = new Vector3(-65, 40, 0);
        TooltipUI.Instance.Show(currentItem.description, topRight + offset);
    }
}