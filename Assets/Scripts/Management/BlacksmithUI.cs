using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[Serializable]
public sealed class BlacksmithMaterial
{
    public Item item;
    [Min(1)] public int count = 1;
}

[Serializable]
public sealed class BlacksmithRecipe
{
    public Item equipment;
    public Item material;
    [Min(1)] public int materialCount;
    [Min(1)] public int price;
    public BlacksmithMaterial[] additionalMaterials = Array.Empty<BlacksmithMaterial>();

    // 같은 재료가 여러 칸에 지정되어도 총합을 검사하고 차감합니다.
    public bool TryGetMaterials(out Dictionary<Item, int> costs)
    {
        costs = new Dictionary<Item, int>();
        if (!AddCost(costs, material, materialCount)) return false;
        if (additionalMaterials != null)
            foreach (var entry in additionalMaterials)
                if (entry == null || !AddCost(costs, entry.item, entry.count)) return false;
        return true;
    }

    private static bool AddCost(Dictionary<Item, int> costs, Item item, int count)
    {
        if (item == null || item.itemType != ItemType.Ingredient || count <= 0) return false;
        costs.TryGetValue(item, out int current);
        if ((long)current + count > int.MaxValue) return false;
        costs[item] = current + count;
        return true;
    }
}

[DisallowMultipleComponent]
public sealed class BlacksmithUI : MonoBehaviour
{
    [SerializeField] private BlacksmithRecipe[] recipes = Array.Empty<BlacksmithRecipe>();

    [Tooltip("이 대장간에서 제작 가능한 최고 등급입니다. 상위 제작법은 숨기고 제작도 차단합니다.")]
    [SerializeField] private EquipmentRarity maxCraftableRarity = EquipmentRarity.Legendary;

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
    private int disciplineFilter;
    private int rarityFilter = -1;
    private RectTransform listContent;
    private Text rarityCaption;
    private bool hasVisibleRecipe = true;

    public bool IsOpen => canvasRoot != null && canvasRoot.activeSelf;
    private bool UsesBossProgression => gameObject.scene.path == TavernUiTheme.MainScenePath;
    private DiscoveryJournal Discovery => GameSaveManager.Instance?.Discoveries;

    private EquipmentRarity CraftableRarity
    {
        get
        {
            if (!UsesBossProgression || Discovery == null || Discovery.RegionalBossCount == 0)
                return maxCraftableRarity;
            return Discovery.RegionalBossCount == 3 && DailyReportManager.Instance?.RankIndex >= 3
                ? EquipmentRarity.Legendary : EquipmentRarity.Epic;
        }
    }

    private bool UsesEpicReward(BlacksmithRecipe recipe) => UsesBossProgression &&
        recipe.equipment.equipmentRarity == EquipmentRarity.Epic && Discovery?.EpicCraftRewards > 0;

