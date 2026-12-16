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
    internal const int HotbarSlotCount = 7;
    internal int ReservedHotbarSlot { get; set; } = -1;
    internal RectTransform JournalPanel => inventoryPanel != null ? inventoryPanel.transform as RectTransform : null;
    internal RectTransform JournalContent => content as RectTransform;
    internal bool CanShowInJournal => isActiveAndEnabled && JournalPanel != null && JournalContent != null;
    internal bool IsJournalVisible => inventoryPanel != null && inventoryPanel.activeSelf;
    private bool usesJournal;
    private PlayerFoodHolder itemHolder;
    private Image heldItemCursor;
    private Text cursorCount;
    private InventorySlot cursorStack;
    private InventorySlot[] displayedSlots;

    internal bool UsesCursorSelection => usesJournal &&
        TavernUiTheme.IsMainScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
    internal InventorySlot CursorStack => cursorStack != null && cursorStack.item != null && cursorStack.count > 0 &&
        items.Contains(cursorStack) ? cursorStack : null;
    internal string CursorStatus { get; private set; }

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
        if (!visible) CancelCursorSelection();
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
            slotUI.SetInventoryManager(this, i);
            slotUIs.Add(slotUI);
        }
    }

    internal void QuickEquipAt(int index)
    {
        if (index < 0 || !IsJournalVisible || EquipmentManager.Instance == null) return;
        // 정렬한 가방에서는 화면의 칸 번호와 items의 인덱스가 다를 수 있다.
        InventorySlot stack = UsesCursorSelection
            ? (displayedSlots != null && index < displayedSlots.Length ? displayedSlots[index] : null)
            : (index < items.Count ? items[index] : null);
        if (stack != null && stack != CursorStack && EquipmentManager.Instance.TryQuickEquip(stack))
            CursorStatus = null;
    }

    internal void ClickInventorySlot(int index, bool takeToHand = false)
    {
        if (!UsesCursorSelection || !IsJournalVisible || displayedSlots == null ||
            index < 0 || index >= displayedSlots.Length) return;

        CursorStatus = null;
        var target = displayedSlots[index];
        var selected = CursorStack;
        if (takeToHand)
        {
            var stack = selected ?? target;
            var holder = ItemHolder;
            if (stack != null && holder != null) HoldInventoryStack(holder, stack);
            return;
        }

        if (selected == null)
        {
            cursorStack = target;
            RefreshInventoryUI();
            return;
        }

        if (target != selected)
        {
            if (target != null) target.displayPosition = selected.displayPosition;
            selected.displayPosition = index + 1;
        }
        CancelCursorSelection();
    }

    internal void CancelCursorSelection()
    {
        CursorStatus = null;
        if (cursorStack == null) return;
        cursorStack = null;
        if (heldItemCursor != null) heldItemCursor.enabled = false;
        if (cursorCount != null) cursorCount.enabled = false;
        RefreshInventoryUI();
    }

    internal void SetCursorStatus(string message) => CursorStatus = message;

    internal InventorySlot GetDisplayedSlot(int index)
    {
        if (index < 0 || index >= maxSlotCount) return null;
        if (UsesCursorSelection)
        {
            if (displayedSlots == null) RebuildDisplayedSlots();
            return index < displayedSlots.Length ? displayedSlots[index] : null;
        }
        return index < items.Count ? items[index] : null;
    }

    internal int FindHotbarSlotIndex(Item item)
    {
        if (item == null) return -1;
        for (int i = 0; i < HotbarSlotCount; i++)
            if (GetDisplayedSlot(i)?.item == item) return i;
        return -1;
    }

    internal bool ReturnHeldItemToSlot(int preferredSlotIndex)
    {
        var holder = ItemHolder;
        if (holder == null || holder.HeldItem == null) return true;
        Item item = holder.HeldItem;
        DishGrade grade = DishGradeUtility.NormalizeForItem(item, holder.HeldDishGrade);
        int adjustment = holder.HeldPriceAdjustment;
        InventorySlot existing = items.Find(s => s != null && s.item == item && s.count > 0 &&
            DishGradeUtility.NormalizeForItem(s.item, s.dishGrade) == grade && s.priceAdjustment == adjustment);
        bool canStack = existing != null && existing.count < ItemStackTransfer.MaxStackCount;
        if (!canStack && items.Count >= maxSlotCount) return false;

        if (!holder.TryTakeItem(out _, out _, out _)) return false;
        if (canStack)
            existing.count++;
        else
        {
            int displayPosition = UsesCursorSelection && preferredSlotIndex >= 0 && preferredSlotIndex < maxSlotCount &&
                GetDisplayedSlot(preferredSlotIndex) == null ? preferredSlotIndex + 1 : 0;
            items.Add(new InventorySlot
            {
                item = item, dishGrade = grade, priceAdjustment = adjustment, count = 1,
                displayPosition = displayPosition
            });
        }
        RefreshInventoryUI();
        return true;
    }

    internal bool SelectHotbarSlot(int index, int returnSlotIndex)
    {
        var holder = ItemHolder;
        if (holder == null || (holder.HasItem && holder.HeldItem == null) || index < 0 || index >= HotbarSlotCount)
            return false;
        if (ReservedHotbarSlot == returnSlotIndex) ReservedHotbarSlot = -1;
        var target = GetDisplayedSlot(index);
        if (target == null) return ReturnHeldItemToSlot(returnSlotIndex);

        if (holder.HeldItem != null)
        {
            if (ReturnHeldItemToSlot(returnSlotIndex))
            {
                target = GetDisplayedSlot(index);
                return target != null && TryExchangeHeldItem(holder, target);
            }
            return TryExchangeHeldItem(holder, target);
        }
        return TryExchangeHeldItem(holder, target);
    }

    internal void ApplyHandAction()
    {
        if (!UsesCursorSelection || !IsJournalVisible) return;
        var holder = ItemHolder;
        if (holder == null) return;
        var selected = CursorStack;
        if (selected == null)
        {
            if (holder.HeldItem != null)
                CursorStatus = holder.TryPutHeldItemInInventory(this)
                    ? null : "손에 든 아이템을 넣을 공간이 없어요.";
            return;
        }

        HoldInventoryStack(holder, selected);
    }

    private void HoldInventoryStack(PlayerFoodHolder holder, InventorySlot selected)
    {
        if (holder.HasItem && holder.HeldItem == null)
        {
            CursorStatus = "손을 비운 뒤 이 아이템을 들어 주세요.";
            return;
        }
        if (holder.HeldItem == selected.item && holder.HeldDishGrade == selected.dishGrade &&
            holder.HeldPriceAdjustment == selected.priceAdjustment)
        {
            CancelCursorSelection();
            CursorStatus = "이미 같은 아이템을 들고 있어요.";
            return;
        }
        if (TryExchangeHeldItem(holder, selected))
            CancelCursorSelection();
        else
            CursorStatus = "손에 든 아이템을 넣을 공간이 없어요.";
    }

    public void AddItem(Item item)
    {
        AddItem(item, DishGrade.None);
    }

    // 목록과 손의 아이템을 모두 교체한 다음 UI를 한 번만 갱신합니다.
    public bool TryExchangeHeldItem(PlayerFoodHolder holder, Item item, DishGrade grade, int priceAdjustment = 0)
    {
        if (item == null) return false;
        return TryExchangeHeldItem(holder, ItemStackTransfer.FindStack(items, item, grade, priceAdjustment));
    }

    private bool TryExchangeHeldItem(PlayerFoodHolder holder, InventorySlot selected)
    {
        if (holder == null || (holder.HasItem && holder.HeldItem == null) ||
            selected == null || selected.item == null || selected.count <= 0 || !items.Contains(selected))
            return false;

        Item item = selected.item;
        DishGrade selectedGrade = DishGradeUtility.NormalizeForItem(item, selected.dishGrade);
        int priceAdjustment = selected.priceAdjustment;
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
                items.Add(new InventorySlot
                {
                    item = previousItem, dishGrade = previousGrade, priceAdjustment = previousAdjustment, count = 1,
                    displayPosition = UsesCursorSelection && selected.count == 0 ? selected.displayPosition : 0
                });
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
        SpawnDroppedItemAt(item, basePosition, dishGrade, priceAdjustment)?.RequirePlayerExit();
    }

    /// <summary>소지품을 차감하지 않고 지정한 위치 주변에 획득 가능한 아이템을 생성한다.</summary>
    public ItemPickup SpawnDroppedItemAt(Item item, Vector3 basePosition,
        DishGrade dishGrade = DishGrade.None, int priceAdjustment = 0, int quantity = 1)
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
        pickup.Initialize(this, item, dishGrade, priceAdjustment, quantity);
        return pickup;
    }

    internal void DropAllOnDeath(Vector3 position)
    {
        CancelCursorSelection();
        foreach (var slot in items)
            if (slot != null && slot.item != null && slot.count > 0)
                SpawnDroppedItemAt(slot.item, position, slot.dishGrade, slot.priceAdjustment, slot.count);
        items.Clear();
        var holder = ItemHolder;
        if (holder != null && holder.TryTakeItem(out var held, out var grade, out var adjustment))
            SpawnDroppedItemAt(held, position, grade, adjustment);
        NotifyItemsChanged();
    }

    private void Start()
    {
        inventoryPanel.SetActive(false);

        if (useTestStartingItems && GameplayTestSettings.AllowsTestGrants)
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
        bool panelVisible = panel != null && panel.gameObject.activeInHierarchy;
        if (!panelVisible && cursorStack != null) CancelCursorSelection();
        var selected = UsesCursorSelection ? CursorStack : null;
        var icon = panelVisible && mouse != null
            ? (UsesCursorSelection ? selected?.item?.icon : ItemHolder?.HeldItem?.icon) : null;
        var canvas = icon != null ? panel.GetComponentInParent<Canvas>()?.rootCanvas : null;
        var camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (canvas == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(panel,
                mouse.position.ReadValue(), camera, out var pointer))
        {
            if (heldItemCursor != null) heldItemCursor.enabled = false;
            if (cursorCount != null) cursorCount.enabled = false;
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
            if (UsesCursorSelection)
            {
                cursorCount = new GameObject("Count", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                cursorCount.rectTransform.SetParent(cursor.transform, false);
                cursorCount.rectTransform.anchorMin = cursorCount.rectTransform.anchorMax =
                    cursorCount.rectTransform.pivot = new Vector2(1f, 0f);
                cursorCount.rectTransform.sizeDelta = new Vector2(36f, 20f);
                cursorCount.font = GameFonts.Regular;
                cursorCount.fontSize = 17;
                cursorCount.alignment = TextAnchor.LowerRight;
                cursorCount.color = Color.white;
                cursorCount.raycastTarget = false;
                cursorCount.gameObject.AddComponent<Outline>().effectColor = new Color(0.17f, 0.11f, 0.11f, 1f);
            }
        }

        if (cursorCount != null)
        {
            cursorCount.enabled = selected != null && selected.count > 1;
            if (cursorCount.enabled) cursorCount.text = selected.count.ToString();
        }

        heldItemCursor.sprite = icon;
        heldItemCursor.rectTransform.localPosition = pointer + new Vector2(-6f, 6f);
        heldItemCursor.enabled = true;
    }

    private void OnDisable()
    {
        cursorStack = null;
        CursorStatus = null;
        if (heldItemCursor != null) heldItemCursor.enabled = false;
        if (cursorCount != null) cursorCount.enabled = false;
    }

    private void RefreshInventoryUI()
    {
        bool usePositions = UsesCursorSelection;
        var selected = CursorStack;
        if (selected == null) cursorStack = null;
        if (usePositions) RebuildDisplayedSlots();

        for (int i = 0; i < slotUIs.Count; i++)
        {
            var slot = usePositions ? displayedSlots[i] : i < items.Count ? items[i] : null;
            if (slot != null && slot != selected)
                slotUIs[i].Setup(slot.item, slot.count, slot.dishGrade, slot.priceAdjustment);
            else
                slotUIs[i].Setup(null, 0, DishGrade.None);
        }
    }

    private void RebuildDisplayedSlots()
    {
        if (displayedSlots == null || displayedSlots.Length != slotUIs.Count)
            displayedSlots = new InventorySlot[slotUIs.Count];
        else
            System.Array.Clear(displayedSlots, 0, displayedSlots.Length);

        // Keep explicit positions and assign old saves and newly obtained stacks to the first open cells.
        foreach (var slot in items)
        {
            if (slot?.item == null || slot.count <= 0) continue;
            int index = slot.displayPosition - 1;
            if (index < 0 || index >= displayedSlots.Length || displayedSlots[index] != null)
                slot.displayPosition = 0;
            else
                displayedSlots[index] = slot;
        }

        int next = 0;
        foreach (var slot in items)
        {
            if (slot?.item == null || slot.count <= 0 || slot.displayPosition != 0) continue;
            while (next < displayedSlots.Length && (displayedSlots[next] != null || next == ReservedHotbarSlot)) next++;
            if (next < displayedSlots.Length)
            {
                displayedSlots[next] = slot;
                slot.displayPosition = ++next;
            }
            else if (ReservedHotbarSlot >= 0 && ReservedHotbarSlot < displayedSlots.Length &&
                     displayedSlots[ReservedHotbarSlot] == null)
            {
                displayedSlots[ReservedHotbarSlot] = slot;
                slot.displayPosition = ReservedHotbarSlot + 1;
            }
            else break;
        }
    }
}

