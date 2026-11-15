using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[System.Serializable]
public class StartingInventoryItem
{
    public Item item;

    [Tooltip("완성 요리를 테스트 아이템으로 넣을 때 사용할 등급입니다.")]
    public DishGrade dishGrade = DishGrade.Medium;

    [Range(1, ItemStackTransfer.MaxStackCount)]
    public int count = 1;
}

public class InventoryManager : MonoBehaviour
{
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform content;
    [SerializeField] private InventorySlotUI slotPrefab;
    [SerializeField] private int maxSlotCount = 27;
    // 등급이나 추가 요금이 다른 음식은 별도 칸을 사용합니다.
    public int MaxSlotCount => maxSlotCount;
    internal RectTransform JournalPanel => inventoryPanel != null ? inventoryPanel.transform as RectTransform : null;
    internal RectTransform JournalContent => content as RectTransform;
    internal bool CanShowInJournal => isActiveAndEnabled && JournalPanel != null && JournalContent != null;
    internal bool IsJournalVisible => inventoryPanel != null && inventoryPanel.activeSelf;
    private bool usesJournal;
    private PlayerFoodHolder itemHolder;
    private Image heldItemCursor;

    internal PlayerFoodHolder ItemHolder
    {
        get
        {
            if (itemHolder == null)
            {
                var player = Manager.Instance != null ? Manager.Instance.player : null;
                itemHolder = player != null ? player.GetComponentInChildren<PlayerFoodHolder>() : FindAnyObjectByType<PlayerFoodHolder>();
            }
            return itemHolder;
        }
    }

    internal void NotifyItemsChanged() => RefreshInventoryUI();

    internal void AttachJournal() => usesJournal = true;

    internal void SetJournalVisible(bool visible)
    {
        if (inventoryPanel == null) return;
        inventoryPanel.SetActive(visible);
        if (visible) RefreshInventoryUI();
    }

    [Header("Drop")]
    [SerializeField] private float dropScatterRadius = 0.5f;
    [SerializeField] private int dropSortingOrder = 2;

    [Header("Test Inventory")]
    [Tooltip("켜면 Play 시작 시 아래 목록의 아이템을 인벤토리에 추가합니다.")]
    [SerializeField] private bool useTestStartingItems = true;
    [SerializeField] private List<StartingInventoryItem> testStartingItems = new List<StartingInventoryItem>();

    public List<InventorySlot> items = new List<InventorySlot>();

    private List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

    private void Awake()
    {
        foreach (var slot in items)
            if (slot != null) slot.count = Mathf.Min(slot.count, ItemStackTransfer.MaxStackCount);
        // 27개 슬롯을 딱 한 번만 미리 만들어둠 (이후로는 부수지 않음)
        for (int i = 0; i < maxSlotCount; i++)
        {
            InventorySlotUI slotUI = Instantiate(slotPrefab, content);
            slotUI.SetInventoryManager(this);
            slotUIs.Add(slotUI);
        }
    }

    public void AddItem(Item item)
    {
        AddItem(item, DishGrade.None);
    }

