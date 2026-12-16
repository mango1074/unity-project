using UnityEngine;
using UnityEngine.UI;

/// Places the existing inventory and equipment controls in the common journal frame.
internal sealed class InventoryJournalView
{
    private const int Columns = 7;
    private const int VisibleRows = 4;
    private const float CellSize = 83f;
    private const float Gap = 9f;

    private readonly InventoryManager inventory;
    private readonly RectTransform panel;
    private readonly Text capacity;
    private readonly Text money;
    private readonly Button closeButton;
    private readonly Button handAction;
    private readonly Text handActionLabel;
    private readonly Text handStatus;
    private readonly RectTransform handControls;
    private readonly RectTransform heldSlot;
    private readonly Image heldIcon;
    private readonly Text heldName;
    private Item shownHeldItem;
    private DishGrade shownHeldGrade;
    private int shownHeldAdjustment;
    private bool hoveringHeldSlot;
    private bool canEatHeldItem;
    private int lastUsed = -1;
    private int? lastMoney;
    private bool slotsFramed;

    internal RectTransform Window { get; }
    internal bool IsOpen => inventory != null && inventory.IsJournalVisible;

    internal InventoryJournalView(InventoryManager inventory, Vector2 size, Font font, System.Action close)
    {
        this.inventory = inventory;
        panel = inventory.JournalPanel;
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var equipment = panel.GetComponentsInChildren<EquipmentSlotUI>(true);
        var overlay = panel.GetComponent<Image>();
        if (overlay == null) overlay = panel.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinJournalBackdrop(overlay);

        Window = MakeRect(panel, "InventoryWindow", 0, 0, size.x, size.y);
        Window.anchorMin = Window.anchorMax = Window.pivot = new Vector2(0.5f, 0.5f);
        TavernUiTheme.SkinDark(Window.gameObject.AddComponent<Image>());
        var paper = MakeRect(Window, "LedgerPaper", 14, 14, size.x - 28, size.y - 28);
        var paperImage = paper.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinLedgerPaper(paperImage);
        paperImage.raycastTarget = false;
        TavernUiTheme.AddCornerHerbs(Window);

        var header = MakeRect(Window, "Header", 14, 14, size.x - 28, 66);
        TavernUiTheme.SkinDark(header.gameObject.AddComponent<Image>());
        Label(header, "Title", "인벤토리", 19, 0, 320, 66, 30, TavernUiTheme.Cream, font);
        money = Label(header, "Money", "", size.x - 414, 0, 272, 66, 19, TavernUiTheme.Cream, font);
        money.alignment = TextAnchor.MiddleRight;

        var closeRect = MakeRect(header, "Close", size.x - 126, 15, 83, 36);
        var closeImage = closeRect.gameObject.AddComponent<Image>();
        closeButton = closeRect.gameObject.AddComponent<Button>();
        closeButton.targetGraphic = closeImage;
        closeButton.onClick.AddListener(() => close());
        var closeLabel = Label(closeRect, "Label", "닫기", 0, 0, 83, 36, 15, TavernUiTheme.Ink, font);
        closeLabel.alignment = TextAnchor.MiddleCenter;
        TavernUiTheme.SkinButton(closeButton);

        const float gridWidth = Columns * CellSize + (Columns - 1) * Gap;
        const float gridHeight = VisibleRows * CellSize + (VisibleRows - 1) * Gap;
        var storageTitle = Section(Window, "StorageHeader", "보관함", 40, 103, gridWidth + 24, font);
        capacity = Label(storageTitle, "Capacity", "", gridWidth - 105, 0, 113, 39, 17, TavernUiTheme.Cream, font);
        capacity.alignment = TextAnchor.MiddleRight;

        var gridFrame = MakeRect(Window, "Storage", 40, 150, gridWidth + 24, gridHeight + 24);
        TavernUiTheme.SkinSolidInset(gridFrame.gameObject.AddComponent<Image>(), TavernUiTheme.PanelPaper);
        var viewport = MakeRect(gridFrame, "Viewport", 12, 12, gridWidth, gridHeight);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hitArea = viewport.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;

        var content = inventory.JournalContent;
        content.SetParent(viewport, false);
        int rows = Mathf.CeilToInt(inventory.MaxSlotCount / (float)Columns);
        Position(content, 0, 0, gridWidth, rows > 0 ? rows * (CellSize + Gap) - Gap : 0);
        var grid = content.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset();
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.cellSize = new Vector2(CellSize, CellSize);
        grid.spacing = new Vector2(Gap, Gap);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        if (content.TryGetComponent(out ContentSizeFitter fitter)) fitter.enabled = false;

        var scroll = gridFrame.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;

        Section(Window, "EquipmentHeader", "장착 장비", 730, 103, 310, font);
        var gear = MakeRect(Window, "Equipment", 730, 150, 310, gridHeight + 24);
        TavernUiTheme.SkinSolidInset(gear.gameObject.AddComponent<Image>(), TavernUiTheme.PanelPaper);
        foreach (var slot in equipment)
        {
            var rect = (RectTransform)slot.transform;
            rect.SetParent(gear, false);
            float row = 18 + System.Array.IndexOf(EquipmentPresentation.DisplaySlots, slot.SlotType) * 87;
            Position(rect, 21, row, 66, 66);
            string caption = EquipmentPresentation.SlotName(slot.SlotType);
            Label(gear, slot.name + "Label", caption, 108, row, 127, 66, 19, TavernUiTheme.Ink, font);
        }

        if (inventory.UsesCursorSelection)
        {
            float controlsWidth = size.x - 80;
            handControls = MakeRect(Window, "HandControls", 40, 550, controlsWidth, 88);
            TavernUiTheme.SkinSolidInset(handControls.gameObject.AddComponent<Image>(), TavernUiTheme.PanelPaper);

            // 손에 든 한 개는 보관함 수량과 별도로 표시한다.
            heldSlot = MakeRect(handControls, "HeldItemSlot", 12, 11, 350, 66);
            heldSlot.gameObject.AddComponent<Image>().color = Color.clear;
            var frame = MakeRect(heldSlot, "Slot", 0, 0, 66, 66);
            TavernUiTheme.SkinSolidInset(frame.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);
            heldIcon = MakeRect(frame, "Icon", 7, 7, 52, 52).gameObject.AddComponent<Image>();
            heldIcon.preserveAspect = true;
            heldIcon.raycastTarget = false;
            heldIcon.enabled = false;
            Label(heldSlot, "Caption", "손에 든 아이템", 80, 4, 270, 24, 15, TavernUiTheme.Ink, font);
            heldName = Label(heldSlot, "Name", "빈손", 80, 28, 270, 34, 20, TavernUiTheme.Ink, font);
            heldName.resizeTextForBestFit = true;
            heldName.resizeTextMinSize = 13;
            heldName.resizeTextMaxSize = 20;
            heldSlot.gameObject.AddComponent<EncyclopediaEntryHover>().OnHover = inside =>
            {
                hoveringHeldSlot = inside;
                UpdateHeldTooltip();
            };
            handStatus = Label(handControls, "HandStatus", "", 378, 0, controlsWidth - 560, 88, 17, TavernUiTheme.Ink, font);
            var actionRect = MakeRect(handControls, "HandAction", controlsWidth - 168, 20, 150, 47);
            var image = actionRect.gameObject.AddComponent<Image>();
            handAction = actionRect.gameObject.AddComponent<Button>();
            handAction.targetGraphic = image;
            handAction.onClick.AddListener(() =>
            {
                inventory.ApplyHandAction();
                RefreshHandControls();
            });
            TavernUiTheme.SkinButton(handAction);

            var icon = MakeRect(actionRect, "HandIcon", 18, 11, 24, 24).gameObject.AddComponent<Image>();
            icon.sprite = Resources.Load<Sprite>("TavernUI/InventoryHand");
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = icon.sprite != null;
            handActionLabel = Label(actionRect, "Label", "손에 들기", 49, 0, 85, 47, 19, TavernUiTheme.Ink, font);
            handActionLabel.alignment = TextAnchor.MiddleCenter;
            handControls.gameObject.SetActive(false);
        }
    }

