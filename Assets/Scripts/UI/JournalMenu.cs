using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// Owns input and the pause for all journal pages.
[DefaultExecutionOrder(-200)]
public sealed class JournalMenu : MonoBehaviour
{
    private const float TabHeight = 34f;
    private const float TabGap = 12f;
    private const float TabClearance = TabHeight + TabGap + 32f;
    private const float SideClearance = 32f;

    internal enum Page { Stats, Recipes, Encyclopedia, Inventory, SaveLoad, Reports }

    private PlayerStatsWindow stats;
    private RecipeBookUI recipes;
    private InventoryManager inventory;
    private Manager lockOwner;
    private RectTransform tabs;
    private Button statsTab, recipesTab, encyclopediaTab, inventoryTab, saveTab;
    private InventoryJournalView inventoryView;
    private SaveJournalView saveView;
    private EncyclopediaView encyclopedia;
    private DailyReportJournalView reportView;
    private Button reportTab;
    private Page currentPage;
    private float previousTimeScale;
    private bool isOpen;
    private bool layoutPrepared;
    private Button blinkingTab;

    internal bool IsOpen => isOpen;
    internal Page CurrentPage => currentPage;
    internal bool OwnsSavePage => isOpen && currentPage == Page.SaveLoad &&
        lockOwner != null && lockOwner == Manager.Instance && saveView != null && saveView.IsOpen;
    internal float ResumeTimeScale => previousTimeScale;

    internal static void Attach(PlayerStatsWindow stats, RecipeBookUI recipes, InventoryManager inventory)
    {
        var menu = stats.gameObject.AddComponent<JournalMenu>();
        menu.stats = stats;
        menu.recipes = recipes;
        menu.inventory = inventory;
        inventory.AttachJournal();
        HotbarHUD.Attach(inventory);
        stats.AttachJournal(menu);
        recipes.AttachJournal(menu);
    }

    private void Update()
    {
        if (NpcDialogueUI.BlocksWorldInput || StorageChestUI.BlocksWorldInput) return;
        if (isOpen && (!stats || !recipes || !stats.CanShowInJournal ||
                       !recipes.CanShowInJournal || !inventory || !inventory.CanShowInJournal || !IsCurrentPageVisible()))
        {
            Close();
            return;
        }

        if (isOpen) UpdateTutorialHighlight();
        if (isOpen && currentPage == Page.Encyclopedia) encyclopedia.Fit();
        if (isOpen && currentPage == Page.Inventory) inventoryView.Fit();
        if (isOpen && currentPage == Page.SaveLoad) saveView.Fit();
        if (isOpen && currentPage == Page.Reports) reportView.Fit();

        var keyboard = Keyboard.current;
        if (keyboard == null) return;
        if (isOpen && currentPage == Page.SaveLoad && saveView.IsConfirming)
        {
            if (keyboard.escapeKey.wasPressedThisFrame) saveView.CancelConfirmation();
            return;
        }
        if (isOpen && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected != null && (selected.GetComponent<InputField>() != null ||
                                 selected.GetComponent<TMPro.TMP_InputField>() != null))
            return;

        if (keyboard.iKey.wasPressedThisFrame)
        {
            if (isOpen && currentPage == Page.Inventory) Close();
            else Open(Page.Inventory);
            return;
        }

        if (!isOpen)
        {
            if (keyboard.eKey.wasPressedThisFrame) Open(currentPage);
            return;
        }

        const int pageCount = (int)Page.Reports + 1;
        if (keyboard.qKey.wasPressedThisFrame)
            Show((Page)(((int)currentPage + pageCount - 1) % pageCount));
        else if (keyboard.eKey.wasPressedThisFrame)
            Show((Page)(((int)currentPage + 1) % pageCount));
    }

    internal void Open(Page page)
    {
        if (!isActiveAndEnabled || !stats || !recipes || !stats.CanShowInJournal ||
            !recipes.CanShowInJournal || !inventory || !inventory.CanShowInJournal) return;

        if (isOpen)
        {
            if (page != currentPage && (currentPage != Page.SaveLoad || !saveView.IsConfirming)) Show(page);
            return;
        }

        var manager = Manager.Instance;
        if (manager == null || !manager.CanAct || Time.timeScale <= 0f ||
            (DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing))
            return;

        lockOwner = manager;
        lockOwner.isInteracting = true;
        stats.CancelPlayerActions();
        previousTimeScale = Time.timeScale;
        isOpen = true;
        Time.timeScale = 0f;
        PrepareLayout();
        Show(page);
    }

