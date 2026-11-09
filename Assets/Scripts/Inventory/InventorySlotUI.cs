using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InventorySlotUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text countText;

    private InventoryManager inventoryManager;
    private PlayerFoodHolder playerFoodHolder;
    private Item currentItem;
    private DishGrade currentDishGrade;
    private int currentPriceAdjustment;
    private bool isHovering;

    public void SetInventoryManager(InventoryManager manager)
    {
        inventoryManager = manager;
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
                TooltipUI.Instance.Hide();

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

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovering = false;
        TooltipUI.Instance.Hide();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (currentItem == null || inventoryManager == null)
            return;

        if (eventData.button == PointerEventData.InputButton.Left)
        {
            if (playerFoodHolder == null)
            {
                playerFoodHolder = Manager.Instance != null && Manager.Instance.player != null
                    ? Manager.Instance.player.GetComponentInChildren<PlayerFoodHolder>()
                    : FindAnyObjectByType<PlayerFoodHolder>();
            }

            inventoryManager.TryExchangeHeldItem(playerFoodHolder, currentItem, currentDishGrade, currentPriceAdjustment);
        }
        else if (eventData.button == PointerEventData.InputButton.Right &&
                 currentItem.itemType == ItemType.Equipment && EquipmentManager.Instance != null)
        {
            EquipmentManager.Instance.Equip(currentItem);
        }
    }

    private void ShowTooltip()
    {
        RectTransform rt = GetComponent<RectTransform>();

        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector3 topRight = corners[2];

        Vector3 offset = new Vector3(-65, 40, 0);
        string tooltip = EquipmentPresentation.Tooltip(currentItem) + "\n좌클릭: 손에 들기 / 들고 있는 아이템 교체";
        if (currentItem.itemType == ItemType.Equipment)
            tooltip += "\n우클릭: 장착";

        if (currentDishGrade != DishGrade.None)
        {
            tooltip +=
                $"\n등급: {DishGradeUtility.GetName(currentDishGrade)} " +
                DishGradeUtility.GetStars(currentDishGrade);
        }

        tooltip += $"\n가격: {DishGradeUtility.FormatPrice(currentItem, currentDishGrade, currentPriceAdjustment)}원";
        if (currentPriceAdjustment != 0)
            tooltip += $"\n최종 판매가: {DishGradeUtility.CalculatePrice(currentItem, currentDishGrade, currentPriceAdjustment):N0}원";

        TooltipUI.Instance.Show(tooltip, topRight + offset);
    }
}
