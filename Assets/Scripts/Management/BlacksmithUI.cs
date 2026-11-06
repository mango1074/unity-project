using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[Serializable]
public sealed class BlacksmithRecipe
{
    public Item equipment;
    public Item material;
    [Min(1)] public int materialCount;
    [Min(1)] public int price;
}

[DisallowMultipleComponent]
public sealed class BlacksmithUI : MonoBehaviour
{
    [SerializeField] private BlacksmithRecipe[] recipes = Array.Empty<BlacksmithRecipe>();

    private readonly NpcServicePause pause = new NpcServicePause();
    private readonly List<Image> cards = new List<Image>();
    private InventoryManager inventory;
    private MoneyManager money;
    private GameObject canvasRoot;
    private RectTransform window;
    private Text wallet, title, effects, requirements, status;
    private Image equipmentIcon, materialIcon;
    private Button forgeButton;
    private Font font;
    private int selected;
    private bool crafting;

    public bool IsOpen => canvasRoot != null && canvasRoot.activeSelf;

    public void Open(Font dialogueFont)
    {
        if (IsOpen || !isActiveAndEnabled || recipes.Length == 0) return;
        inventory = FindAnyObjectByType<InventoryManager>();
        money = MoneyManager.Instance;
        if (inventory == null || money == null || !pause.TryAcquire()) return;

        if (canvasRoot == null) Build(dialogueFont);
        selected = 0;
        status.text = string.Empty;
        canvasRoot.SetActive(true);
        Refresh();
        Fit();
    }

    public void Close()
    {
        if (canvasRoot != null) canvasRoot.SetActive(false);
        pause.Release();
    }

    private void OnDisable() => Close();

    private void Update()
    {
        if (!IsOpen) return;
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Close();
    }

    private void LateUpdate()
    {
        if (!IsOpen) return;
        pause.Maintain();
        Fit();
    }

    private void Fit()
    {
        var canvas = (RectTransform)canvasRoot.transform;
        float scale = Mathf.Min(1f, (canvas.rect.width - 48) / 1008f, (canvas.rect.height - 48) / 620f);
        window.localScale = Vector3.one * Mathf.Max(0.1f, scale);
    }

    private InventorySlot FindDish()
    {
        InventorySlot best = null;
        foreach (var slot in inventory.items)
        {
            if (slot?.item == null || slot.count < 1 || slot.item.itemType != ItemType.Dish ||
                slot.dishGrade < DishGrade.High || slot.dishGrade > DishGrade.Best) continue;
            if (best == null || slot.dishGrade < best.dishGrade ||
                (slot.dishGrade == best.dishGrade &&
                 DishGradeUtility.CalculatePrice(slot.item, slot.dishGrade, slot.priceAdjustment) <
                 DishGradeUtility.CalculatePrice(best.item, best.dishGrade, best.priceAdjustment)))
                best = slot;
        }
        return best;
    }

    private int CountMaterial(Item material)
    {
        long total = 0;
        foreach (var slot in inventory.items)
            if (slot != null && slot.item == material && slot.count > 0) total += slot.count;
        return (int)Math.Min(total, int.MaxValue);
    }