    internal void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        ResetTutorialHighlight();
        if (tabs != null) tabs.gameObject.SetActive(false);
        if (stats != null) stats.SetJournalVisible(false);
        if (recipes != null) recipes.SetJournalVisible(false);
        encyclopedia?.SetVisible(false);
        inventoryView?.SetVisible(false);
        saveView?.SetVisible(false);
        reportView?.SetVisible(false);
        // A confirmed load transfers the pause and input lock to GameSaveManager.
        if (!GameSaveManager.BlocksGameplayInput)
        {
            Time.timeScale = previousTimeScale;
            if (lockOwner != null) lockOwner.isInteracting = false;
        }
        lockOwner = null;
        EventSystem.current?.SetSelectedGameObject(null);
    }

#if UNITY_EDITOR
    public void RefreshEncyclopediaForTesting()
    {
        if (isOpen && currentPage == Page.Encyclopedia)
            encyclopedia.SetVisible(true);
    }
#endif

    private void OnDisable() => Close();

    private bool IsCurrentPageVisible() => currentPage switch
    {
        Page.Stats => stats.IsOpen,
        Page.Recipes => recipes.IsOpen,
        Page.Encyclopedia => encyclopedia != null && encyclopedia.IsOpen,
        Page.Inventory => inventoryView != null && inventoryView.IsOpen,
        Page.SaveLoad => saveView != null && saveView.IsOpen,
        _ => reportView != null && reportView.IsOpen
    };

    private void Show(Page page)
    {
        currentPage = page;
        EventSystem.current?.SetSelectedGameObject(null);
        var window = page switch
        {
            Page.Stats => stats.JournalWindow,
            Page.Recipes => recipes.JournalWindow,
            Page.Encyclopedia => encyclopedia.Window,
            Page.Inventory => inventoryView.Window,
            Page.SaveLoad => saveView.Window,
            _ => reportView.Window
        };
        if (tabs == null) BuildTabs(window);
        else tabs.SetParent(window, false);
        tabs.SetAsLastSibling();
        tabs.gameObject.SetActive(true);

        stats.SetJournalVisible(page == Page.Stats);
        recipes.SetJournalVisible(page == Page.Recipes);
        encyclopedia.SetVisible(page == Page.Encyclopedia);
        inventoryView.SetVisible(page == Page.Inventory);
        saveView.SetVisible(page == Page.SaveLoad);
        reportView.SetVisible(page == Page.Reports);

        Highlight(statsTab, page == Page.Stats);
        Highlight(recipesTab, page == Page.Recipes);
        Highlight(encyclopediaTab, page == Page.Encyclopedia);
        Highlight(inventoryTab, page == Page.Inventory);
        Highlight(saveTab, page == Page.SaveLoad);
        Highlight(reportTab, page == Page.Reports);
        blinkingTab = null;
        if (recipesTab != null) recipesTab.image.color = Color.white;
        if (inventoryTab != null) inventoryTab.image.color = Color.white;
        UpdateTutorialHighlight();
    }

    private void PrepareLayout()
    {
        if (layoutPrepared) return;
        layoutPrepared = true;

        var statsWindow = stats.JournalWindow;
        var recipeWindow = recipes.JournalWindow;
        Vector2 commonSize = recipeWindow.sizeDelta;
        CenterWindow(statsWindow, commonSize);
        CenterWindow(recipeWindow, commonSize);

        var font = GameFonts.Regular;
        // Keep every page backdrop above both gameplay HUD widgets.
        var journalRoot = statsWindow.parent.parent;
        recipeWindow.parent.SetParent(journalRoot, false);
        inventory.JournalPanel.SetParent(journalRoot, false);
        encyclopedia = new EncyclopediaView(journalRoot, commonSize, font, Close);
        inventoryView = new InventoryJournalView(inventory, commonSize, font, Close);
        saveView = new SaveJournalView(journalRoot, commonSize, font, this);
        reportView = new DailyReportJournalView(journalRoot, commonSize, font, Close);

        if (TooltipUI.Instance != null)
        {
            TooltipUI.Instance.transform.SetParent(journalRoot, false);
            TooltipUI.Instance.transform.SetAsLastSibling();
        }
    }

    private static void CenterWindow(RectTransform window, Vector2 size)
    {
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        window.sizeDelta = size;
    }

    internal static void FitPage(RectTransform window, RectTransform viewport, float reserveLeft = 0f)
    {
        float reserveBottom = window.Find("JournalTabs") != null ? TutorialPanel.BottomInset : 0f;
        float scale = Mathf.Min(1f, (viewport.rect.width - SideClearance - reserveLeft) / window.sizeDelta.x,
            (viewport.rect.height - TabClearance - reserveBottom) / window.sizeDelta.y);
        scale = Mathf.Max(0.05f, scale);
        window.localScale = Vector3.one * scale;
        float sideSpace = (viewport.rect.width - window.sizeDelta.x * scale) / 2f;
        float shift = reserveLeft > 0f ? Mathf.Max(0f, reserveLeft - sideSpace) : 0f;
        window.anchoredPosition = new Vector2(shift, (reserveBottom - (TabHeight + TabGap) * scale) / 2f);
    }

    private void BuildTabs(RectTransform window)
    {
        tabs = AddRect(window, "JournalTabs");
        tabs.anchorMin = tabs.anchorMax = new Vector2(0, 1);
        tabs.pivot = Vector2.zero;
        tabs.anchoredPosition = new Vector2(14, TabGap);
        tabs.sizeDelta = new Vector2(971, TabHeight);

        var font = GameFonts.Regular;
        statsTab = AddTab("StatsTab", "스탯", "LedgerStats", 0, Page.Stats, font);
        recipesTab = AddTab("RecipesTab", "레시피북", "LedgerFood", 163, Page.Recipes, font);
        encyclopediaTab = AddTab("EncyclopediaTab", "도감", "Bestiary/Monster1", 326, Page.Encyclopedia, font);
        inventoryTab = AddTab("InventoryTab", "인벤토리", "InventoryBag", 489, Page.Inventory, font);
        saveTab = AddTab("SaveTab", "세이브 · 로드", "SaveJournalIcon", 652, Page.SaveLoad, font);
        reportTab = AddTab("ReportTab", "가게 경영", "DailyReportJournalIcon", 815, Page.Reports, font);
    }

    private Button AddTab(string name, string caption, string iconName, float x, Page page, Font font)
    {
        var rect = AddRect(tabs, name);
        rect.anchoredPosition = new Vector2(x, 0);
        rect.sizeDelta = new Vector2(156, TabHeight);
        var image = rect.gameObject.AddComponent<Image>();
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => Open(page));

        var icon = AddRect(rect, "Icon");
        icon.anchoredPosition = new Vector2(11, 7);
        icon.sizeDelta = new Vector2(20, 20);
        var iconImage = icon.gameObject.AddComponent<Image>();
        iconImage.sprite = Resources.Load<Sprite>("TavernUI/" + iconName);
        iconImage.preserveAspect = true;
        iconImage.raycastTarget = false;

        var textRect = AddRect(rect, "Label");
        textRect.anchoredPosition = new Vector2(36, 0);
        textRect.sizeDelta = new Vector2(111, TabHeight);
        var label = textRect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = 16;
        label.alignment = TextAnchor.MiddleLeft;
        label.text = caption;
        label.raycastTarget = false;
        TavernUiTheme.SkinButton(button);
        return button;
    }

    private static void Highlight(Button button, bool selected)
    {
        var colors = button.colors;
        colors.normalColor = selected ? Color.white : new Color32(199, 163, 133, 255);
        button.colors = colors;
        button.image.CrossFadeColor(colors.normalColor, 0f, true, true);
    }

    private void UpdateTutorialHighlight()
    {
        Button target = null;
        if (isOpen)
        {
            if (FirstDayTutorial.ConfirmingMenu && currentPage != Page.Recipes) target = recipesTab;
            else if (FirstDayTutorial.HoldTarget != null && currentPage != Page.Inventory) target = inventoryTab;
        }
        if (target != blinkingTab) ResetTutorialHighlight();
        if (target == null) return;
        if (blinkingTab == null)
        {
            blinkingTab = target;
            Highlight(target, true);
        }
        target.image.color = FirstDayTutorial.BlinkColor(Color.white);
    }

    private void ResetTutorialHighlight()
    {
        if (blinkingTab == null) return;
        var previous = blinkingTab;
        blinkingTab = null;
        previous.image.color = Color.white;
        Highlight(previous, (previous == recipesTab && currentPage == Page.Recipes) ||
            (previous == inventoryTab && currentPage == Page.Inventory));
    }

    private static RectTransform AddRect(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
        return rect;
    }
}


