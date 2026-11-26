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
    private readonly Button handAction;
    private readonly Text handActionLabel;
    private readonly Text handStatus;
    private int lastUsed = -1;
    private int? lastMoney;
    private bool slotsFramed;

    internal RectTransform Window { get; }
    internal bool IsOpen => inventory != null && inventory.IsJournalVisible;

    internal InventoryJournalView(InventoryManager inventory, Vector2 size, Font font, System.Action close)
    {
        this.inventory = inventory;
        panel = inventory.JournalPanel;
        var equipment = panel.GetComponentsInChildren<EquipmentSlotUI>(true);
        var overlay = panel.GetComponent<Image>();
        if (overlay == null) overlay = panel.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinJournalBackdrop(overlay);

        Window = MakeRect(panel, "InventoryWindow", 0, 0, size.x, size.y);
        TooltipUI.Instance?.DockToInventory(Window);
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
        var closeButton = closeRect.gameObject.AddComponent<Button>();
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

        float helpWidth = size.x - 80;
        var help = MakeRect(Window, "Controls", 40, 562, helpWidth, 83);
        TavernUiTheme.SkinSolidInset(help.gameObject.AddComponent<Image>(), TavernUiTheme.PanelPaper);

        if (inventory.UsesCursorSelection)
        {
            Label(help, "Pickup", "좌클릭  묶음 이동   ·   휠 클릭  손에 들기   ·   장비 칸 클릭  장착   ·   Esc  취소",
                18, 5, helpWidth - 200, 35, 17, TavernUiTheme.Ink, font);
            handStatus = Label(help, "HandStatus", "", 18, 40, helpWidth - 200, 33, 17, TavernUiTheme.Ink, font);
            var actionRect = MakeRect(help, "HandAction", helpWidth - 168, 18, 150, 47);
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
        }
        else
        {
            Label(help, "Pickup", "좌클릭  손에 들기·교체   ·   같은 묶음이나 빈 칸 좌클릭  내려놓기",
                18, 5, 950, 35, 18, TavernUiTheme.Ink, font);
            Label(help, "Unequip", "장비를 들고 맞는 칸 클릭  장착·교체   ·   빈손으로 클릭  해제   ·   Esc  닫기",
                18, 40, 950, 33, 17, TavernUiTheme.Ink, font);
        }
    }

    internal void SetVisible(bool visible)
    {
        if (inventory == null) return;
        if (!visible && IsOpen && TooltipUI.Instance != null) TooltipUI.Instance.Hide();
        inventory.SetJournalVisible(visible);
        if (!visible) return;

        if (!slotsFramed)
        {
            foreach (var slot in panel.GetComponentsInChildren<InventorySlotUI>())
                TavernUiTheme.SkinSolidInset(slot.GetComponent<Image>(), TavernUiTheme.SlotPaper);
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
            JournalMenu.FitPage(Window, panel, TooltipUI.Instance != null ? TooltipUI.InventoryDockWidth : 0f);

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
        if (handAction == null) return;

        var selected = inventory.CursorStack;
        var held = inventory.ItemHolder?.HeldItem;
        string buttonLabel = selected == null && held != null ? "손 비우기" : "손에 들기";
        if (handActionLabel.text != buttonLabel) handActionLabel.text = buttonLabel;

        bool canUse = selected != null || held != null;
        if (handAction.interactable != canUse) handAction.interactable = canUse;

        string status = inventory.CursorStatus ??
            (selected != null ? $"집은 묶음  {selected.item.itemName} ×{selected.count:N0}"
                : held != null ? $"손에 든 아이템  {held.itemName}" : "손에 든 아이템 없음");
        if (handStatus.text != status) handStatus.text = status;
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