    public void Open(Font dialogueFont)
    {
        if (IsOpen || !isActiveAndEnabled || recipes.Length == 0) return;
        inventory = FindAnyObjectByType<InventoryManager>();
        money = MoneyManager.Instance;
        if (inventory == null || money == null || !pause.TryAcquire()) return;

        if (canvasRoot == null) Build(dialogueFont);
        selected = 0;
        disciplineFilter = 0;
        rarityFilter = -1;
        ApplyFilter();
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

    private int CountMaterial(Item material)
    {
        long total = 0;
        foreach (var slot in inventory.items)
            if (slot != null && slot.item == material && slot.count > 0) total += slot.count;
        return (int)Math.Min(total, int.MaxValue);
    }

    private bool TryPlan(BlacksmithRecipe recipe, out List<InventorySlot> result, out string message)
    {
        result = null;
        if (recipe?.equipment == null || recipe.equipment.itemType != ItemType.Equipment ||
            recipe.price <= 0 || !recipe.TryGetMaterials(out var costs))
        {
            message = "제작 정보가 올바르지 않습니다.";
            return false;
        }
        if (recipe.equipment.equipmentRarity > CraftableRarity)
        { message = "이 지역에서는 제작할 수 없는 등급입니다."; return false; }
        bool epicReward = UsesEpicReward(recipe);
        if (epicReward) costs.Clear();
        foreach (var cost in costs)
            if (CountMaterial(cost.Key) < cost.Value)
            { message = cost.Key.itemName + " 재료가 부족합니다."; return false; }
        if (!epicReward && !money.CanAfford(recipe.price)) { message = "제작비가 부족합니다."; return false; }

        var planned = new List<InventorySlot>(inventory.items.Count);
        var remaining = new Dictionary<Item, int>(costs);
        foreach (var slot in inventory.items)
        {
            if (slot?.item == null || slot.count <= 0) continue;
            int count = slot.count;
            if (remaining.TryGetValue(slot.item, out int needed))
            {
                int used = Mathf.Min(count, needed);
                count -= used;
                remaining[slot.item] = needed - used;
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
        if (!TryPlan(recipe, out var result, out string message))
        {
            Refresh(message);
            return;
        }

        crafting = true;
        try
        {
            var original = inventory.items;
            inventory.items = result;
            bool epicReward = UsesEpicReward(recipe);
            bool paid = epicReward ? Discovery.TryUseEpicCraftReward() : money.TrySpendMoney(recipe.price);
            if (!paid)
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
        equipmentIcon.enabled = materialIcon.enabled = hasVisibleRecipe;
        if (!hasVisibleRecipe)
        {
            title.text = "해당 장비 없음";
            title.color = TavernUiTheme.Ink;
            effects.text = requirements.text = string.Empty;
            status.text = "다른 분류나 등급을 선택해 주세요.";
            forgeButton.interactable = false;
            return;
        }
        var recipe = recipes[selected];
        var ready = TryPlan(recipe, out _, out var reason);
        wallet.text = $"소지금 {money.CurrentMoney:N0}원";
        title.text = recipe.equipment.itemName;
        title.color = EquipmentRarityStyle.NameColor(recipe.equipment);
        effects.text = EquipmentPresentation.Describe(recipe.equipment);
        equipmentIcon.sprite = recipe.equipment.icon;
        materialIcon.sprite = recipe.material.icon;
        var lines = new List<string>();
        if (UsesEpicReward(recipe))
        {
            lines.Add("첫 격파 보상 · 무료 제작");
            lines.Add($"남은 보상 {Discovery.EpicCraftRewards}회");
        }
        else
        {
            if (recipe.TryGetMaterials(out var costs))
                foreach (var cost in costs)
                    lines.Add($"{cost.Key.itemName}  {CountMaterial(cost.Key):N0} / {cost.Value}개");
            lines.Add($"제작비 {recipe.price:N0}원");
        }
        requirements.text = string.Join("\n", lines);
        forgeButton.interactable = ready;
        status.text = message ?? (ready ? "선택한 장비를 제작할 수 있습니다." : reason);
        if (UsesBossProgression)
        {
            int cleared = Discovery?.RegionalBossCount ?? 0;
            int rewards = Discovery?.EpicCraftRewards ?? 0;
            status.text += $"\n지역 보스 {cleared}/3 · 영웅 무료 제작 {rewards}회 · 전설: 보스 3종 + 명물 식당";
        }
        for (int i = 0; i < cards.Count; i++)
            cards[i].color = i == selected ? Color.white : new Color32(212, 180, 143, 255);
    }

    private void Build(Font dialogueFont)
    {
        font = GameFonts.Resolve(dialogueFont);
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
        string[] categories = { "전체", "사냥", "채집", "요리" };
        for (int i = 0; i < categories.Length; i++)
        {
            int filter = i;
            MakeButton(window, "Category" + i, categories[i], 30 + i * 83, 82, 79, 32, () =>
            { disciplineFilter = filter; ApplyFilter(); Refresh(); });
        }
        var rarityButton = MakeButton(window, "RarityFilter", "등급: 전체 →", 367, 82, 188, 32, () =>
        { rarityFilter = (rarityFilter + 2) % ((int)CraftableRarity + 2) - 1; ApplyFilter(); Refresh(); });
        rarityCaption = rarityButton.GetComponentInChildren<Text>();

        var list = Box(window, "EquipmentList", 30, 123, 525, 413);
        TavernUiTheme.SkinSolidInset(list, TavernUiTheme.PanelPaper);
        var viewport = Box(list.transform, "Viewport", 6, 6, 513, 401);
        viewport.color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Box(viewport.transform, "Content", 0, 0, 513,
            Mathf.Max(401, Mathf.CeilToInt(recipes.Length / 3f) * 101));
        content.color = Color.clear;
        listContent = content.rectTransform;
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
            name.color = EquipmentRarityStyle.NameColor(gear);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = 17;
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
        requirements.resizeTextForBestFit = true;
        requirements.resizeTextMinSize = 12;
        requirements.resizeTextMaxSize = 17;
        forgeButton = MakeButton(detail.transform, "Forge", "장비 1개 제작", 14, 383, 379, 47, Craft);
        status = Label(window, "Status", "", 34, 548, 940, 47, 18, TavernUiTheme.Ink);
    }

    private void ApplyFilter()
    {
        int visible = 0;
        int first = -1;
        bool selectedVisible = false;
        for (int i = 0; i < cards.Count; i++)
        {
            var gear = recipes[i].equipment;
            bool show = gear.equipmentRarity <= CraftableRarity && (disciplineFilter == 0 || (int)gear.equipmentDiscipline == disciplineFilter) &&
                (rarityFilter < 0 || (int)gear.equipmentRarity == rarityFilter);
            cards[i].gameObject.SetActive(show);
            if (!show) continue;
            if (first < 0) first = i;
            selectedVisible |= selected == i;
            cards[i].rectTransform.anchoredPosition = new Vector2(3 + visible % 3 * 170, -3 - visible / 3 * 101);
            visible++;
        }
        if (!selectedVisible && first >= 0) selected = first;
        hasVisibleRecipe = first >= 0;
        if (listContent != null)
        {
            listContent.sizeDelta = new Vector2(513, Mathf.Max(401, Mathf.CeilToInt(visible / 3f) * 101));
            listContent.anchoredPosition = Vector2.zero;
        }
        if (rarityCaption != null) rarityCaption.text = "등급: " + (rarityFilter < 0 ? "전체" : EquipmentRarityStyle.Name((EquipmentRarity)rarityFilter)) + " →";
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