    internal void SetVisible(bool visible)
    {
        if (inventory == null) return;
        if (!visible && IsOpen)
        {
            hoveringHeldSlot = false;
            TooltipUI.Instance?.Hide();
        }
        inventory.SetJournalVisible(visible);
        if (!visible)
        {
            if (closeButton != null) closeButton.image.color = Color.white;
            if (handAction != null) handAction.image.color = Color.white;
            return;
        }

        if (!slotsFramed)
        {
            var slots = panel.GetComponentsInChildren<InventorySlotUI>(true);
            for (int i = 0; i < slots.Length; i++)
            {
                TavernUiTheme.SkinSolidInset(slots[i].GetComponent<Image>(), TavernUiTheme.SlotPaper);
                if (i < InventoryManager.HotbarSlotCount) slots[i].SetHotbarNumber(i + 1);
            }
            foreach (var slot in panel.GetComponentsInChildren<EquipmentSlotUI>())
                TavernUiTheme.SkinSolidInset(slot.GetComponent<Image>(), TavernUiTheme.SlotPaper);
            slotsFramed = true;
        }

        panel.SetAsLastSibling();
        var tooltip = TooltipUI.Instance;
        if (tooltip != null && tooltip.transform.parent == panel.parent)
            tooltip.transform.SetAsLastSibling();
        Fit();
    }

