using System.Linq;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DailyMenuView
{
    private readonly StoreManager store;
    private readonly Text heading, status, limit, traffic;
    private readonly Text[] dishes = new Text[StoreManager.DailyMenuLimit];
    private readonly Button toggleButton, confirmButton, decrementButton, incrementButton;
    private readonly Text toggleLabel, intakeLabel, opening, closing;
    private readonly Button openEarlier, openLater, closeEarlier, closeLater;
    private readonly Button intakeButton;
    internal RectTransform Root { get; }
    private CookingRecipe selectedRecipe;

    internal DailyMenuView(StoreManager store, RectTransform content, Font font)
    {
        const int dishRowsTop = 101;
        const int dishRowSpacing = 24;
        int controlsTop = dishRowsTop + dishes.Length * dishRowSpacing + 5;

        this.store = store;
        var card = new GameObject("DailyMenu", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rect = (RectTransform)card.transform;
        Root = rect;
        rect.SetParent(content, false);
        card.GetComponent<LayoutElement>().preferredHeight = controlsTop + 158;
        var background = card.GetComponent<Image>();
        TavernUiTheme.SkinSolidInset(background, TavernUiTheme.SlotPaper);
        background.raycastTarget = false;

        AddIcon(rect, "MenuLedger", 12, 7, 26);
        heading = AddLabel(rect, "Heading", font, 21, 0, 1, 44, -12, 6, 27);
        heading.fontStyle = FontStyle.Bold;
        opening = AddLabel(rect, "OpeningHour", font, 17, 0, .5f, 15, -79, 34, 31);
        closing = AddLabel(rect, "ClosingHour", font, 17, .5f, 1, 10, -79, 34, 31);
        openEarlier = AddButton(rect, font, "OpenEarlier", .5f, .5f, -75, -44, 35, "−", out _);
        openLater = AddButton(rect, font, "OpenLater", .5f, .5f, -41, -10, 35, "+", out _);
        closeEarlier = AddButton(rect, font, "CloseEarlier", 1, 1, -75, -44, 35, "−", out _);
        closeLater = AddButton(rect, font, "CloseLater", 1, 1, -41, -10, 35, "+", out _);
        openEarlier.onClick.AddListener(() => ChangeHours(true, -1));
        openLater.onClick.AddListener(() => ChangeHours(true, 1));
        closeEarlier.onClick.AddListener(() => ChangeHours(false, -1));
        closeLater.onClick.AddListener(() => ChangeHours(false, 1));

        AddIcon(rect, "MenuStock", 12, 77, 23);
        var quantities = AddLabel(rect, "Quantities", font, 15, 0, 1, 42, -12, 76, 22);
        quantities.text = "완성 · 조리 중 · 재료로 더 만들기 · 접수 가능";
        for (int i = 0; i < dishes.Length; i++)
            dishes[i] = AddLabel(rect, "Dish" + (i + 1), font, 16, 0, 1, 14, -14, dishRowsTop + i * dishRowSpacing, 22);

        toggleButton = AddButton(rect, font, "ToggleDish", 0, .5f, 12, -4, controlsTop, "메뉴에 등록", out toggleLabel);
        toggleButton.onClick.AddListener(() => { store.ToggleDailyMenuRecipe(selectedRecipe); Refresh(); });
        confirmButton = AddButton(rect, font, "Confirm", .5f, 1, 4, -12, controlsTop, "메뉴 확정", out _);
        confirmButton.onClick.AddListener(() => { store.ConfirmDailyMenu(); Refresh(); });

        limit = AddLabel(rect, "PortionLimit", font, 16, 0, 1, 14, -84, controlsTop + 37, 28);
        decrementButton = AddButton(rect, font, "LowerLimit", 1, 1, -80, -48, controlsTop + 37, "−", out _);
        decrementButton.onClick.AddListener(() => { store.ChangePortionLimit(selectedRecipe, -1); Refresh(); });
        incrementButton = AddButton(rect, font, "RaiseLimit", 1, 1, -44, -12, controlsTop + 37, "+", out _);
        incrementButton.onClick.AddListener(() => { store.ChangePortionLimit(selectedRecipe, 1); Refresh(); });

        status = AddLabel(rect, "Status", font, 15, 0, 1, 14, -14, controlsTop + 68, 23);
        traffic = AddLabel(rect, "RushHours", font, 14, 0, 1, 14, -14, controlsTop + 89, 20);
        traffic.text = GameplayTestSettings.UsesRestaurantProgression && StoreManager.Instance != null
            ? StoreManager.Instance.ServiceHours + " · 낮에는 재료 수집" : StoreTraffic.RushHours;

        intakeButton = AddButton(rect, font, "OrderIntake", 0, 1, 12, -12, controlsTop + 117, "", out intakeLabel);
        intakeButton.onClick.AddListener(() => { store.ToggleOrderIntake(); Refresh(); });
    }

    internal void ShowRecipe(CookingRecipe recipe)
    {
        selectedRecipe = recipe;
        Refresh();
    }

    private void ChangeHours(bool opening, int direction)
    {
        store.ChangeServiceHour(opening, direction);
        Refresh();
    }

    private void Refresh()
    {
        if (store == null) return;
        var menu = store.DailyMenu;
        var supply = store.GetMenuSupply();
        heading.text = $"오늘의 메뉴   {menu.Count} / {StoreManager.DailyMenuLimit}";
        for (int i = 0; i < dishes.Length; i++)
        {
            if (i >= menu.Count)
            {
                dishes[i].text = $"{i + 1}. —";
                dishes[i].color = TavernUiTheme.Ink;
                continue;
            }

            var recipe = menu[i];
            var stock = supply[recipe];
            string state = stock.Available > 0 ? stock.Available.ToString("N0") :
                !string.IsNullOrEmpty(stock.Blocker) ? stock.Blocker : "품절";
            dishes[i].text = $"{i + 1}. {recipe.DisplayName}   {stock.Prepared:N0} · {stock.InProgress:N0} · {stock.Raw:N0} · {state}";
            dishes[i].color = stock.Available == 0 ? new Color32(141, 60, 32, 255) : TavernUiTheme.Ink;
        }

        bool selected = selectedRecipe != null && menu.Contains(selectedRecipe);
        bool editable = store.CanEditDailyMenu;
        int specialtyBonus = StoreTraffic.SpecialtyBonusFor(store.gameObject.scene.path, selectedRecipe, DishGrade.Medium);
        traffic.text = specialtyBonus > 0
            ? $"이 요리 판매 보너스 +{specialtyBonus:N0}원 · 중급 이상"
            : GameplayTestSettings.UsesRestaurantProgression
                ? store.ServiceHours + " · " + StoreTraffic.DinnerRushHours : StoreTraffic.RushHours;
        var journal = GameSaveManager.Instance?.Discoveries;
        int crimsonBonus = journal?.CrimsonBonus(selectedRecipe?.ResultItem) ?? 0;
        if (crimsonBonus > 0)
            traffic.text = $"심홍 +{crimsonBonus:N0}원 · 공통 {journal.CrimsonSalesRemaining}접시 남음" +
                (specialtyBonus > 0 ? $" · 중급 이상 +{specialtyBonus:N0}원" : "");
        if (FirstDayTutorial.FirstService) traffic.text = "첫 영업 17~20시 · 목표 3접시";
        opening.text = $"개점 {store.PlannedOpenHour:D2}:00";
        closing.text = $"마감 {store.PlannedCloseHour:D2}:00";
        bool changeHours = editable && !FirstDayTutorial.FirstService;
        bool canShorten = changeHours && store.PlannedCloseHour - store.PlannedOpenHour > 1;
        openEarlier.interactable = changeHours && store.PlannedOpenHour > 0;
        openLater.interactable = canShorten;
        closeEarlier.interactable = canShorten;
        closeLater.interactable = changeHours && store.PlannedCloseHour < 24;
        toggleLabel.text = selected ? "메뉴에서 빼기" : "메뉴에 등록";
        toggleButton.interactable = editable && StoreManager.IsMenuRecipe(selectedRecipe)
            && (selected || menu.Count < StoreManager.DailyMenuLimit);
        var confirmationIssue = store.DailyMenuConfirmationIssue(supply);
        confirmButton.interactable = editable && !store.DailyMenuConfirmed && confirmationIssue == null;
        var selectedStock = selected ? supply[selectedRecipe] : default;
        limit.text = selected ? $"하루 판매량   {(selectedStock.Limit > 0 ? selectedStock.Limit + "접시" : "재고만큼")}"
            + $" · {selectedStock.Sold:N0} 판매 / {selectedStock.Pending:N0} 주문" : "등록한 요리를 선택해 하루 판매량을 조정하세요.";
        decrementButton.interactable = editable && selected && selectedStock.Limit > 0;
        incrementButton.interactable = editable && selected && selectedStock.Limit < StoreManager.MaxPortionLimit;

        int pending = supply.Values.Sum(stock => stock.Pending);
        intakeButton.interactable = store.IsStoreOpen;
        intakeLabel.text = store.IsOrderIntakePaused ? "신규 주문 다시 받기" : "신규 주문 잠시 멈추기";
        status.text = store.IsStoreOpen
            ? $"{(store.IsTakingOrders ? "신규 접수 중" : "신규 접수 중지")} · 접수된 주문 {pending}건"
            : DailyReportManager.Instance?.IsDayInProgress == true ? $"마감 · 남은 주문 {pending}건"
            : store.DailyMenuConfirmed ? $"개점 예정 {store.PlannedOpenHour:D2}:00"
            : confirmationIssue ?? "메뉴를 확정하면 예약한 시간에 개점해요.";
        UpdateTutorialHighlight();
    }

    internal void UpdateTutorialHighlight()
    {
        CookingRecipe target = FirstDayTutorial.MenuTarget;
        if (target == null || store == null || store.DailyMenuConfirmed || !Root.gameObject.activeSelf)
        {
            ResetHighlight();
            return;
        }
        bool registered = store.DailyMenu.Contains(target);
        bool blinkToggle = !registered && selectedRecipe == target && toggleButton.interactable;
        bool blinkConfirm = registered && confirmButton.interactable;
        toggleButton.image.color = blinkToggle ? FirstDayTutorial.BlinkColor(Color.white) : Color.white;
        confirmButton.image.color = blinkConfirm ? FirstDayTutorial.BlinkColor(Color.white) : Color.white;
    }

    internal void ResetHighlight()
    {
        toggleButton.image.color = Color.white;
        confirmButton.image.color = Color.white;
    }

    private static void AddIcon(RectTransform parent, string name, int x, int top, int size)
    {
        var sprite = Resources.Load<Sprite>("StoreService/" + name);
        if (sprite == null) return;
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        SetRow(rect, 0, 0, x, x + size, top, size);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    private static Button AddButton(RectTransform parent, Font font, string name, float leftAnchor, float rightAnchor,
        int left, int right, int top, string caption, out Text label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        SetRow(rect, leftAnchor, rightAnchor, left, right, top, 29);
        var button = go.GetComponent<Button>();
        button.targetGraphic = go.GetComponent<Image>();
        label = AddLabel(rect, "Label", font, 16, 0, 1, 5, -5, 0, 29);
        label.alignment = TextAnchor.MiddleCenter;
        label.text = caption;
        TavernUiTheme.SkinButton(button);
        return button;
    }

    private static Text AddLabel(RectTransform parent, string name, Font font, int size,
        float leftAnchor, float rightAnchor, int left, int right, int top, int height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        SetRow(rect, leftAnchor, rightAnchor, left, right, top, height);
        var label = go.GetComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 12;
        label.resizeTextMaxSize = size;
        label.color = TavernUiTheme.Ink;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        return label;
    }

    private static void SetRow(RectTransform rect, float leftAnchor, float rightAnchor,
        int left, int right, int top, int height)
    {
        rect.anchorMin = new Vector2(leftAnchor, 1);
        rect.anchorMax = new Vector2(rightAnchor, 1);
        rect.offsetMin = new Vector2(left, -top - height);
        rect.offsetMax = new Vector2(right, -top);
    }
}
