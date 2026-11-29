using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-500)]
public sealed class StorageChestUI : MonoBehaviour
{
    public static StorageChestUI Instance { get; private set; }
    private static int blockedUntilFrame = -1;
    public static bool BlocksWorldInput => (Instance != null && Instance.IsOpen) || Time.frameCount <= blockedUntilFrame;
    public bool IsOpen { get; private set; }

    private sealed class SlotView { public Image icon, grade; public Text count; }
    private readonly List<SlotView> inventorySlots = new List<SlotView>();
    private readonly List<SlotView> chestSlots = new List<SlotView>();
    private StorageChest source;
    private InventoryManager inventory;
    private PlayerFoodHolder holder;
    private Manager lockOwner;
    private GameObject canvasRoot;
    private RectTransform frame;
    private Font font;
    private Text title, inventoryCapacity, chestCapacity, status, heldLabel;
    private Button heldButton;
    private float previousTimeScale, nextRefresh;
    private bool previousInteraction;
    private System.Action refreshSlotTooltip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; blockedUntilFrame = -1; }

    public static StorageChestUI GetOrCreate() => Instance != null ? Instance : new GameObject("StorageChestSystem").AddComponent<StorageChestUI>();

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public bool Open(StorageChest chest)
    {
        var manager = Manager.Instance;
        if (IsOpen || chest == null || !chest.isActiveAndEnabled || manager == null || !manager.CanAct ||
            GameSaveManager.BlocksGameplayInput || Time.timeScale <= 0f || !chest.IsPlayerCloseEnough()) return false;
        inventory = FindAnyObjectByType<InventoryManager>();
        if (inventory == null) return false;
        holder = manager.player.GetComponentInChildren<PlayerFoodHolder>();
        source = chest;
        if (canvasRoot == null || inventorySlots.Count != inventory.MaxSlotCount || chestSlots.Count != source.Capacity)
        {
            if (canvasRoot != null) { canvasRoot.SetActive(false); Destroy(canvasRoot); }
            inventorySlots.Clear(); chestSlots.Clear();
            BuildUI(chest.UIFont);
        }
        lockOwner = manager;
        previousInteraction = manager.isInteracting;
        previousTimeScale = Time.timeScale;
        manager.player.GetComponentInChildren<PlayerAttack>()?.CancelAttack();
        manager.player.GetComponentInChildren<KnifeShoot>()?.CancelAim();
        var body = manager.player.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
        IsOpen = true;
        manager.isInteracting = true;
        Time.timeScale = 0f;
        source.Changed += Refresh;
        source.SetOpenedVisual(true);
        canvasRoot.SetActive(true);
        title.text = source.DisplayName;
        TooltipUI.Instance?.Hide();
        EventSystem.current?.SetSelectedGameObject(null);
        status.text = "옮길 아이템을 클릭하세요. 요리 등급과 추가 가격은 그대로 유지됩니다.";
        Refresh(); Fit();
        Sfx.Play(SfxId.ChestOpen);
        return true;
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (source == null || !source.isActiveAndEnabled || lockOwner == null || lockOwner != Manager.Instance)
        { Close(); return; }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + 0.2f; Refresh(); }
    }

    private void LateUpdate()
    {
        if (!IsOpen) return;
        Time.timeScale = 0f;
        if (lockOwner != null) lockOwner.isInteracting = true;
        Fit();
    }

    public bool MoveInventorySlot(int index, bool wholeStack)
    {
        if (!IsOpen) return false;
        bool moved = source.TryDeposit(inventory, index, wholeStack, out string message);
        status.text = message; Refresh();
        return moved;
    }

    public bool MoveChestSlot(int index, bool wholeStack)
    {
        if (!IsOpen) return false;
        bool moved = source.TryWithdraw(inventory, index, wholeStack, out string message);
        status.text = message; Refresh();
        return moved;
    }

    public bool StoreHeldItem()
    {
        if (!IsOpen) return false;
        bool moved = source.TryDepositHeld(holder, out string message);
        status.text = message; Refresh();
        return moved;
    }

    private static bool WholeStackPressed => Keyboard.current != null &&
        (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);

    private void Refresh()
    {
        if (!IsOpen || source == null) return;
        inventoryCapacity.text = $"{inventory.items.Count}/{inventory.MaxSlotCount}칸";
        chestCapacity.text = $"{source.Items.Count}/{source.Capacity}칸";
        for (int i = 0; i < inventorySlots.Count; i++) FillSlot(inventorySlots[i], i < inventory.items.Count ? inventory.items[i] : null);
        for (int i = 0; i < chestSlots.Count; i++) FillSlot(chestSlots[i], i < source.Items.Count ? source.Items[i] : null);
        heldButton.interactable = holder != null && holder.HeldItem != null;
        heldLabel.text = heldButton.interactable ? $"손에 든 {holder.HeldItem.itemName} 보관" : "손에 든 아이템 보관";
        refreshSlotTooltip?.Invoke();
    }

    private static void FillSlot(SlotView view, InventorySlot slot)
    {
        bool occupied = slot != null && slot.item != null && slot.count > 0;
        view.icon.enabled = occupied && slot.item.icon != null;
        view.icon.sprite = occupied ? slot.item.icon : null;
        view.count.text = occupied ? slot.count.ToString("N0") : string.Empty;
        view.grade.enabled = occupied && slot.item.itemType == ItemType.Dish;
        if (view.grade.enabled)
        {
            var grade = DishGradeUtility.NormalizeForItem(slot.item, slot.dishGrade);
            view.grade.color = grade == DishGrade.Best ? new Color32(239, 181, 57, 255)
                : grade == DishGrade.High ? new Color32(66, 134, 73, 255)
                : grade == DishGrade.Medium ? new Color32(66, 112, 153, 255)
                : grade == DishGrade.Failed ? new Color32(166, 56, 40, 255) : new Color32(135, 117, 91, 255);
        }
    }

    private void ShowSlotTooltip(bool stored, int index, RectTransform anchor)
    {
        if (!IsOpen || source == null) return;
        var list = stored ? source.Items : inventory.items;
        var slot = index >= 0 && index < list.Count ? list[index] : null;
        TooltipUI.Instance?.Show(slot?.item, anchor, slot?.dishGrade ?? DishGrade.None, slot?.priceAdjustment ?? 0);
    }

    private void ShowSlotInfo(bool stored, int index)
    {
        if (!IsOpen || source == null) return;
        var list = stored ? source.Items : inventory.items;
        if (index < 0 || index >= list.Count || list[index] == null || list[index].item == null) return;
        var slot = list[index];
        string grade = slot.item.itemType == ItemType.Dish ? " · " + DishGradeUtility.GetName(DishGradeUtility.NormalizeForItem(slot.item, slot.dishGrade)) : string.Empty;
        string adjustment = slot.priceAdjustment == 0 ? string.Empty : $" · 추가 가격 {slot.priceAdjustment:+0;-0}원";
        string controls = stored ? "좌클릭: 1개 꺼내기   ·   우클릭: 묶음 전체 꺼내기"
            : "좌클릭: 1개 보관   ·   Shift+클릭: 묶음 전체 보관";
        status.text = $"{slot.item.itemName}{grade} · {slot.count:N0}개{adjustment}\n{controls}";
    }

    public void CloseIfSource(StorageChest chest) { if (source == chest) Close(); }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Sfx.Play(SfxId.ChestClose);
        refreshSlotTooltip = null;
        TooltipUI.Instance?.Hide();
        blockedUntilFrame = Time.frameCount + 1;
        if (source != null) { source.Changed -= Refresh; source.SetOpenedVisual(false); }
        if (canvasRoot != null) canvasRoot.SetActive(false);
        if (!GameSaveManager.BlocksGameplayInput)
        {
            Time.timeScale = previousTimeScale;
            if (lockOwner != null && lockOwner == Manager.Instance) lockOwner.isInteracting = previousInteraction;
        }
        EventSystem.current?.SetSelectedGameObject(null);
        source = null; lockOwner = null;
    }

    private void OnDisable() => Close();
    private void OnDestroy() { Close(); if (Instance == this) Instance = null; }

    private void BuildUI(Font suppliedFont)
    {
        font = GameFonts.Resolve(suppliedFont);
        canvasRoot = new GameObject("StorageChestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
        TavernUiTheme.ConfigureCanvas(canvasRoot.GetComponent<CanvasScaler>());
        var shade = Box(canvasRoot.transform, "StorageShade", 0, 0, 0, 0);
        shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero; shade.color = TavernUiTheme.Shade;
        var window = Box(canvasRoot.transform, "StorageChestWindow", 0, 0, 1100, 650);
        frame = window.rectTransform; frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
        TavernUiTheme.SkinDark(window);
        var paper = Box(frame, "StoragePaper", 16, -78, 1068, 556);
        TavernUiTheme.SkinLedgerPaper(paper); paper.raycastTarget = false;
        title = Label(frame, "StorageTitle", "보관 상자", 30, -18, 800, 44, 28, TavernUiTheme.Cream);
        var close = MakeButton(frame, "CloseStorage", "닫기 [Esc]", 966, -22, 106, 36, Close);
        inventoryCapacity = BuildPane("Inventory", "소지품", 32, inventory.MaxSlotCount, false, inventorySlots);
        chestCapacity = BuildPane("Chest", "보관함", 568, source.Capacity, true, chestSlots);
        heldButton = MakeButton(frame, "StoreHeldItem", "손에 든 아이템 보관", 32, -550, 500, 38, () => StoreHeldItem());
        heldLabel = heldButton.GetComponentInChildren<Text>();
        heldLabel.resizeTextForBestFit = true; heldLabel.resizeTextMinSize = 13; heldLabel.resizeTextMaxSize = 18;
        Label(frame, "StorageControls", "클릭: 1개 이동\nShift+클릭: 묶음 전체 이동", 568, -546, 500, 46, 18, TavernUiTheme.Ink);
        status = Label(frame, "StorageStatus", "", 32, -599, 1036, 34, 16, TavernUiTheme.Ink);
        canvasRoot.SetActive(false);
    }

    private Text BuildPane(string key, string caption, float x, int capacity, bool stored, List<SlotView> views)
    {
        var heading = Box(frame, key + "Heading", x, -92, 500, 40); TavernUiTheme.SkinDark(heading);
        Label(heading.transform, "Caption", caption, 14, -2, 330, 36, 22, TavernUiTheme.Cream);
        var used = Label(heading.transform, "Capacity", "", 350, -2, 136, 36, 18, TavernUiTheme.Cream); used.alignment = TextAnchor.MiddleRight;
        var gridFrame = Box(frame, key + "GridFrame", x, -144, 500, 392);
        TavernUiTheme.SkinSolidInset(gridFrame, TavernUiTheme.PanelPaper);
        var viewport = Box(gridFrame.transform, "Viewport", 10, -10, 480, 372);
        viewport.color = Color.clear; viewport.gameObject.AddComponent<RectMask2D>();
        var contentObject = new GameObject("Content", typeof(RectTransform));
        var content = contentObject.GetComponent<RectTransform>(); content.SetParent(viewport.transform, false);
        Place(content, 0, 0, 480, Mathf.Max(372f, Mathf.CeilToInt(capacity / 6f) * 72f + 8f));
        var scroll = gridFrame.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport.rectTransform; scroll.content = content; scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 36;
        for (int i = 0; i < capacity; i++)
        {
            int index = i;
            var cell = Box(content, key + "Slot" + i, 28 + i % 6 * 72, -8 - i / 6 * 72, 64, 64);
            cell.color = TavernUiTheme.SlotPaper;
            var button = cell.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => { if (stored) MoveChestSlot(index, WholeStackPressed); else MoveInventorySlot(index, WholeStackPressed); });
            Border(cell.transform, 0, 0, 64, 2); Border(cell.transform, 0, -62, 64, 2);
            Border(cell.transform, 0, 0, 2, 64); Border(cell.transform, 62, 0, 2, 64);
            var icon = Box(cell.transform, "Icon", 8, -5, 48, 48); icon.preserveAspect = true; icon.raycastTarget = false;
            var count = Label(cell.transform, "Count", "", 4, -43, 56, 18, 14, TavernUiTheme.Ink);
            count.alignment = TextAnchor.MiddleRight; count.resizeTextForBestFit = true; count.resizeTextMinSize = 9; count.resizeTextMaxSize = 14;
            var outline = count.gameObject.AddComponent<Outline>(); outline.effectColor = TavernUiTheme.Cream; outline.effectDistance = new Vector2(1, -1);
            var grade = Box(cell.transform, "Grade", 50, -5, 8, 8); grade.raycastTarget = false;
            views.Add(new SlotView { icon = icon, count = count, grade = grade });
            var hover = cell.gameObject.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ =>
            {
                ShowSlotInfo(stored, index);
                refreshSlotTooltip = () => ShowSlotTooltip(stored, index, cell.rectTransform);
                refreshSlotTooltip();
            });
            hover.triggers.Add(entry);
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ =>
            {
                refreshSlotTooltip = null;
                TooltipUI.Instance?.Hide(cell.rectTransform);
            });
            hover.triggers.Add(exit);
            if (stored)
            {
                var withdrawStack = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
                withdrawStack.callback.AddListener(data =>
                {
                    if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Right)
                        MoveChestSlot(index, true);
                });
                hover.triggers.Add(withdrawStack);
            }
        }
        return used;
    }

    private static void Border(Transform parent, float x, float y, float width, float height)
    {
        var image = Box(parent, "SlotBorder", x, y, width, height); image.color = new Color32(94, 59, 30, 255); image.raycastTarget = false;
    }

    private void Fit()
    {
        var rect = canvasRoot.transform as RectTransform;
        float scale = Mathf.Min(1f, (rect.rect.width - 40f) / 1100f, (rect.rect.height - 64f) / 650f);
        frame.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        frame.anchoredPosition = Vector2.zero;
    }

    private Button MakeButton(Transform parent, string name, string caption, float x, float y, float width, float height, UnityEngine.Events.UnityAction click)
    {
        var image = Box(parent, name, x, y, width, height); var button = image.gameObject.AddComponent<Button>();
        button.onClick.AddListener(click); TavernUiTheme.SkinButton(button);
        var label = Label(image.transform, "Label", caption, 4, 0, width - 8, height, 18, TavernUiTheme.Ink); label.alignment = TextAnchor.MiddleCenter;
        return button;
    }

    private static Image Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false); Place(rect, x, y, width, height);
        return obj.GetComponent<Image>();
    }

    private Text Label(Transform parent, string name, string value, float x, float y, float width, float height, int size, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false); Place(rect, x, y, width, height);
        var label = obj.GetComponent<Text>(); label.font = font; label.text = value; label.fontSize = size; label.color = color;
        label.raycastTarget = false; label.alignment = TextAnchor.MiddleLeft; label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, y); rect.sizeDelta = new Vector2(width, height);
    }
}