    internal void Fit()
    {
        if (!IsOpen) return;
        if (panel.rect.width > 0 && panel.rect.height > 0)
            JournalMenu.FitPage(Window, panel);

        var wallet = MoneyManager.Instance;
        int balance = wallet != null ? wallet.CurrentMoney : 0;
        if (lastMoney != balance)
        {
            lastMoney = balance;
            money.text = $"소지금  {balance:N0}원";
        }

        RefreshHandControls();

        int used = inventory.items.Count;
        if (used == lastUsed) return;
        lastUsed = used;
        capacity.text = $"{used} / {inventory.MaxSlotCount} 칸";
    }

    private void RefreshHandControls()
    {
        if (closeButton != null)
            closeButton.image.color = FirstDayTutorial.ShouldCloseInventory
                ? FirstDayTutorial.BlinkColor(Color.white) : Color.white;
        if (handAction == null) return;

        var selected = inventory.CursorStack;
        var holder = inventory.ItemHolder;
        var held = holder != null ? holder.HeldItem : null;
        var grade = holder != null ? holder.HeldDishGrade : DishGrade.None;
        int adjustment = holder != null ? holder.HeldPriceAdjustment : 0;
        if (held != shownHeldItem || grade != shownHeldGrade || adjustment != shownHeldAdjustment)
        {
            shownHeldItem = held;
            shownHeldGrade = grade;
            shownHeldAdjustment = adjustment;
            heldIcon.sprite = held != null ? held.icon : null;
            heldIcon.enabled = heldIcon.sprite != null;
            heldName.text = held == null ? "빈손" : grade == DishGrade.None
                ? held.itemName : $"{held.itemName} · {DishGradeUtility.GetName(grade)}";
            canEatHeldItem = TooltipUI.FoodEffect(held) != null;
            if (hoveringHeldSlot) UpdateHeldTooltip();
        }
        string buttonLabel = selected == null && held != null ? "손 비우기" : "손에 들기";
        if (handActionLabel.text != buttonLabel) handActionLabel.text = buttonLabel;

        bool canUse = selected != null || held != null;
        if (handAction.interactable != canUse) handAction.interactable = canUse;

        Item target = FirstDayTutorial.HoldTarget;
        string status = inventory.CursorStatus ??
            (selected != null ? $"집은 묶음  {selected.item.itemName} ×{selected.count:N0}"
                : target != null ? $"'{target.itemName}' — 우클릭(또는 휠 클릭)으로 바로 손에 들기"
                : canEatHeldItem ? "인벤토리를 닫고 F를 누르면 먹어요." : string.Empty);
        if (handStatus.text != status) handStatus.text = status;
        bool blinkHand = target != null && selected != null && selected.item == target && handAction.interactable;
        handAction.image.color = blinkHand ? FirstDayTutorial.BlinkColor(Color.white) : Color.white;
        bool visible = canUse || !string.IsNullOrEmpty(status);
        if (!visible) hoveringHeldSlot = false;
        if (handControls.gameObject.activeSelf != visible) handControls.gameObject.SetActive(visible);
    }

    private void UpdateHeldTooltip()
    {
        if (hoveringHeldSlot && shownHeldItem != null)
            TooltipUI.Instance?.Show(shownHeldItem, heldSlot, shownHeldGrade, shownHeldAdjustment);
        else
            TooltipUI.Instance?.Hide(heldSlot);
    }

    private static RectTransform Section(RectTransform parent, string name, string caption,
        float x, float y, float width, Font font)
    {
        var rect = MakeRect(parent, name, x, y, width, 39);
        TavernUiTheme.SkinDark(rect.gameObject.AddComponent<Image>());
        Label(rect, "Label", caption, 15, 0, width - 30, 39, 21, TavernUiTheme.Cream, font);
        return rect;
    }

    private static Text Label(RectTransform parent, string name, string caption, float x, float y,
        float width, float height, int size, Color color, Font font)
    {
        var label = MakeRect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = caption;
        label.color = color;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform MakeRect(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Position(rect, x, y, width, height);
        return rect;
    }

    private static void Position(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