    private bool TryPlan(BlacksmithRecipe recipe, InventorySlot dish, out List<InventorySlot> result, out string message)
    {
        result = null;
        if (recipe?.equipment == null || recipe.equipment.itemType != ItemType.Equipment ||
            recipe.material == null || recipe.material.itemType != ItemType.Ingredient ||
            recipe.materialCount <= 0 || recipe.price <= 0)
        {
            message = "제작 정보가 올바르지 않습니다.";
            return false;
        }
        if (dish == null) { message = "상급 또는 최상급 요리가 필요합니다."; return false; }
        if (CountMaterial(recipe.material) < recipe.materialCount) { message = "몬스터 재료가 부족합니다."; return false; }
        if (!money.CanAfford(recipe.price)) { message = "제작비가 부족합니다."; return false; }

        var planned = new List<InventorySlot>(inventory.items.Count);
        int remaining = recipe.materialCount;
        foreach (var slot in inventory.items)
        {
            if (slot?.item == null || slot.count <= 0) continue;
            int count = slot.count;
            if (ReferenceEquals(slot, dish)) count--;
            if (slot.item == recipe.material)
            {
                int used = Mathf.Min(count, remaining);
                count -= used;
                remaining -= used;
            }
            if (count > 0)
                planned.Add(new InventorySlot { item = slot.item, count = count,
                    dishGrade = slot.dishGrade, priceAdjustment = slot.priceAdjustment });
        }
        if (!ItemStackTransfer.CanAdd(planned, inventory.MaxSlotCount, recipe.equipment, DishGrade.None, 0, 1, out message))
            return false;

        ItemStackTransfer.AddChecked(planned, recipe.equipment, DishGrade.None, 0, 1);
        result = planned;
        return true;
    }

    private void Craft()
    {
        if (!IsOpen || crafting) return;
        var recipe = recipes[selected];
        var dish = FindDish();
        if (!TryPlan(recipe, dish, out var result, out string message))
        {
            Refresh(message);
            return;
        }

        crafting = true;
        try
        {
            var original = inventory.items;
            inventory.items = result;
            if (!money.TrySpendMoney(recipe.price))
            {
                inventory.items = original;
                Refresh("제작비가 부족합니다.");
                return;
            }
            GameSaveManager.Instance?.Discoveries.Discover(recipe.equipment);
            inventory.NotifyItemsChanged();
            Refresh($"{recipe.equipment.itemName} 제작 완료. 소지품에 넣었습니다.");
        }
        finally { crafting = false; }
    }

    private void Refresh(string message = null)
    {
        var recipe = recipes[selected];
        var dish = FindDish();
        var ready = TryPlan(recipe, dish, out _, out var reason);
        wallet.text = $"소지금 {money.CurrentMoney:N0}원";
        title.text = recipe.equipment.itemName;
        effects.text = EquipmentPresentation.Describe(recipe.equipment);
        equipmentIcon.sprite = recipe.equipment.icon;
        materialIcon.sprite = recipe.material.icon;
        requirements.text =
            $"{recipe.material.itemName}  {CountMaterial(recipe.material):N0} / {recipe.materialCount}개\n" +
            (dish == null ? "상급 이상 요리 1접시 필요\n" :
                $"요리 1접시  ·  {dish.item.itemName} ({DishGradeUtility.GetName(dish.dishGrade)})\n") +
            $"제작비 {recipe.price:N0}원";
        forgeButton.interactable = ready;
        status.text = message ?? (ready ? "표시된 요리와 재료, 제작비를 사용합니다." : reason);
        for (int i = 0; i < cards.Count; i++)
            cards[i].color = i == selected ? Color.white : new Color32(212, 180, 143, 255);
    }

