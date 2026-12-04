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
    private bool enhancementMode;
    private bool knifePouchMode;
    private KnifePouchUpgradeCatalog knifePouchCatalog;
    private readonly List<Button> filterButtons = new List<Button>();
    private Text pouchHint;
    private readonly List<EnhancementTarget> enhancementTargets = new List<EnhancementTarget>();
    private sealed class EnhancementTarget
    {
        public Item item;
        public InventorySlot stack; // null이면 현재 착용 중인 장비
        public BlacksmithRecipe recipe;
    }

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
        enhancementMode = false;
        knifePouchMode = false;
        UpdateModeControls();
        RebuildCards();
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
                    dishGrade = slot.dishGrade, priceAdjustment = slot.priceAdjustment, displayPosition = slot.displayPosition });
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
        if (knifePouchMode) { ExpandKnifePouch(); return; }
        if (enhancementMode) { Enhance(); return; }
        if (!hasVisibleRecipe) return;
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
        wallet.text = $"소지금 {money.CurrentMoney:N0}원";
        if (knifePouchMode) { RefreshKnifePouch(message); return; }
        if (enhancementMode) { RefreshEnhancement(message); return; }
        forgeButton.GetComponentInChildren<Text>().text = "장비 1개 제작";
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
        SetEffects(EquipmentComparison.WithEquipped(recipe.equipment) + "\n\n" + EquipmentPresentation.Describe(recipe.equipment));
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
        Label(header.transform, "Title", "대장간 · 제작 / 강화 / 개조", 18, 0, 510, 58, 28, TavernUiTheme.Cream);
        wallet = Label(header.transform, "Wallet", "", 530, 0, 316, 58, 18, TavernUiTheme.Gold);
        wallet.alignment = TextAnchor.MiddleRight;
        MakeButton(header.transform, "Close", "닫기 [Esc]", 860, 10, 102, 38, Close);
        MakeButton(window, "CraftTab", "장비 제작", 30, 82, 169, 32, () => SwitchMode(false));
        MakeButton(window, "EnhanceTab", "장비 강화", 208, 82, 169, 32, () => SwitchMode(true));
        MakeButton(window, "KnifePouchTab", "투척 장비", 386, 82, 169, 32, SwitchKnifePouch);
        pouchHint = Label(window, "PouchHint", "칼집 확장 · 영구 적용 / 사망해도 유지", 34, 123, 517, 32, 17, TavernUiTheme.Ink);
        pouchHint.gameObject.SetActive(false);
        string[] categories = { "전체", "사냥", "채집", "요리" };
        for (int i = 0; i < categories.Length; i++)
        {
            int filter = i;
            filterButtons.Add(MakeButton(window, "Category" + i, categories[i], 30 + i * 83, 123, 79, 32, () =>
            { disciplineFilter = filter; ApplyFilter(); Refresh(); }));
        }
        var rarityButton = MakeButton(window, "RarityFilter", "등급: 전체 →", 367, 123, 188, 32, () =>
        { rarityFilter = (rarityFilter + 2) % ((int)maxCraftableRarity + 2) - 1; ApplyFilter(); Refresh(); });
        rarityCaption = rarityButton.GetComponentInChildren<Text>();
        filterButtons.Add(rarityButton);

        var list = Box(window, "EquipmentList", 30, 164, 525, 372);
        TavernUiTheme.SkinSolidInset(list, TavernUiTheme.PanelPaper);
        var viewport = Box(list.transform, "Viewport", 6, 6, 513, 360);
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

        var detail = Box(window, "RecipeDetails", 571, 90, 407, 446);
        TavernUiTheme.SkinSolidInset(detail, TavernUiTheme.PanelPaper);
        equipmentIcon = Icon(detail.transform, null, 18, 14, 64);
        title = Label(detail.transform, "EquipmentTitle", "", 96, 16, 294, 60, 24, TavernUiTheme.Ink);
        var effectsViewport = Box(detail.transform, "EffectsViewport", 20, 91, 367, 145);
        effectsViewport.color = Color.clear;
        effectsViewport.gameObject.AddComponent<RectMask2D>();
        effects = Label(effectsViewport.transform, "EquipmentEffects", "", 0, 0, 353, 145, 17, TavernUiTheme.Ink);
        effects.alignment = TextAnchor.UpperLeft;
        effects.supportRichText = true;
        effects.verticalOverflow = VerticalWrapMode.Overflow;
        var effectsScroll = effectsViewport.gameObject.AddComponent<ScrollRect>();
        effectsScroll.viewport = effectsViewport.rectTransform;
        effectsScroll.content = effects.rectTransform;
        effectsScroll.horizontal = false;
        effectsScroll.movementType = ScrollRect.MovementType.Clamped;
        effectsScroll.scrollSensitivity = 28;
        Label(detail.transform, "ScrollHint", "능력치 상세: 마우스 휠로 스크롤", 20, 72, 367, 18, 12, TavernUiTheme.Ink);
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

    private void SetEffects(string value)
    {
        effects.text = value;
        effects.rectTransform.sizeDelta = new Vector2(353, Mathf.Max(145, effects.preferredHeight + 8));
        effects.rectTransform.anchoredPosition = Vector2.zero;
    }

    private void SwitchMode(bool enhance)
    {
        knifePouchMode = false;
        enhancementMode = enhance;
        UpdateModeControls();
        selected = 0;
        RebuildCards();
        ApplyFilter();
        Refresh();
    }

    private void RebuildCards()
    {
        foreach (var card in cards)
            if (card != null) { card.gameObject.SetActive(false); Destroy(card.gameObject); }
        cards.Clear();
        enhancementTargets.Clear();
        if (knifePouchMode) { BuildKnifePouchCards(); return; }
        if (enhancementMode)
        {
            if (EquipmentManager.Instance != null)
                foreach (var slot in EquipmentPresentation.DisplaySlots)
                    AddTarget(EquipmentManager.Instance.GetEquipped(slot), null);
            foreach (var stack in inventory.items)
                if (stack != null && stack.count > 0) AddTarget(stack.item, stack);
        }
        int count = enhancementMode ? enhancementTargets.Count : recipes.Length;
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var gear = enhancementMode ? enhancementTargets[i].item : recipes[i].equipment;
            var card = MakeButton(listContent, "Equipment" + i, "", 3 + i % 3 * 170, 3 + i / 3 * 101, 164, 94,
                () => { selected = index; Refresh(); });
            card.transition = Selectable.Transition.None;
            cards.Add(card.image);
            if (gear == null) continue;
            Icon(card.transform, gear.icon, 58, 7, 48);
            if (enhancementMode)
                Label(card.transform, "Location", enhancementTargets[i].stack == null ? "착용 중" : "소지품", 5, 4, 62, 20, 12, TavernUiTheme.Ink);
            var name = Label(card.transform, "EquipmentName", gear.itemName, 6, 59, 152, 29, 17, TavernUiTheme.Ink);
            name.color = EquipmentRarityStyle.NameColor(gear);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 12;
            name.resizeTextMaxSize = 17;
            name.alignment = TextAnchor.MiddleCenter;
        }
    }

    private void AddTarget(Item item, InventorySlot stack)
    {
        if (item == null || item.itemType != ItemType.Equipment) return;
        var recipe = Array.Find(recipes, r => r != null && r.equipment == EquipmentEnhancement.BaseItem(item));
        enhancementTargets.Add(new EnhancementTarget { item = item, stack = stack, recipe = recipe });
    }

    private bool PlanEnhancement(EnhancementTarget target, out int price, out Dictionary<Item, int> costs,
        out List<InventorySlot> result, out string reason)
    {
        price = 0; costs = null; result = null;
        if (target == null || target.item == null || target.item.equipmentRarity > maxCraftableRarity)
        { reason = "이 지역에서는 강화할 수 없는 장비입니다."; return false; }
        if (target.stack == null && (EquipmentManager.Instance == null ||
            EquipmentManager.Instance.GetEquipped(target.item.equipmentSlot) != target.item))
        { reason = "착용 장비가 변경되었습니다. 목록을 다시 열어 주세요."; return false; }
        if (!EquipmentEnhancement.TryGetCost(target.item, target.recipe, out price, out costs, out reason)) return false;
        if (!money.CanAfford(price)) { reason = "강화비가 부족합니다."; return false; }
        return EquipmentEnhancement.TryPlan(inventory.items, inventory.MaxSlotCount, target.item, target.stack,
            costs, out result, out reason);
    }

    private void RefreshEnhancement(string message)
    {
        forgeButton.GetComponentInChildren<Text>().text = "선택 장비 1개 강화";
        equipmentIcon.enabled = hasVisibleRecipe;
        materialIcon.enabled = false;
        if (!hasVisibleRecipe)
        {
            title.text = "강화할 장비 없음";
            title.color = TavernUiTheme.Ink;
            SetEffects("소지품 또는 착용 중인 장비를 강화합니다.\n상자나 손에 든 장비는 소지품에 넣어 주세요.");
            requirements.text = string.Empty;
            status.text = "장비를 준비하거나 다른 분류를 선택해 주세요.";
            forgeButton.interactable = false;
            return;
        }
        var target = enhancementTargets[selected];
        int level = EquipmentEnhancement.Level(target.item);
        bool ready = PlanEnhancement(target, out int price, out var costs, out _, out var reason);
        title.text = target.item.itemName;
        title.color = EquipmentRarityStyle.NameColor(target.item);
        equipmentIcon.sprite = target.item.icon;
        SetEffects(level < EquipmentEnhancement.MaxLevel
            ? $"강화 +{level} → +{level + 1} · 장비 효과 비교\n" +
              EquipmentComparison.Describe(target.item, EquipmentEnhancement.Get(target.item, level + 1)) +
              "\n\n원래 장비 효과의 10%씩 증가합니다.\n최종 능력치의 상한은 유지됩니다."
            : "최대 강화 +3\n" + EquipmentPresentation.DescribeEffects(target.item));
        var lines = new List<string>();
        if (costs != null)
        {
            foreach (var cost in costs) lines.Add($"{cost.Key.itemName}  {CountMaterial(cost.Key):N0} / {cost.Value}개");
            lines.Add($"강화비 {price:N0}원 · 성공률 100%");
        }
        else lines.Add(reason);
        requirements.text = string.Join("\n", lines);
        forgeButton.interactable = ready;
        status.text = message ?? (ready ? "선택한 1개만 강화합니다. 실패·파괴는 없으며 등급은 유지됩니다." : reason);
        for (int i = 0; i < cards.Count; i++) cards[i].color = i == selected ? Color.white : new Color32(212, 180, 143, 255);
    }

    private void Enhance()
    {
        if (!hasVisibleRecipe || selected < 0 || selected >= enhancementTargets.Count) return;
        var target = enhancementTargets[selected];
        if (!PlanEnhancement(target, out int price, out _, out var result, out var reason))
        { Refresh(reason); return; }
        crafting = true;
        try
        {
            var upgraded = EquipmentEnhancement.Get(target.item, EquipmentEnhancement.Level(target.item) + 1);
            var original = inventory.items;
            inventory.items = result;
            if (!money.TrySpendMoney(price))
            { inventory.items = original; Refresh("강화비가 부족합니다."); return; }
            if (target.stack == null && !EquipmentManager.Instance.ReplaceForEnhancement(target.item, upgraded))
            {
                inventory.items = original;
                money.AddMoney(price);
                Refresh("착용 장비가 변경되어 강화를 취소했습니다.");
                return;
            }
            inventory.CancelCursorSelection();
            inventory.NotifyItemsChanged();
            RebuildCards();
            int next = enhancementTargets.FindIndex(t => t.item == upgraded && (t.stack == null) == (target.stack == null));
            if (next >= 0) selected = next;
            ApplyFilter();
            Refresh(upgraded.itemName + " 강화 완료! 저장 시 강화 단계도 함께 보관됩니다.");
        }
        finally { crafting = false; }
    }

    private void UpdateModeControls()
    {
        foreach (var button in filterButtons) button.gameObject.SetActive(!knifePouchMode);
        if (pouchHint != null) pouchHint.gameObject.SetActive(knifePouchMode);
    }

    private void SwitchKnifePouch()
    {
        knifePouchMode = true;
        enhancementMode = false;
        selected = Mathf.Min(Manager.Instance?.Stats?.KnifePouchLevel ?? 0, KnifePouchUpgradeCatalog.MaxLevel - 1);
        UpdateModeControls();
        RebuildCards(); ApplyFilter(); Refresh();
    }

    private void BuildKnifePouchCards()
    {
        knifePouchCatalog = KnifePouchUpgradeCatalog.Load();
        if (knifePouchCatalog == null) return;
        var stats = Manager.Instance?.Stats;
        int baseCount = stats != null ? stats.BaseKnifeCount : 1;
        int current = stats?.KnifePouchLevel ?? 0;
        for (int i = 0; i < KnifePouchUpgradeCatalog.MaxLevel; i++)
        {
            int index = i;
            var upgrade = knifePouchCatalog.Get(i + 1);
            if (upgrade == null) break;
            var button = MakeButton(listContent, "PouchUpgrade" + (i + 1), "", 3, 3 + i * 125, 507, 115,
                () => { selected = index; Refresh(); });
            cards.Add(button.image);
            button.transition = Selectable.Transition.None;
            Label(button.transform, "Title", upgrade.title + (current > i ? " · 구매 완료" : ""), 16, 8, 475, 32, 23, TavernUiTheme.Ink);
            Label(button.transform, "Capacity", $"칼 보유 한도 {baseCount + i}개 → {baseCount + i + 1}개 · {upgrade.price:N0}원", 16, 43, 475, 28, 18, TavernUiTheme.Ink);
            string requirement = upgrade.requiredLocation != null ? upgrade.requiredLocation.DisplayName + " 탐험 필요" : "첫 동굴 보스 재료로 개조";
            Label(button.transform, "Unlock", requirement, 16, 76, 475, 25, 16, TavernUiTheme.Ink);
        }
    }

    private bool PlanKnifePouch(out List<InventorySlot> result, out string reason)
    {
        result = null;
        if (knifePouchCatalog == null) { reason = "칼집 개조 목록이 없습니다."; return false; }
        return knifePouchCatalog.TryPlan(selected + 1, Manager.Instance?.Stats, GameSaveManager.Instance?.Discoveries,
            money.CurrentMoney, inventory.items, out result, out reason);
    }

    private void RefreshKnifePouch(string message)
    {
        var upgrade = knifePouchCatalog != null ? knifePouchCatalog.Get(selected + 1) : null;
        equipmentIcon.enabled = materialIcon.enabled = false;
        forgeButton.GetComponentInChildren<Text>().text = "칼집 영구 확장";
        title.color = TavernUiTheme.Ink;
        if (upgrade == null)
        {
            title.text = "개조 정보 없음"; SetEffects(""); requirements.text = "";
            forgeButton.interactable = false; status.text = "칼집 개조 목록을 확인해 주세요."; return;
        }
        var stats = Manager.Instance?.Stats;
        int baseCount = stats != null ? stats.BaseKnifeCount : 1;
        bool ready = PlanKnifePouch(out _, out var reason);
        title.text = upgrade.title;
        SetEffects($"현재 최대 보유: {stats?.MaxKnifeCount ?? baseCount}개\n" +
            $"이 단계의 개조: {baseCount + selected}개 → {baseCount + selected + 1}개\n\n" +
            upgrade.description + "\n\n사망해도 유지되는 영구 개조입니다.\n구매하면 늘어난 칼 1개를 보충합니다.\n벽에 꽂아 두는 순간이동 지점은 기존처럼 1곳입니다.");
        var lines = new List<string>();
        if (upgrade.TryGetCosts(out var costs))
        {
            foreach (var cost in costs) lines.Add($"{cost.Key.itemName}  {CountMaterial(cost.Key):N0} / {cost.Value}개");
            materialIcon.sprite = upgrade.materials[0].item.icon;
            materialIcon.enabled = materialIcon.sprite != null;
            equipmentIcon.sprite = upgrade.materials[upgrade.materials.Length - 1].item.icon;
            equipmentIcon.enabled = equipmentIcon.sprite != null;
        }
        lines.Add($"개조 비용 {upgrade.price:N0}원");
        requirements.text = string.Join("\n", lines);
        forgeButton.interactable = ready;
        status.text = message ?? (ready ? "재료와 돈을 사용해 칼집을 영구 확장합니다." : reason);
        for (int i = 0; i < cards.Count; i++) cards[i].color = i == selected ? Color.white : new Color32(212, 180, 143, 255);
    }

    private void ExpandKnifePouch()
    {
        if (!PlanKnifePouch(out var result, out var reason)) { Refresh(reason); return; }
        crafting = true;
        try
        {
            var manager = Manager.Instance;
            var stats = manager.Stats;
            int oldLevel = stats.KnifePouchLevel;
            int remainingKnives = manager.knifeNum;
            int price = knifePouchCatalog.Get(selected + 1).price;
            var original = inventory.items;
            inventory.items = result;
            if (!money.TrySpendMoney(price))
            { inventory.items = original; Refresh("개조 비용이 부족합니다."); return; }
            if (!stats.TryExpandKnifePouch(oldLevel))
            {
                inventory.items = original; money.AddMoney(price);
                Refresh("칼집 상태가 변경되어 개조를 취소했습니다."); return;
            }
            // 이미 던져 둔 칼은 그대로 두고 늘어난 한 칸만 지급합니다.
            manager.knifeNum = Mathf.Clamp(remainingKnives + 1, 0, manager.MaxKnifeCount);
            inventory.CancelCursorSelection(); inventory.NotifyItemsChanged();
            RebuildCards(); ApplyFilter();
            Refresh($"칼집 확장 완료! 최대 {manager.MaxKnifeCount}개 · 사망해도 유지됩니다.");
        }
        finally { crafting = false; }
    }

    private void ApplyFilter()
    {
        if (knifePouchMode)
        {
            hasVisibleRecipe = knifePouchCatalog != null && knifePouchCatalog.Get(selected + 1) != null;
            listContent.sizeDelta = new Vector2(513, 360);
            listContent.anchoredPosition = Vector2.zero;
            return;
        }
        int visible = 0;
        int first = -1;
        bool selectedVisible = false;
        for (int i = 0; i < cards.Count; i++)
        {
            var gear = enhancementMode ? enhancementTargets[i].item : recipes[i].equipment;
            bool show = gear != null && gear.equipmentRarity <= maxCraftableRarity && (disciplineFilter == 0 || (int)gear.equipmentDiscipline == disciplineFilter) &&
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
            listContent.sizeDelta = new Vector2(513, Mathf.Max(360, Mathf.CeilToInt(visible / 3f) * 101));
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