    // 목록과 손의 아이템을 모두 교체한 다음 UI를 한 번만 갱신합니다.
    public bool TryExchangeHeldItem(PlayerFoodHolder holder, Item item, DishGrade grade, int priceAdjustment = 0)
    {
        if (holder == null || item == null || (holder.HasItem && holder.HeldItem == null))
            return false;

        DishGrade selectedGrade = DishGradeUtility.NormalizeForItem(item, grade);
        InventorySlot selected = items.Find(s => s != null && s.item == item && s.count > 0 &&
            DishGradeUtility.NormalizeForItem(s.item, s.dishGrade) == selectedGrade && s.priceAdjustment == priceAdjustment);
        if (selected == null)
            return false;

        Item previousItem = holder.HeldItem;
        DishGrade previousGrade = holder.HeldDishGrade;
        int previousAdjustment = holder.HeldPriceAdjustment;
        InventorySlot returnSlot = items.Find(s => s != null && s.item == previousItem && s.count > 0 &&
            DishGradeUtility.NormalizeForItem(s.item, s.dishGrade) == previousGrade && s.priceAdjustment == previousAdjustment);

        if (returnSlot != null && returnSlot != selected && returnSlot.count >= ItemStackTransfer.MaxStackCount)
            return false;

        // 선택한 묶음이 남고 기존 아이템을 새 칸에 넣어야 할 때는 빈 칸을 확인합니다.
        if (previousItem != null && returnSlot == null &&
            items.Count - (selected.count == 1 ? 1 : 0) >= maxSlotCount)
        {
            Debug.Log("기존 아이템을 보관할 인벤토리 공간이 없습니다.", this);
            return false;
        }

        if (previousItem != null)
            holder.TryTakeItem(out _, out _);

        if (!holder.TryHoldItem(item, selectedGrade, priceAdjustment))
        {
            if (previousItem != null)
                holder.TryHoldItem(previousItem, previousGrade, previousAdjustment);
            return false;
        }

        selected.count--;
        if (selected.count == 0)
            items.Remove(selected);

        if (previousItem != null)
        {
            if (returnSlot != null && items.Contains(returnSlot))
                returnSlot.count++;
            else
                items.Add(new InventorySlot { item = previousItem, dishGrade = previousGrade, priceAdjustment = previousAdjustment, count = 1 });
        }

        RefreshInventoryUI();
        return true;
    }

    public void AddItem(Item item, DishGrade dishGrade, int priceAdjustment = 0)
    {
        TryAddItem(item, dishGrade, priceAdjustment);
    }

    public bool TryAddItem(Item item, DishGrade dishGrade = DishGrade.None, int priceAdjustment = 0)
    {
        if (item == null)
        {
            return false;
        }

        DishGrade normalizedGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
        InventorySlot slot = items.Find(s =>
            s.item != null && s.item == item && s.dishGrade == normalizedGrade && s.priceAdjustment == priceAdjustment);

        if (slot != null)
        {
            if (slot.count >= ItemStackTransfer.MaxStackCount) return false;
            slot.count++;
        }
        else
        {
            if (items.Count >= maxSlotCount)
                return false;
            InventorySlot newSlot = new InventorySlot();
            newSlot.item = item;
            newSlot.dishGrade = normalizedGrade;
            newSlot.priceAdjustment = priceAdjustment;
            newSlot.count = 1;

            items.Add(newSlot);
        }

        GameSaveManager.Instance?.Discoveries.Discover(item);
        RefreshInventoryUI();
        string gradeText = normalizedGrade != DishGrade.None
            ? $" [{DishGradeUtility.GetName(normalizedGrade)} {DishGradeUtility.GetStars(normalizedGrade)}]"
            : string.Empty;
        Debug.Log(item.itemName + gradeText + " 획득!");
        return true;
    }

    public void RemoveItem(Item item)
    {
        InventorySlot slot = items.Find(s => s.item != null && s.item == item);

        RemoveSlotItem(slot);
    }

    public void RemoveItem(Item item, DishGrade dishGrade, int priceAdjustment = 0)
    {
        DishGrade normalizedGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
        InventorySlot slot = items.Find(s =>
            s.item != null && s.item == item && s.dishGrade == normalizedGrade && s.priceAdjustment == priceAdjustment);

        RemoveSlotItem(slot);
    }

    private void RemoveSlotItem(InventorySlot slot)
    {

        if (slot == null)
            return;

        slot.count--;

        if (slot.count <= 0)
        {
            items.Remove(slot);
        }

        RefreshInventoryUI();
    }

    public void DropItem(Item item)
    {
        DropItem(item, DishGrade.None);
    }

    public void DropItem(Item item, DishGrade dishGrade, int priceAdjustment = 0)
    {
        if (item == null)
        {
            return;
        }

        DishGrade normalizedGrade = DishGradeUtility.NormalizeForItem(item, dishGrade);
        InventorySlot slot = items.Find(s =>
            s.item != null && s.item == item && s.dishGrade == normalizedGrade && s.priceAdjustment == priceAdjustment);

        if (slot == null)
        {
            return;
        }

        RemoveItem(item, normalizedGrade, priceAdjustment);
        SpawnDroppedItem(item, normalizedGrade, priceAdjustment);
    }

