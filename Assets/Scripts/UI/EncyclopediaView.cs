using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class EncyclopediaView
{
    private enum Category { Dishes, NormalIngredients, MonsterIngredients, Monsters, Equipment, Locations }

    private readonly struct Entry
    {
        public readonly string Name;
        public readonly Sprite Icon;
        public readonly bool Known;
        public readonly Item Equipment;
        public readonly string Description;

        public Entry(string name, Sprite icon, bool known, Item equipment = null, string description = null)
        {
            Name = name;
            Icon = icon;
            Known = known;
            Equipment = equipment;
            Description = description;
        }
    }

    private const int Columns = 6;
    private const int CategoryWidth = 96;
    private const int CellHeight = 86;
    private const int RowGap = 8;
    private readonly RectTransform panel, content;
    private readonly Font font;
    private readonly ScrollRect scroll;
    private readonly GameObject description;
    private readonly Button[] categories = new Button[System.Enum.GetValues(typeof(Category)).Length];
    private readonly Text equipmentTitle, equipmentDetails;
    private readonly Image equipmentIcon;
    private readonly EncyclopediaMonsterCatalog monsterCatalog;
    private readonly EncyclopediaLocation[] locations;
    private Category category;
    private EncyclopediaEntryHover hovered;

    internal RectTransform Window { get; }
    internal bool IsOpen => panel != null && panel.gameObject.activeSelf;

    internal EncyclopediaView(Transform parent, Vector2 size, Font font, System.Action close)
    {
        this.font = font;
        monsterCatalog = Resources.Load<EncyclopediaMonsterCatalog>("TavernUI/Bestiary/MonsterCatalog");
        locations = Resources.LoadAll<EncyclopediaLocation>("TavernUI/Bestiary/Locations");
        System.Array.Sort(locations, (a, b) => string.CompareOrdinal(a.Id, b.Id));
        panel = Rect(parent, "EncyclopediaPanel", 0, 0, 0, 0);
        panel.anchorMin = Vector2.zero;
        panel.anchorMax = Vector2.one;
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        TavernUiTheme.SkinJournalBackdrop(panel.gameObject.AddComponent<Image>());

        Window = Rect(panel, "EncyclopediaWindow", 0, 0, size.x, size.y);
        Window.anchorMin = Window.anchorMax = Window.pivot = new Vector2(0.5f, 0.5f);
        TavernUiTheme.SkinDark(Window.gameObject.AddComponent<Image>());
        var paper = Rect(Window, "LedgerPaper", 14, 14, size.x - 28, size.y - 28);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
        TavernUiTheme.AddCornerHerbs(Window);

        var header = Rect(Window, "Header", 14, 14, size.x - 28, 66);
        TavernUiTheme.SkinDark(header.gameObject.AddComponent<Image>());
        Label(header, "Title", "모험 도감", 18, 0, 420, 66, 30, TavernUiTheme.Cream, TextAnchor.MiddleLeft);
        var closeButton = Button(header, "Close", "닫기", size.x - 126, 15, 83, 36, close);
        closeButton.navigation = new Navigation { mode = Navigation.Mode.None };

        var monsterIcon = monsterCatalog != null && monsterCatalog.Entries.Length > 0
            ? monsterCatalog.Entries[0].icon : Resources.Load<Sprite>("TavernUI/LedgerStats");
        AddCategory(Category.Dishes, "요리", Resources.Load<Sprite>("TavernUI/LedgerFood"));
        AddCategory(Category.NormalIngredients, "일반 재료",
            FindIngredientIcon(false) ?? Resources.Load<Sprite>("TavernUI/Garnish"));
        AddCategory(Category.MonsterIngredients, "몬스터 재료", FindIngredientIcon(true) ?? monsterIcon);
        AddCategory(Category.Monsters, "몬스터", monsterIcon);
        AddCategory(Category.Equipment, "장비", FindEquipmentIcon());
        if (locations.Length > 0)
            AddCategory(Category.Locations, "지역", locations[0].Icon);

        var gridFrame = Rect(Window, "Entries", 135, 97, size.x - 421, size.y - 131);
        TavernUiTheme.SkinSolidInset(gridFrame.gameObject.AddComponent<Image>(), TavernUiTheme.PanelPaper);
        var viewport = Rect(gridFrame, "Viewport", 9, 9, gridFrame.sizeDelta.x - 18, gridFrame.sizeDelta.y - 18);
        viewport.gameObject.AddComponent<RectMask2D>();
        var hitArea = viewport.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;

        content = Rect(viewport, "Content", 0, 0, viewport.sizeDelta.x, 0);
        content.anchorMax = new Vector2(1, 1);
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<GridLayoutGroup>();
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = Columns;
        layout.cellSize = new Vector2((viewport.sizeDelta.x - (Columns - 1) * 8) / Columns, CellHeight);
        layout.spacing = new Vector2(8, RowGap);
        scroll = gridFrame.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;

        var note = Rect(Window, "EmptyDescription", size.x - 269, 97, 246, size.y - 131);
        TavernUiTheme.SkinSolidInset(note.gameObject.AddComponent<Image>(), TavernUiTheme.PanelPaper);
        description = note.gameObject;
        equipmentIcon = Rect(note, "EquipmentIcon", 16, 18, 64, 64).gameObject.AddComponent<Image>();
        equipmentIcon.preserveAspect = true;
        equipmentIcon.raycastTarget = false;
        equipmentTitle = Label(note, "EquipmentTitle", "", 16, 92, 214, 58, 22, TavernUiTheme.Ink, TextAnchor.UpperLeft);
        equipmentTitle.resizeTextForBestFit = true;
        equipmentTitle.resizeTextMinSize = 16;
        equipmentTitle.resizeTextMaxSize = 22;
        equipmentDetails = Label(note, "EquipmentDetails", "", 16, 158, 214, size.y - 310, 17, TavernUiTheme.Ink, TextAnchor.UpperLeft);
        equipmentDetails.horizontalOverflow = HorizontalWrapMode.Wrap;
        description.SetActive(false);
        panel.gameObject.SetActive(false);
    }

    internal void SetVisible(bool visible)
    {
        if (panel == null) return;
        panel.gameObject.SetActive(visible);
        HideDescription();
        if (visible)
        {
            Fit();
            Rebuild();
        }
    }

    internal void Fit()
    {
        if (IsOpen && panel.rect.width > 0 && panel.rect.height > 0)
            JournalMenu.FitPage(Window, panel);
    }

    private void AddCategory(Category value, string name, Sprite sprite)
    {
        var control = Button(Window, value + "Category", name, 23, 97 + (int)value * 83, CategoryWidth, 73, () =>
        {
            category = value;
            Rebuild();
        });
        categories[(int)value] = control;
        var label = control.GetComponentInChildren<Text>();
        label.rectTransform.anchoredPosition = new Vector2(0, -44);
        label.rectTransform.sizeDelta = new Vector2(CategoryWidth, 23);
        var icon = Rect(control.transform, "Icon", (CategoryWidth - 32) / 2, 9, 32, 32).gameObject.AddComponent<Image>();
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
    }

    private void Rebuild()
    {
        HideDescription();
        scroll.StopMovement();
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i);
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            Object.Destroy(child.gameObject);
        }

        for (int i = 0; i < categories.Length; i++)
        {
            var control = categories[i];
            if (control == null) continue;
            var colors = control.colors;
            colors.normalColor = i == (int)category ? Color.white : new Color32(197, 161, 131, 255);
            control.colors = colors;
            control.image.CrossFadeColor(colors.normalColor, 0, true, true);
        }

        var entries = GetEntries();
        int rows = Mathf.CeilToInt(entries.Count / (float)Columns);
        content.sizeDelta = new Vector2(0, rows > 0 ? rows * (CellHeight + RowGap) - RowGap : 0);
        foreach (var entry in entries) AddEntry(entry);

        scroll.verticalNormalizedPosition = 1;
        content.anchoredPosition = Vector2.zero;
    }

    private List<Entry> GetEntries()
    {
        var entries = new List<Entry>();
        var save = GameSaveManager.Instance;
        if (category == Category.Locations)
        {
            foreach (var location in locations)
                entries.Add(new Entry(location.DisplayName, location.Icon,
                    save != null && save.Discoveries.KnowsLocation(location.Id), description: location.Description));
            return entries;
        }

        if (category == Category.Monsters)
        {
            if (monsterCatalog == null) return entries;
            foreach (var entry in monsterCatalog.Entries)
                if (entry.data != null)
                    entries.Add(new Entry(entry.data.EnemyName, entry.icon, save != null && save.Discoveries.Knows(entry.data)));
            return entries;
        }

        if (save == null || save.Catalog == null) return entries;
        var items = new List<Item>();
        var ids = new HashSet<int>();
        foreach (var entry in save.Catalog.Entries)
        {
            var item = entry.item;
            if (item == null || IsRetiredHere(entry.id)) continue;
            bool inCategory = category == Category.Equipment ? item.itemType == ItemType.Equipment
                : category == Category.Dishes ? item.itemType == ItemType.Dish &&
                    (RecipeBookManager.Instance == null || RecipeBookManager.Instance.IsListedDish(item))
                : (item.itemType == ItemType.Ingredient || item.itemType == ItemType.PreparedIngredient) &&
                  IsMonsterIngredient(item) == (category == Category.MonsterIngredients);
            if (inCategory && ids.Add(item.itemId)) items.Add(item);
        }
        items.Sort((a, b) => a.itemId.CompareTo(b.itemId));
        foreach (var item in items)
            entries.Add(new Entry(item.itemName, item.icon, save.Discoveries.Knows(item), item.itemType == ItemType.Equipment ? item : null));
        return entries;
    }

    private Sprite FindEquipmentIcon()
    {
        var catalog = GameSaveManager.Instance != null ? GameSaveManager.Instance.Catalog : null;
        if (catalog != null) foreach (var entry in catalog.Entries)
            if (!IsRetiredHere(entry.id) && entry.item != null && entry.item.itemType == ItemType.Equipment && entry.item.icon != null)
                return entry.item.icon;
        return Resources.Load<Sprite>("TavernUI/LedgerStats");
    }

    private static bool IsRetiredHere(string id) =>
        UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == TavernUiTheme.MainScenePath &&
        id == GameSaveManager.RetiredChefToqueSaveId;

    private bool IsMonsterIngredient(Item item) => monsterCatalog != null && monsterCatalog.IsMonsterIngredient(item);

    private Sprite FindIngredientIcon(bool monster)
    {
        var save = GameSaveManager.Instance;
        if (save == null || save.Catalog == null) return null;
        foreach (var entry in save.Catalog.Entries)
            if (entry.item != null && entry.item.itemType == ItemType.Ingredient && entry.item.icon != null &&
                IsMonsterIngredient(entry.item) == monster)
                return entry.item.icon;
        return null;
    }

    private void AddEntry(Entry entry)
    {
        var cell = Rect(content, "Entry", 0, 0, 0, 0);
        var frame = cell.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(frame, TavernUiTheme.SlotPaper);
        frame.raycastTarget = entry.Known;

        var icon = Rect(cell, "Icon", 0, 0, 48, 48);
        icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 1);
        icon.pivot = new Vector2(0.5f, 1);
        icon.anchoredPosition = new Vector2(0, entry.Known ? -7 : -19);
        var image = icon.gameObject.AddComponent<Image>();
        image.sprite = entry.Icon;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.enabled = entry.Icon != null;
        image.color = entry.Known ? Color.white : Color.black;
        if (!entry.Known) return;

        var name = Label(cell, "Name", entry.Name, 0, 59, 0, 22, 13, TavernUiTheme.Ink, TextAnchor.MiddleCenter);
        if (entry.Equipment != null) name.color = EquipmentRarityStyle.NameColor(entry.Equipment);
        name.rectTransform.anchorMax = new Vector2(1, 1);
        name.rectTransform.offsetMin = new Vector2(4, -81);
        name.rectTransform.offsetMax = new Vector2(-4, -59);
        name.resizeTextForBestFit = true;
        name.resizeTextMinSize = 9;
        name.resizeTextMaxSize = 13;

        var handler = cell.gameObject.AddComponent<EncyclopediaEntryHover>();
        handler.OnHover = inside =>
        {
            if (inside && IsOpen)
            {
                hovered = handler;
                description.SetActive(true);
                bool isEquipment = entry.Equipment != null;
                bool showDetails = isEquipment || !string.IsNullOrEmpty(entry.Description);
                equipmentIcon.gameObject.SetActive(showDetails);
                equipmentTitle.gameObject.SetActive(showDetails);
                equipmentDetails.gameObject.SetActive(showDetails);
                if (showDetails)
                {
                    equipmentIcon.sprite = entry.Icon;
                    equipmentTitle.text = entry.Name;
                    equipmentTitle.color = EquipmentRarityStyle.NameColor(entry.Equipment);
                    equipmentDetails.text = isEquipment ? EquipmentPresentation.Describe(entry.Equipment) : entry.Description;
                }
            }
            else if (hovered == handler)
                HideDescription();
        };
    }

    private void HideDescription()
    {
        hovered = null;
        description.SetActive(false);
    }

    private Button Button(Transform parent, string name, string caption, float x, float y,
        float width, float height, System.Action action)
    {
        var rect = Rect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        Label(rect, "Label", caption, 0, 0, width, height, 15, TavernUiTheme.Ink, TextAnchor.MiddleCenter);
        TavernUiTheme.SkinButton(button);
        return button;
    }

    private Text Label(Transform parent, string name, string caption, float x, float y,
        float width, float height, int size, Color color, TextAnchor alignment)
    {
        var label = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = caption;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }
}