    private void Build(Font dialogueFont)
    {
        font = dialogueFont != null ? dialogueFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvasRoot = new GameObject("BlacksmithCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        TavernUiTheme.ConfigureCanvas(canvasRoot.GetComponent<CanvasScaler>());

        var shade = Box(canvasRoot.transform, "Shade", 0, 0, 0, 0);
        shade.rectTransform.anchorMin = Vector2.zero;
        shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        TavernUiTheme.SkinJournalBackdrop(shade);
        var frame = Box(shade.transform, "BlacksmithWindow", 0, 0, 1008, 620);
        window = frame.rectTransform;
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        TavernUiTheme.SkinDark(frame);
        var paper = Box(window, "Paper", 14, 14, 980, 592);
        TavernUiTheme.SkinLedgerPaper(paper);
        var header = Box(window, "Header", 14, 14, 980, 58);
        TavernUiTheme.SkinDark(header);
        Label(header.transform, "Title", "대장간 · 장비 제작", 18, 0, 510, 58, 28, TavernUiTheme.Cream);
        wallet = Label(header.transform, "Wallet", "", 530, 0, 316, 58, 18, TavernUiTheme.Gold);
        wallet.alignment = TextAnchor.MiddleRight;
        MakeButton(header.transform, "Close", "닫기 [Esc]", 860, 10, 102, 38, Close);
        Label(window, "ListLabel", "제작할 장비", 34, 82, 510, 32, 22, TavernUiTheme.Ink);

        var list = Box(window, "EquipmentList", 30, 123, 525, 413);
        TavernUiTheme.SkinSolidInset(list, TavernUiTheme.PanelPaper);
        var viewport = Box(list.transform, "Viewport", 6, 6, 513, 401);
        viewport.color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Box(viewport.transform, "Content", 0, 0, 513,
            Mathf.Max(401, Mathf.CeilToInt(recipes.Length / 3f) * 101));
        content.color = Color.clear;
        content.raycastTarget = false;
        var scroll = list.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport.rectTransform;
        scroll.content = content.rectTransform;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36;

        for (int i = 0; i < recipes.Length; i++)
        {
            int index = i;
            var gear = recipes[i].equipment;
            var card = MakeButton(content.transform, "Recipe" + i, "", 3 + i % 3 * 170, 3 + i / 3 * 101, 164, 94, () =>
            {
                selected = index;
                Refresh();
            });
            card.transition = Selectable.Transition.None;
            cards.Add(card.image);
            Icon(card.transform, gear.icon, 58, 7, 48);
            var name = Label(card.transform, "EquipmentName", gear.itemName, 6, 59, 152, 29, 17, TavernUiTheme.Ink);
            name.alignment = TextAnchor.MiddleCenter;
        }

        var detail = Box(window, "RecipeDetails", 571, 90, 407, 446);
        TavernUiTheme.SkinSolidInset(detail, TavernUiTheme.PanelPaper);
        equipmentIcon = Icon(detail.transform, null, 18, 14, 64);
        title = Label(detail.transform, "EquipmentTitle", "", 96, 16, 294, 60, 24, TavernUiTheme.Ink);
        effects = Label(detail.transform, "EquipmentEffects", "", 20, 91, 367, 145, 17, TavernUiTheme.Ink);
        effects.alignment = TextAnchor.UpperLeft;
        var ingredients = Box(detail.transform, "Ingredients", 14, 242, 379, 127);
        TavernUiTheme.SkinSolidInset(ingredients, TavernUiTheme.SlotPaper);
        materialIcon = Icon(ingredients.transform, null, 12, 13, 40);
        requirements = Label(ingredients.transform, "Requirements", "", 60, 10, 308, 107, 17, TavernUiTheme.Ink);
        forgeButton = MakeButton(detail.transform, "Forge", "장비 1개 제작", 14, 383, 379, 47, Craft);
        status = Label(window, "Status", "", 34, 548, 940, 47, 18, TavernUiTheme.Ink);
    }

    private static Image Box(Transform parent, string name, float x, float y, float width, float height)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return obj.GetComponent<Image>();
    }

    private Text Label(Transform parent, string name, string value, float x, float y, float width, float height, int size, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = obj.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        var text = obj.GetComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        return text;
    }

    private Button MakeButton(Transform parent, string name, string caption, float x, float y, float width, float height, Action action)
    {
        var image = Box(parent, name, x, y, width, height);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        if (caption.Length > 0)
            Label(image.transform, "Label", caption, 3, 0, width - 6, height, 18, TavernUiTheme.Ink).alignment = TextAnchor.MiddleCenter;
        TavernUiTheme.SkinButton(button);
        return button;
    }

    private static Image Icon(Transform parent, Sprite sprite, float x, float y, float size)
    {
        var icon = Box(parent, "Icon", x, y, size, size);
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        return icon;
    }
}