    private void SpawnDroppedItem(Item item, DishGrade dishGrade, int priceAdjustment)
    {
        GameObject player = Manager.Instance != null ? Manager.Instance.player : null;
        Vector3 basePosition = player != null ? player.transform.position : transform.position;
        SpawnDroppedItemAt(item, basePosition, dishGrade, priceAdjustment);
    }

    /// <summary>소지품을 차감하지 않고 지정한 위치 주변에 획득 가능한 아이템을 생성한다.</summary>
    public ItemPickup SpawnDroppedItemAt(Item item, Vector3 basePosition,
        DishGrade dishGrade = DishGrade.None, int priceAdjustment = 0)
    {
        if (item == null) return null;
        Vector2 scatter = Random.insideUnitCircle * dropScatterRadius;
        Vector3 dropPosition = basePosition + new Vector3(scatter.x, scatter.y, 0f);

        GameObject dropObject = new GameObject(item.itemName + " (Dropped)");
        dropObject.transform.position = dropPosition;
        dropObject.layer = LayerMask.NameToLayer("Interactable");

        SpriteRenderer spriteRenderer = dropObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = item.icon;
        spriteRenderer.sortingOrder = dropSortingOrder;

        BoxCollider2D dropCollider = dropObject.AddComponent<BoxCollider2D>();
        dropCollider.isTrigger = true;

        ItemPickup pickup = dropObject.AddComponent<ItemPickup>();
        pickup.Initialize(this, item, dishGrade, priceAdjustment);
        return pickup;
    }

    private void Start()
    {
        inventoryPanel.SetActive(false);

        if (useTestStartingItems)
        {
            AddTestStartingItems();
        }
    }

    private void AddTestStartingItems()
    {
        foreach (StartingInventoryItem startingItem in testStartingItems)
        {
            if (startingItem == null || startingItem.item == null)
            {
                continue;
            }

            int itemCount = Mathf.Clamp(startingItem.count, 1, ItemStackTransfer.MaxStackCount);

            for (int i = 0; i < itemCount; i++)
            {
                if (!TryAddItem(startingItem.item, startingItem.dishGrade)) break;
            }
        }
    }

    private void Update()
    {
        if (usesJournal) return;
        if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
        {
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);

            if (inventoryPanel.activeSelf)
                RefreshInventoryUI();
        }

    }

    private void LateUpdate()
    {
        var panel = JournalPanel;
        var mouse = Mouse.current;
        var icon = panel != null && panel.gameObject.activeInHierarchy && mouse != null
            ? ItemHolder?.HeldItem?.icon : null;
        var canvas = icon != null ? panel.GetComponentInParent<Canvas>()?.rootCanvas : null;
        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (canvas == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,
                mouse.position.ReadValue(), camera, out var pointer))
        {
            if (heldItemCursor != null) heldItemCursor.enabled = false;
            return;
        }

        if (heldItemCursor == null)
        {
            var cursor = new GameObject("HeldItemCursor", typeof(RectTransform), typeof(Image));
            cursor.transform.SetParent(panel, false);
            heldItemCursor = cursor.GetComponent<Image>();
            heldItemCursor.preserveAspect = true;
            heldItemCursor.raycastTarget = false;
            heldItemCursor.rectTransform.pivot = new Vector2(0, 1);
            heldItemCursor.rectTransform.sizeDelta = new Vector2(52, 52);
        }

        heldItemCursor.sprite = icon;
        heldItemCursor.rectTransform.localPosition = pointer + new Vector2(-6f, 6f);
        heldItemCursor.enabled = true;
    }

    private void OnDisable()
    {
        if (heldItemCursor != null) heldItemCursor.enabled = false;
    }

    private void RefreshInventoryUI()
    {
        // Destroy/Instantiate 없이, 이미 만들어둔 슬롯의 내용만 다시 채움
        for (int i = 0; i < slotUIs.Count; i++)
        {
            if (i < items.Count)
                slotUIs[i].Setup(items[i].item, items[i].count, items[i].dishGrade, items[i].priceAdjustment);
            else
                slotUIs[i].Setup(null, 0, DishGrade.None);
        }
    }
}

