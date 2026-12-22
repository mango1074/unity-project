using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class HotbarHUD : MonoBehaviour
{
    private const int SlotCount = InventoryManager.HotbarSlotCount;
    private const float SlotSize = 58f;
    private const float SlotGap = 6f;
    private const float Padding = 8f;
    private static readonly Color DefaultBorderColor = new Color32(108, 70, 46, 255);
    private static readonly Color ActivePaperColor = new Color32(255, 240, 200, 255);

    private static readonly Key[] SlotKeys =
    {
        Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7
    };

    private InventoryManager inventory;
    private GameObject canvasRoot;
    private RectTransform bar;
    private Text itemCaption;
    private readonly Image[] slotBorders = new Image[SlotCount];
    private readonly Image[] slotPapers = new Image[SlotCount];
    private readonly Image[] slotIcons = new Image[SlotCount];
    private readonly Text[] slotCounts = new Text[SlotCount];
    private readonly HotbarHover hoverTracker = new HotbarHover();

    private int activeIndex = -1;
    private Item trackedItem;
    private DishGrade trackedGrade;
    private int trackedAdjustment;
    private bool wasHoldingFromHotbar;
    private float nextScrollAt;

    internal static void Attach(InventoryManager inventory)
    {
        if (inventory == null || inventory.GetComponent<HotbarHUD>() != null) return;
        var hud = inventory.gameObject.AddComponent<HotbarHUD>();
        hud.inventory = inventory;
    }

    private void Awake()
    {
        if (inventory == null) inventory = GetComponent<InventoryManager>();
        BuildUI();
    }

    private void LateUpdate()
    {
        if (canvasRoot == null || inventory == null) return;
        var holder = inventory.ItemHolder;
        if (inventory.IsJournalVisible)
        {
            if (holder == null || holder.HeldItem != trackedItem) ClearTracking();
            hoverTracker.IsOver = false;
            canvasRoot.SetActive(false);
            return;
        }

        bool canShow = Manager.Instance != null && Manager.Instance.CanAct && Time.timeScale > 0f &&
            !GameSaveManager.BlocksGameplayInput && !NpcServicePause.BlocksWorldInput &&
            !NpcDialogueUI.BlocksWorldInput && !StorageChestUI.BlocksWorldInput &&
            StoreExpansionManager.Instance?.PlacementMode?.IsOpen != true &&
            DailyReportManager.Instance?.IsClosingOrShowing != true;
        canvasRoot.SetActive(canShow);
        if (!canShow)
        {
            hoverTracker.IsOver = false;
            return;
        }

        UpdatePosition();
        SyncHeldState();
        HandleInput();
        RefreshVisuals();
    }

    private void OnDisable()
    {
        if (inventory != null) inventory.ReservedHotbarSlot = -1;
        if (canvasRoot != null) canvasRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.ReservedHotbarSlot = -1;
        if (canvasRoot != null) Destroy(canvasRoot);
    }

    private void BuildUI()
    {
        canvasRoot = new GameObject("HotbarHUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 800f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        TavernUiTheme.ConfigureCanvas(scaler);

        float width = Padding * 2f + SlotCount * SlotSize + (SlotCount - 1) * SlotGap;
        float height = Padding * 2f + SlotSize;
        var barObject = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        bar = (RectTransform)barObject.transform;
        bar.SetParent(canvasRoot.transform, false);
        bar.sizeDelta = new Vector2(width, height);
        TavernUiTheme.SkinDark(barObject.GetComponent<Image>());
        var pointer = barObject.AddComponent<HotbarPointer>();
        pointer.Target = hoverTracker;

        var font = GameFonts.Resolve(null);
        var captionObj = new GameObject("HeldCaption", typeof(RectTransform), typeof(Text));
        var captionRect = (RectTransform)captionObj.transform;
        captionRect.SetParent(bar, false);
        captionRect.anchorMin = captionRect.anchorMax = new Vector2(0.5f, 1f);
        captionRect.pivot = new Vector2(0.5f, 0f);
        captionRect.anchoredPosition = new Vector2(0f, 6f);
        captionRect.sizeDelta = new Vector2(360f, 24f);
        itemCaption = captionObj.GetComponent<Text>();
        itemCaption.font = font;
        itemCaption.fontSize = 17;
        itemCaption.alignment = TextAnchor.MiddleCenter;
        itemCaption.color = TavernUiTheme.Cream;
        itemCaption.raycastTarget = false;
        var outline = captionObj.AddComponent<Outline>();
        outline.effectColor = TavernUiTheme.Ink;
        outline.effectDistance = new Vector2(1f, -1f);

        for (int i = 0; i < SlotCount; i++)
        {
            int slotIndex = i;
            var slotObj = new GameObject("Slot" + (i + 1), typeof(RectTransform), typeof(Image), typeof(Button));
            var slotRect = (RectTransform)slotObj.transform;
            slotRect.SetParent(bar, false);
            slotRect.anchorMin = slotRect.anchorMax = slotRect.pivot = new Vector2(0f, 0.5f);
            slotRect.anchoredPosition = new Vector2(Padding + i * (SlotSize + SlotGap), 0f);
            slotRect.sizeDelta = new Vector2(SlotSize, SlotSize);

            var border = slotObj.GetComponent<Image>();
            TavernUiTheme.SkinSolidInset(border, TavernUiTheme.SlotPaper);
            slotBorders[i] = border;
            slotPapers[i] = slotRect.Find("PaperSurface")?.GetComponent<Image>() ?? border;

            var button = slotObj.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => OnSlotClicked(slotIndex));

            var iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var iconRect = (RectTransform)iconObj.transform;
            iconRect.SetParent(slotRect, false);
            iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(38f, 38f);
            var icon = iconObj.GetComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = false;
            slotIcons[i] = icon;

            var numObj = new GameObject("Number", typeof(RectTransform), typeof(Text));
            var numRect = (RectTransform)numObj.transform;
            numRect.SetParent(slotRect, false);
            numRect.anchorMin = numRect.anchorMax = numRect.pivot = new Vector2(0f, 1f);
            numRect.anchoredPosition = new Vector2(5f, -3f);
            numRect.sizeDelta = new Vector2(18f, 16f);
            var num = numObj.GetComponent<Text>();
            num.font = font;
            num.fontSize = 12;
            num.color = Color.black;
            num.alignment = TextAnchor.UpperLeft;
            num.text = (i + 1).ToString();
            num.raycastTarget = false;

            var countObj = new GameObject("Count", typeof(RectTransform), typeof(Text));
            var countRect = (RectTransform)countObj.transform;
            countRect.SetParent(slotRect, false);
            countRect.anchorMin = new Vector2(0f, 0f);
            countRect.anchorMax = new Vector2(1f, 0f);
            countRect.pivot = new Vector2(0.5f, 0f);
            countRect.offsetMin = new Vector2(4f, 3f);
            countRect.offsetMax = new Vector2(-5f, 20f);
            var count = countObj.GetComponent<Text>();
            count.font = font;
            count.fontSize = 13;
            count.color = Color.black;
            count.alignment = TextAnchor.LowerRight;
            count.raycastTarget = false;
            countObj.SetActive(false);
            slotCounts[i] = count;
        }

        canvasRoot.SetActive(false);
    }

    private void UpdatePosition()
    {
        if (TutorialPanel.IsCardVisible)
        {
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(1f, 0f);
            bar.anchoredPosition = new Vector2(-16f, 16f);
        }
        else
        {
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0.5f, 0f);
            bar.anchoredPosition = new Vector2(0f, 14f);
        }
    }

    private void SyncHeldState()
    {
        var holder = inventory.ItemHolder;
        var held = holder != null ? holder.HeldItem : null;
        if (wasHoldingFromHotbar && activeIndex >= 0 && held == null)
        {
            var slot = inventory.GetDisplayedSlot(activeIndex);
            if (slot != null && slot.item == trackedItem &&
                DishGradeUtility.NormalizeForItem(slot.item, slot.dishGrade) == trackedGrade &&
                slot.priceAdjustment == trackedAdjustment && slot.count > 0)
            {
                inventory.SelectHotbarSlot(activeIndex, activeIndex);
                holder = inventory.ItemHolder;
                held = holder != null ? holder.HeldItem : null;
            }
            else
            {
                ClearTracking();
            }
        }

        if (held != trackedItem || (held != null &&
            (holder.HeldDishGrade != trackedGrade || holder.HeldPriceAdjustment != trackedAdjustment)))
        {
            wasHoldingFromHotbar = false;
            activeIndex = -1;
            trackedItem = held;
            trackedGrade = holder != null ? holder.HeldDishGrade : DishGrade.None;
            trackedAdjustment = holder != null ? holder.HeldPriceAdjustment : 0;
        }

        inventory.ReservedHotbarSlot = wasHoldingFromHotbar && activeIndex >= 0 && held != null &&
            inventory.GetDisplayedSlot(activeIndex) == null ? activeIndex : -1;
    }

    private void HandleInput()
    {
        if (Manager.Instance != null && Manager.Instance.isAttacking) return;
        var selectedUi = EventSystem.current?.currentSelectedGameObject;
        if (selectedUi != null && (selectedUi.GetComponent<InputField>() != null ||
            selectedUi.GetComponent<TMPro.TMP_InputField>() != null)) return;

        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            for (int i = 0; i < SlotKeys.Length; i++)
            {
                if (keyboard[SlotKeys[i]].wasPressedThisFrame)
                {
                    SelectSlot(i, allowToggleOff: true);
                    return;
                }
            }
        }

        var mouse = Mouse.current;
        if (mouse == null) return;
        float wheel = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) <= 0.01f || Time.unscaledTime < nextScrollAt) return;
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject() && !hoverTracker.IsOver) return;

        nextScrollAt = Time.unscaledTime + 0.06f;
        int step = wheel < 0f ? 1 : -1;
        int start = activeIndex >= 0 ? activeIndex : (step > 0 ? -1 : 0);
        int next = (start + step + SlotCount) % SlotCount;
        SelectSlot(next, allowToggleOff: false);
    }

    private void OnSlotClicked(int index)
    {
        if (Manager.Instance == null || !Manager.Instance.CanAct || Manager.Instance.isAttacking || Time.timeScale <= 0f)
            return;
        SelectSlot(index, allowToggleOff: true);
        RefreshVisuals();
    }

    private void SelectSlot(int index, bool allowToggleOff)
    {
        var holder = inventory.ItemHolder;
        if (allowToggleOff && index == activeIndex && wasHoldingFromHotbar && holder?.HeldItem != null)
        {
            inventory.ReservedHotbarSlot = -1;
            inventory.ReturnHeldItemToSlot(activeIndex);
            ClearTracking();
            return;
        }

        int returnIndex = wasHoldingFromHotbar ? activeIndex : -1;
        inventory.SelectHotbarSlot(index, returnIndex);
        activeIndex = index;
        var nowHeld = holder != null ? holder.HeldItem : null;
        wasHoldingFromHotbar = nowHeld != null;
        trackedItem = nowHeld;
        trackedGrade = holder != null ? holder.HeldDishGrade : DishGrade.None;
        trackedAdjustment = holder != null ? holder.HeldPriceAdjustment : 0;
        inventory.ReservedHotbarSlot = wasHoldingFromHotbar && inventory.GetDisplayedSlot(activeIndex) == null
            ? activeIndex : -1;
    }

    private void ClearTracking()
    {
        wasHoldingFromHotbar = false;
        activeIndex = -1;
        trackedItem = null;
        trackedGrade = DishGrade.None;
        trackedAdjustment = 0;
        if (inventory != null) inventory.ReservedHotbarSlot = -1;
    }

    private void RefreshVisuals()
    {
        var holder = inventory.ItemHolder;
        var held = holder != null ? holder.HeldItem : null;
        Item tutorialTarget = FirstDayTutorial.HoldTarget;

        for (int i = 0; i < SlotCount; i++)
        {
            var slot = inventory.GetDisplayedSlot(i);
            bool showingHeld = wasHoldingFromHotbar && i == activeIndex && held != null;
            Item displayItem = null;
            int displayCount = 0;

            if (showingHeld)
            {
                if (slot != null && slot.item == held &&
                    DishGradeUtility.NormalizeForItem(slot.item, slot.dishGrade) == holder.HeldDishGrade &&
                    slot.priceAdjustment == holder.HeldPriceAdjustment)
                {
                    displayItem = slot.item;
                    displayCount = slot.count + 1;
                }
                else
                {
                    displayItem = held;
                    displayCount = 1;
                }
            }
            else if (slot != null && slot.item != null && slot.count > 0)
            {
                displayItem = slot.item;
                displayCount = slot.count;
            }

            slotIcons[i].sprite = displayItem != null ? displayItem.icon : null;
            slotIcons[i].enabled = displayItem != null && displayItem.icon != null;
            slotCounts[i].text = displayCount.ToString();
            slotCounts[i].color = Color.black;
            slotCounts[i].gameObject.SetActive(displayCount >= 1);

            bool selected = i == activeIndex;
            slotBorders[i].color = selected ? TavernUiTheme.Gold : DefaultBorderColor;
            bool blink = tutorialTarget != null && displayItem == tutorialTarget && !showingHeld;
            slotPapers[i].color = blink ? FirstDayTutorial.BlinkColor(TavernUiTheme.SlotPaper)
                : selected ? ActivePaperColor : TavernUiTheme.SlotPaper;
        }

        if (held == null)
        {
            itemCaption.text = string.Empty;
        }
        else
        {
            var grade = DishGradeUtility.NormalizeForItem(held, holder.HeldDishGrade);
            itemCaption.text = grade == DishGrade.None ? held.itemName : $"{held.itemName} · {DishGradeUtility.GetName(grade)}";
        }
    }

    private sealed class HotbarHover { internal bool IsOver; }

    private sealed class HotbarPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        internal HotbarHover Target;
        public void OnPointerEnter(PointerEventData eventData) { if (Target != null) Target.IsOver = true; }
        public void OnPointerExit(PointerEventData eventData) { if (Target != null) Target.IsOver = false; }
        private void OnDisable() { if (Target != null) Target.IsOver = false; }
    }
}
