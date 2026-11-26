using System.Linq;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DailyMenuView
{
    private readonly StoreManager store;
    private readonly Text heading, status, limit;
    private readonly Text[] dishes = new Text[StoreManager.DailyMenuLimit];
    private readonly Button toggleButton, confirmButton, decrementButton, incrementButton;
    private readonly Text toggleLabel, intakeLabel;
    private readonly Button intakeButton;
    internal RectTransform Root { get; }
    private CookingRecipe selectedRecipe;

    internal DailyMenuView(StoreManager store, RectTransform content, Font font)
    {
        this.store = store;
        var card = new GameObject("DailyMenu", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var rect = (RectTransform)card.transform;
        Root = rect;
        rect.SetParent(content, false);
        card.GetComponent<LayoutElement>().preferredHeight = 295;
        var background = card.GetComponent<Image>();
        TavernUiTheme.SkinSolidInset(background, TavernUiTheme.SlotPaper);
        background.raycastTarget = false;

        AddIcon(rect, "MenuLedger", 12, 7, 26);
        heading = AddLabel(rect, "Heading", font, 21, 0, 1, 44, -12, 6, 27);
        heading.fontStyle = FontStyle.Bold;
        AddIcon(rect, "MenuStock", 12, 36, 23);
        var quantities = AddLabel(rect, "Quantities", font, 15, 0, 1, 42, -12, 35, 22);
        quantities.text = "완성 · 조리 중 · 재료로 더 만들기 · 접수 가능";
        for (int i = 0; i < dishes.Length; i++)
            dishes[i] = AddLabel(rect, "Dish" + (i + 1), font, 16, 0, 1, 14, -14, 60 + i * 24, 22);

        toggleButton = AddButton(rect, font, "ToggleDish", 0, .5f, 12, -4, 137, "메뉴에 등록", out toggleLabel);
        toggleButton.onClick.AddListener(() => { store.ToggleDailyMenuRecipe(selectedRecipe); Refresh(); });
        confirmButton = AddButton(rect, font, "Confirm", .5f, 1, 4, -12, 137, "메뉴 확정", out _);
        confirmButton.onClick.AddListener(() => { store.ConfirmDailyMenu(); Refresh(); });

        limit = AddLabel(rect, "PortionLimit", font, 16, 0, 1, 14, -84, 174, 28);
        decrementButton = AddButton(rect, font, "LowerLimit", 1, 1, -80, -48, 174, "−", out _);
        decrementButton.onClick.AddListener(() => { store.ChangePortionLimit(selectedRecipe, -1); Refresh(); });
        incrementButton = AddButton(rect, font, "RaiseLimit", 1, 1, -44, -12, 174, "+", out _);
        incrementButton.onClick.AddListener(() => { store.ChangePortionLimit(selectedRecipe, 1); Refresh(); });

        status = AddLabel(rect, "Status", font, 15, 0, 1, 14, -14, 205, 23);
        var traffic = AddLabel(rect, "RushHours", font, 14, 0, 1, 14, -14, 226, 20);
        traffic.text = StoreTraffic.RushHours;

        intakeButton = AddButton(rect, font, "OrderIntake", 0, 1, 12, -12, 254, "", out intakeLabel);
        intakeButton.onClick.AddListener(() => { store.ToggleOrderIntake(); Refresh(); });
    }

    internal void ShowRecipe(CookingRecipe recipe)
    {
        selectedRecipe = recipe;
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
        bool editable = !store.IsStoreOpen;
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
            : store.DailyMenuConfirmed ? "확정 완료 · 영업 시간이 되면 개점합니다."
            : confirmationIssue ?? "메뉴를 확정하면 영업 시간에 개점합니다.";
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
