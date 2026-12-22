using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class RecipeBookUI : MonoBehaviour
{
    [Header("Data")]
    [SerializeField] private RecipeBookManager recipeBookManager;
    [SerializeField] private RecipeDatabase recipeDatabase;
    [SerializeField] private RecipeIngredientSources ingredientSources;
    internal RecipeIngredientSources IngredientSources => ingredientSources;

    [Header("Window")]
    [SerializeField] private GameObject panel;
    [SerializeField] private Transform contentRoot;
    [SerializeField] private Button entryTemplate;
    [SerializeField] private Button closeButton;
    [SerializeField] private Text emptyText;
    [SerializeField] private RectTransform bookWindow;
    [SerializeField] private ScrollRect detailScroll;
    [SerializeField] private Text listTitle;

    [Header("Details")]
    [SerializeField] private Image detailIcon;
    [SerializeField] private Text detailName;
    [SerializeField] private Text detailDescription;
    [SerializeField] private Text detailMastery;
    [SerializeField] private Text detailIngredients;
    [SerializeField] private Text detailSteps;

    [Header("Display")]
    [SerializeField] private bool showLockedRecipes = true;
    [SerializeField] private Color lockedIconColor = new Color(0.15f, 0.15f, 0.15f, 0.8f);

    private static readonly Color SelectedEntryColor = new Color(0.82f, 0.74f, 0.56f);
    private static readonly Color NormalEntryColor = new Color(0.96f, 0.93f, 0.85f);

    private bool ownsInteractionLock;
    private JournalMenu journal;
    private bool journalLayoutReady;
    private RectTransform detailIconFrame;
    private LayoutElement detailHeadingLayout;
    private CookingRecipe selectedRecipe;
    private RecipeMaterialTracker materialTracker;
    private DailyMenuView dailyMenuView;
    private Text menuTabLabel, nextCookingStep;
    private Button dailyMenuTabButton;
    private bool showingDailyMenu;
    private readonly System.Collections.Generic.List<GameObject> hiddenDetails = new System.Collections.Generic.List<GameObject>();
    private float nextMaterialRefresh;
    private readonly System.Collections.Generic.Dictionary<CookingRecipe, Button> entries =
        new System.Collections.Generic.Dictionary<CookingRecipe, Button>();

    internal bool CanShowInJournal => isActiveAndEnabled && panel != null && bookWindow != null;
    internal bool IsOpen => panel != null && panel.activeSelf;
    internal RectTransform JournalWindow => bookWindow;
    internal CookingRecipe SelectedRecipe => selectedRecipe;
    internal bool IsShowingDailyMenu => dailyMenuView != null && dailyMenuView.Root.gameObject.activeSelf;

    internal void AttachJournal(JournalMenu owner)
    {
        journal = owner;
        bookWindow?.Find("Footer")?.gameObject.SetActive(false);
        var label = closeButton != null ? closeButton.GetComponentInChildren<Text>(true) : null;
        if (label != null) label.text = "닫기";
    }

    internal void SetJournalVisible(bool visible)
    {
        if (panel == null) return;
        panel.SetActive(visible);
        if (!visible)
        {
            ShowDailyMenu(false);
            ResetTutorialHighlight();
            return;
        }
        if (!journalLayoutReady) PrepareJournalLayout();
        FitWindow();
        RefreshList();
    }

    private void PrepareJournalLayout()
    {
        journalLayoutReady = true;
        var list = bookWindow.Find("RecipeScrollView") as RectTransform;
        var details = detailScroll != null ? (RectTransform)detailScroll.transform : null;
        AlignJournalColumn(list, "ListTitle", 24, 336);
        AlignJournalColumn(details, "DetailsTitle", 384, 672);

        if (closeButton != null && closeButton.transform is RectTransform close)
        {
            close.anchorMin = close.anchorMax = close.pivot = new Vector2(1, 0.5f);
            close.anchoredPosition = new Vector2(-15, 0);
            close.sizeDelta = new Vector2(83, 36);
        }

        if (detailName == null || detailScroll == null || detailScroll.content == null) return;
        var detailLayout = detailScroll.content.GetComponent<VerticalLayoutGroup>();
        if (detailLayout != null)
        {
            detailLayout.padding = new RectOffset(20, 20, 14, 20);
            detailLayout.spacing = 16;
        }

        detailHeadingLayout = detailName.transform.parent.GetComponent<LayoutElement>();
        detailIconFrame = detailIcon != null ? detailIcon.rectTransform.parent as RectTransform : null;
        if (detailIconFrame != null)
        {
            detailIconFrame.anchorMin = detailIconFrame.anchorMax = new Vector2(1, 0.5f);
            detailIconFrame.pivot = new Vector2(1, 0.5f);
            detailIconFrame.anchoredPosition = Vector2.zero;
            detailIconFrame.sizeDelta = new Vector2(72, 72);
            TavernUiTheme.SkinSolidInset(detailIconFrame.GetComponent<Image>(), TavernUiTheme.SlotPaper);
        }

        detailName.alignment = TextAnchor.MiddleLeft;
        detailName.horizontalOverflow = HorizontalWrapMode.Wrap;
        detailName.rectTransform.anchorMin = Vector2.zero;
        detailName.rectTransform.anchorMax = Vector2.one;
        var heading = detailName.transform.parent;
        nextCookingStep = CreateQuickLabel(detailScroll.content, "NextCookingStep");
        nextCookingStep.transform.SetSiblingIndex(heading.GetSiblingIndex() + 1);
        var tracking = detailScroll.content.Find("RecipeTrackingControls");
        if (tracking != null) tracking.SetSiblingIndex(nextCookingStep.transform.GetSiblingIndex() + 1);
        if (detailIngredients != null && detailIngredients.transform.parent == detailScroll.content)
            detailIngredients.transform.SetSiblingIndex((tracking != null ? tracking : nextCookingStep.transform).GetSiblingIndex() + 1);
        if (detailSteps != null && detailSteps.transform.parent == detailScroll.content)
            detailSteps.transform.SetSiblingIndex(detailIngredients != null
                ? detailIngredients.transform.GetSiblingIndex() + 1 : nextCookingStep.transform.GetSiblingIndex() + 1);

        if (StoreManager.Instance?.UsesDailyMenu == true) CreateDailyMenuTab();
    }

    private Text CreateQuickLabel(Transform parent, string objectName)
    {
        var obj = new GameObject(objectName, typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        obj.transform.SetParent(parent, false);
        obj.GetComponent<LayoutElement>().preferredHeight = 30;
        var text = obj.GetComponent<Text>();
        text.font = detailName.font;
        text.fontSize = 19;
        text.fontStyle = FontStyle.Bold;
        text.color = TavernUiTheme.Ink;
        text.alignment = TextAnchor.MiddleLeft;
        text.raycastTarget = false;
        return text;
    }

    private void CreateDailyMenuTab()
    {
        var header = bookWindow.Find("DetailsTitleWood") as RectTransform;
        if (header == null) return;
        var obj = new GameObject("DailyMenuTab", typeof(RectTransform), typeof(Image), typeof(Button));
        var rect = (RectTransform)obj.transform;
        rect.SetParent(header, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0.5f);
        rect.sizeDelta = new Vector2(138, 28);
        rect.anchoredPosition = new Vector2(-6, 0);
        var button = obj.GetComponent<Button>();
        dailyMenuTabButton = button;
        button.targetGraphic = obj.GetComponent<Image>();
        TavernUiTheme.SkinButton(button);
        button.onClick.AddListener(() => ShowDailyMenu(!showingDailyMenu));
        menuTabLabel = CreateQuickLabel(rect, "Label");
        menuTabLabel.fontSize = 15;
        menuTabLabel.alignment = TextAnchor.MiddleCenter;
        menuTabLabel.rectTransform.anchorMin = Vector2.zero;
        menuTabLabel.rectTransform.anchorMax = Vector2.one;
        menuTabLabel.rectTransform.offsetMin = menuTabLabel.rectTransform.offsetMax = Vector2.zero;
        menuTabLabel.text = "오늘의 메뉴";
    }

    private void ShowDailyMenu(bool show)
    {
        if (dailyMenuView == null || showingDailyMenu == show) return;
        showingDailyMenu = show;
        if (show)
        {
            hiddenDetails.Clear();
            foreach (Transform child in detailScroll.content)
                if (child != dailyMenuView.Root && child.gameObject.activeSelf)
                {
                    hiddenDetails.Add(child.gameObject);
                    child.gameObject.SetActive(false);
                }
        }
        else
        {
            foreach (var detail in hiddenDetails)
                if (detail != null) detail.SetActive(true);
            hiddenDetails.Clear();
        }
        dailyMenuView.Root.gameObject.SetActive(show);
        if (menuTabLabel != null) menuTabLabel.text = show ? "레시피 상세" : "오늘의 메뉴";
        if (show) dailyMenuView.ShowRecipe(selectedRecipe);
        else ShowDetails(selectedRecipe);
        LayoutRebuilder.ForceRebuildLayoutImmediate(detailScroll.content);
        detailScroll.verticalNormalizedPosition = 1f;
        UpdateTutorialHighlight();
    }

    private void UpdateNextCookingStep(CookingRecipe recipe)
    {
        if (nextCookingStep == null) return;
        var inventory = FindAnyObjectByType<InventoryManager>();
        var held = inventory?.ItemHolder?.HeldItem;
        CookingRecipeStep next = null;
        for (int i = recipe.Steps.Length - 1; i >= 0; i--)
        {
            var step = recipe.Steps[i];
            if (step?.InputItem == null) continue;
            next = step;
            if (held == step.InputItem || inventory?.items.Exists(slot => slot?.item == step.InputItem && slot.count > 0) == true)
                break;
        }
        if (next == null) { nextCookingStep.text = ""; return; }
        string tool = next.ProcessType == ItemProcessType.Slice ? "도마" :
            next.ProcessType == ItemProcessType.Stove ? "화로" : GetProcessName(next.ProcessType);
        bool installed = false;
        foreach (var station in CookingRecipeIngredients.ActiveStations())
            if (station.JobProcess == next.ProcessType) { installed = true; break; }
        string requirement = !installed && StoreManager.Instance?.UsesDailyMenu == true
            ? StoreRankGuidance.ToolRequirement(next.ProcessType) : null;
        nextCookingStep.text = $"다음 조리 · {tool}   {next.InputItem.itemName}" +
            (requirement == null ? "" : "   ·   " + requirement);
    }

    private void AlignJournalColumn(RectTransform view, string titleName, float x, float width)
    {
        if (view == null) return;
        view.anchoredPosition = new Vector2(x, view.anchoredPosition.y);
        view.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        TavernUiTheme.SkinSolidInset(view.GetComponent<Image>(), TavernUiTheme.PanelPaper);

        var frame = bookWindow.Find(titleName + "Wood") as RectTransform;
        var label = bookWindow.Find(titleName) as RectTransform;
        if (frame == null || label == null) return;
        float inset = label.anchoredPosition.x - frame.anchoredPosition.x;
        frame.anchoredPosition = new Vector2(x, frame.anchoredPosition.y);
        frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        label.anchoredPosition = new Vector2(x + inset, label.anchoredPosition.y);
        label.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width - inset - 8);
    }

    private void SetJournalDetailHeading(bool showIcon)
    {
        if (!journalLayoutReady || detailName == null) return;
        showIcon = showIcon && detailIconFrame != null;
        if (detailIconFrame != null) detailIconFrame.gameObject.SetActive(showIcon);
        if (detailHeadingLayout != null) detailHeadingLayout.preferredHeight = showIcon ? 82 : 48;
        detailName.rectTransform.offsetMin = Vector2.zero;
        detailName.rectTransform.offsetMax = new Vector2(showIcon ? -90 : 0, 0);
    }

    private void Awake()
    {
        if (recipeBookManager == null)
        {
            recipeBookManager = RecipeBookManager.Instance != null
                ? RecipeBookManager.Instance
                : FindAnyObjectByType<RecipeBookManager>();
        }

        if (recipeDatabase == null && recipeBookManager != null)
        {
            recipeDatabase = recipeBookManager.Database;
        }

        if (entryTemplate != null)
        {
            entryTemplate.gameObject.SetActive(false);
        }

        if (recipeBookManager != null && detailIngredients != null)
        {
            if (detailMastery != null && detailMastery.transform.parent == detailIngredients.transform.parent)
                detailIngredients.transform.SetSiblingIndex(detailMastery.transform.GetSiblingIndex());
            materialTracker = new RecipeMaterialTracker(recipeBookManager, ingredientSources, detailIngredients,
                GetComponentInParent<Canvas>());
        }

        closeButton?.onClick.AddListener(Close);

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (recipeBookManager != null)
        {
            recipeBookManager.RecipeBookChanged += HandleRecipeBookChanged;
        }
    }

    private void OnDisable()
    {
        if (recipeBookManager != null)
        {
            recipeBookManager.RecipeBookChanged -= HandleRecipeBookChanged;
        }

        if (journal != null) journal.Close();
        materialTracker?.HideHud();
        SetInteractionLock(false);
    }

    private void OnDestroy() => materialTracker?.Dispose();

    private void Update()
    {
        if (materialTracker != null && Time.unscaledTime >= nextMaterialRefresh)
        {
            materialTracker.Refresh(IsOpen);
            nextMaterialRefresh = Time.unscaledTime + 0.2f;
        }

        if (panel != null && panel.activeSelf)
        {
            FitWindow();
            UpdateTutorialHighlight();
        }

        if (journal != null || Keyboard.current == null)
        {
            return;
        }

        if (Keyboard.current.rKey.wasPressedThisFrame)
        {
            Toggle();
        }
        else if (panel != null && panel.activeSelf && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Close();
        }
    }

    public void Toggle()
    {
        if (panel != null && panel.activeSelf)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void Open()
    {
        if (journal != null)
        {
            journal.Open(JournalMenu.Page.Recipes);
            return;
        }
        if (panel == null)
        {
            return;
        }

        if (Manager.Instance != null && Manager.Instance.isInteracting && !ownsInteractionLock)
        {
            return;
        }

        panel.SetActive(true);
        FitWindow();
        SetInteractionLock(true);
        RefreshList();
    }

    internal void OpenRecipe(CookingRecipe recipe)
    {
        Open();
        if (IsOpen) ShowDetails(recipe);
    }

    public void Close()
    {
        if (journal != null)
        {
            journal.Close();
            return;
        }
        if (panel != null)
        {
            panel.SetActive(false);
        }
        ResetTutorialHighlight();

        SetInteractionLock(false);
    }

    public void RefreshList()
    {
        var store = StoreManager.Instance;
        if (dailyMenuView == null && store != null && store.UsesDailyMenu && detailName != null
            && detailScroll != null && detailScroll.content != null)
        {
            dailyMenuView = new DailyMenuView(store, detailScroll.content, detailName.font);
            dailyMenuView.Root.gameObject.SetActive(menuTabLabel == null);
        }

        if (contentRoot == null || entryTemplate == null || recipeDatabase == null)
        {
            return;
        }

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
        {
            Transform child = contentRoot.GetChild(i);

            if (child.gameObject != entryTemplate.gameObject)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        int visibleCount = 0;
        int unlockedCount = 0;
        entries.Clear();
        CookingRecipe firstUnlockedRecipe = null;

        for (int i = 0; i < recipeDatabase.Recipes.Count; i++)
        {
            CookingRecipe recipe = recipeDatabase.Recipes[i];

            if (recipe == null)
            {
                continue;
            }

            bool isUnlocked = recipeBookManager != null && recipeBookManager.IsUnlocked(recipe);

            if (!showLockedRecipes && !isUnlocked)
            {
                continue;
            }

            Button entry = Instantiate(entryTemplate, contentRoot);
            entry.name = $"Recipe_{recipe.name}";
            entry.gameObject.SetActive(true);

            Image icon = FindChildComponent<Image>(entry.transform, "Icon");
            Text nameText = FindChildComponent<Text>(entry.transform, "NameText");
            Text lockText = FindChildComponent<Text>(entry.transform, "LockText");

            if (icon != null)
            {
                icon.sprite = recipe.Icon;
                icon.type = Image.Type.Simple;
                icon.useSpriteMesh = false;
                icon.preserveAspect = true;
                icon.color = isUnlocked ? Color.white : lockedIconColor;
                icon.enabled = recipe.Icon != null;
            }

            if (nameText != null)
            {
                nameText.text = isUnlocked ? recipe.DisplayName : "???";
            }

            if (lockText != null)
            {
                lockText.text = isUnlocked
                    ? $"숙련 {Mathf.RoundToInt(recipeBookManager.GetMastery(recipe))}%"
                    : "미획득";
                lockText.color = isUnlocked
                    ? new Color(0.035f, 0.12f, 0.055f)
                    : new Color(0.16f, 0.12f, 0.085f);
            }

            CookingRecipe capturedRecipe = recipe;
            entry.onClick.AddListener(() => ShowDetails(capturedRecipe));
            entries[recipe] = entry;
            if (isUnlocked) unlockedCount++;

            if (isUnlocked && firstUnlockedRecipe == null)
            {
                firstUnlockedRecipe = recipe;
            }

            visibleCount++;
        }

        if (emptyText != null)
        {
            emptyText.gameObject.SetActive(visibleCount == 0);
            emptyText.text = "표시할 레시피가 없습니다";
        }

        if (listTitle != null)
            listTitle.text = $"요리 목록   {unlockedCount} / {recipeDatabase.Recipes.Count}";

        if (selectedRecipe != null && entries.ContainsKey(selectedRecipe))
        {
            ShowDetails(selectedRecipe);
        }
        else if (firstUnlockedRecipe != null)
        {
            ShowDetails(firstUnlockedRecipe);
        }
        else
        {
            ShowLockedDetails();
        }

        if (FirstDayTutorial.MenuTarget is CookingRecipe target && selectedRecipe != target &&
            StoreManager.Instance?.DailyMenu.Contains(target) != true)
            ScrollToRecipe(target);
        UpdateTutorialHighlight();
    }

    private void ShowDetails(CookingRecipe recipe)
    {
        bool changed = selectedRecipe != recipe;
        selectedRecipe = recipe;
        foreach (var pair in entries)
        {
            if (pair.Value != null && pair.Value.image != null)
                pair.Value.image.color = pair.Key == recipe
                    ? SelectedEntryColor
                    : NormalEntryColor;
        }
        if (changed && detailScroll != null)
            detailScroll.verticalNormalizedPosition = 1f;

        if (showingDailyMenu)
        {
            dailyMenuView?.ShowRecipe(recipeBookManager != null && recipeBookManager.IsUnlocked(recipe) ? recipe : null);
            UpdateTutorialHighlight();
            return;
        }

        if (recipe == null || recipeBookManager == null || !recipeBookManager.IsUnlocked(recipe))
        {
            ShowLockedDetails(recipe);
            UpdateTutorialHighlight();
            return;
        }

        if (detailIcon != null)
        {
            detailIcon.sprite = recipe.Icon;
            detailIcon.type = Image.Type.Simple;
            detailIcon.useSpriteMesh = false;
            detailIcon.color = Color.white;
            detailIcon.preserveAspect = true;
            detailIcon.enabled = recipe.Icon != null;
        }
        SetJournalDetailHeading(recipe.Icon != null);

        if (detailName != null)
        {
            detailName.text = recipe.DisplayName;
        }

        if (detailDescription != null)
        {
            detailDescription.text = string.IsNullOrWhiteSpace(recipe.Description)
                ? "획득한 요리 레시피입니다."
                : recipe.Description;
        }

        UpdateMasteryDetails(recipe);
        UpdateNextCookingStep(recipe);

        dailyMenuView?.ShowRecipe(recipe);
        materialTracker?.ShowDetails(recipe);

        if (detailSteps != null)
        {
            StringBuilder stepsBuilder = new StringBuilder("조리 순서\n");

            for (int i = 0; i < recipe.Steps.Length; i++)
            {
                CookingRecipeStep step = recipe.Steps[i];

                if (step == null)
                {
                    continue;
                }

                string inputName = step.InputItem != null ? step.InputItem.itemName : "재료";
                string outputName = step.OutputItem != null ? step.OutputItem.itemName : "결과";
                stepsBuilder.Append(i + 1)
                    .Append(". ")
                    .Append(GetProcessName(step.ProcessType))
                    .Append("\n    ")
                    .Append(inputName);
                if (step.OutputItem == recipe.ResultItem)
                    for (int j = 1; j < recipe.Ingredients.Length; j++)
                    {
                        var extra = recipe.Ingredients[j];
                        if (extra?.Item != null)
                            stepsBuilder.Append(" + ").Append(extra.Item.itemName).Append(" x").Append(extra.Amount);
                    }
                stepsBuilder.Append(" → ")
                    .Append(outputName)
                    .AppendLine().AppendLine();
            }

            detailSteps.text = stepsBuilder.ToString();
        }
        UpdateTutorialHighlight();
    }

    private void ScrollToRecipe(CookingRecipe recipe)
    {
        if (recipe == null || !entries.TryGetValue(recipe, out var entry) || entry == null) return;
        var listScroll = bookWindow?.Find("RecipeScrollView")?.GetComponent<ScrollRect>();
        if (listScroll == null || listScroll.content == null || listScroll.viewport == null) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(listScroll.content);
        float contentHeight = listScroll.content.rect.height;
        float viewHeight = listScroll.viewport.rect.height;
        if (contentHeight <= viewHeight) return;
        var targetRect = (RectTransform)entry.transform;
        Vector3 localPos = listScroll.content.InverseTransformPoint(targetRect.TransformPoint(targetRect.rect.center));
        float fromTop = listScroll.content.rect.yMax - localPos.y;
        float scrollable = contentHeight - viewHeight;
        float offset = Mathf.Clamp(fromTop - viewHeight * 0.5f, 0f, scrollable);
        listScroll.verticalNormalizedPosition = 1f - offset / scrollable;
    }

    private void UpdateTutorialHighlight()
    {
        CookingRecipe target = FirstDayTutorial.MenuTarget;
        var store = StoreManager.Instance;
        bool active = target != null && store != null && !store.DailyMenuConfirmed;
        bool registered = active && store.DailyMenu.Contains(target);
        bool blinkEntry = active && !registered && selectedRecipe != target;
        foreach (var pair in entries)
        {
            if (pair.Value == null || pair.Value.image == null) continue;
            pair.Value.image.color = blinkEntry && pair.Key == target
                ? FirstDayTutorial.BlinkColor(NormalEntryColor)
                : pair.Key == selectedRecipe ? SelectedEntryColor : NormalEntryColor;
        }
        if (dailyMenuTabButton != null && dailyMenuTabButton.image != null)
        {
            bool blinkTab = active && !IsShowingDailyMenu && (registered || selectedRecipe == target);
            dailyMenuTabButton.image.color = blinkTab ? FirstDayTutorial.BlinkColor(Color.white) : Color.white;
        }
        dailyMenuView?.UpdateTutorialHighlight();
    }

    private void ResetTutorialHighlight()
    {
        if (dailyMenuTabButton != null && dailyMenuTabButton.image != null)
            dailyMenuTabButton.image.color = Color.white;
        foreach (var pair in entries)
        {
            if (pair.Value != null && pair.Value.image != null)
                pair.Value.image.color = pair.Key == selectedRecipe ? SelectedEntryColor : NormalEntryColor;
        }
        dailyMenuView?.ResetHighlight();
    }

    private void HandleRecipeBookChanged()
    {
        if (panel != null && panel.activeSelf)
        {
            RefreshList();
        }
    }

    private void ShowLockedDetails(CookingRecipe recipe = null)
    {
        if (nextCookingStep != null) nextCookingStep.text = "";
        dailyMenuView?.ShowRecipe(null);
        materialTracker?.ShowDetails(null);
        SetJournalDetailHeading(false);
        if (detailIcon != null)
        {
            detailIcon.sprite = null;
            detailIcon.enabled = false;
        }

        if (detailName != null)
        {
            detailName.text = "아직 획득하지 않은 레시피";
        }

        if (detailDescription != null)
        {
            detailDescription.text = recipeBookManager?.IsResearchRecipe(recipe) == true
                ? recipeBookManager.IsTrialRecipe(recipe)
                    ? $"시험 조리 · {recipe.DisplayName}\n주방에서 완성한 결과를 가져오면 레시피북에 기록돼요."
                    : recipeBookManager.RequiresResearch(recipe)
                        ? "개인 방 연구대에서 시료의 반응을 비교하고 시험 조리를 준비하세요."
                        : "개인 방 연구대에서 실험하거나 해당 레시피 두루마리를 배울 수 있어요."
                : recipeBookManager != null && recipeBookManager.RequiresRecipeUnlockItems
                    ? "레시피 두루마리를 손에 들고 F를 눌러 배우거나 개인 방의 연구대를 이용하세요."
                    : "레시피를 획득하면 재료와 조리 순서를 확인할 수 있습니다.";
        }

        if (detailDescription != null && GameplayTestSettings.UsesRestaurantProgression)
        {
            detailDescription.text = recipe?.ResultItem?.itemId switch
            {
                1041 => "도마와 화로를 구매하면 자동으로 배웁니다.",
                1051 => "오븐을 구매하면 자동으로 배웁니다.",
                1047 => "프라이팬을 구매하면 자동으로 배웁니다.",
                1053 or 1002 or 1046 => "냄비를 구매하면 자동으로 배웁니다.",
                _ => RecipeBookManager.KitchenLock(recipe) is string rank
                    ? recipeBookManager?.HasResearchedIngredient(recipe) == true
                        ? $"연구 완료 · {rank} · 승급 시 자동으로 배웁니다."
                        : $"{rank} · 개인 방에서 재료를 두 가지 방법으로 관찰하세요."
                    : "개인 방에서 몬스터 재료를 두 가지 방법으로 관찰하세요."
            };
        }

        if (detailMastery != null)
        {
            detailMastery.text = "숙련도\n???";
        }

        if (detailIngredients != null)
        {
            detailIngredients.text = "필요 재료\n???";
        }

        if (detailSteps != null)
        {
            detailSteps.text = "조리 순서\n???";
        }
    }

    private void SetInteractionLock(bool isLocked)
    {
        if (Manager.Instance == null)
        {
            ownsInteractionLock = false;
            return;
        }

        if (isLocked)
        {
            Manager.Instance.isInteracting = true;
            ownsInteractionLock = true;
        }
        else if (ownsInteractionLock)
        {
            Manager.Instance.isInteracting = false;
            ownsInteractionLock = false;
        }
    }

    private void UpdateMasteryDetails(CookingRecipe recipe)
    {
        if (detailMastery == null || recipeBookManager == null)
        {
            return;
        }

        float mastery = recipeBookManager.GetMastery(recipe);
        int cookCount = recipeBookManager.GetCookCount(recipe);
        DishGradeChances chances = recipeBookManager.GetGradeChances(recipe);

        if (FirstDayTutorial.GuidedGrill(recipe))
        {
            int remaining = 3 - GameSaveManager.Instance.Discoveries.GuidedGrills;
            detailMastery.text = $"첫 영업 연습 · {remaining}접시 남음\n\n적정 구간에 꺼내면 중급 이상\n조금 늦으면 하급\n완전히 태우면 실패";
            return;
        }

        bool assisted = CookingRecipeIngredients.HasTimingAssist;
        if (assisted)
        {
            chances.medium += chances.low;
            chances.low = chances.failed;
            chances.failed = 0f;
        }
        string timing = assisted ? "첫 승급 전 · 적정 조리 기준" : "적정 조리 기준";
        detailMastery.text =
            $"숙련도  {mastery:0.#} / 100     ·     제작 {cookCount}회\n{timing}\n" +
            $"최상  ★★★★★     {chances.best:0.#}%\n" +
            $"상급  ★★★★☆     {chances.high:0.#}%\n" +
            $"중급  ★★★☆☆     {chances.medium:0.#}%\n" +
            $"하급  ★★☆☆☆     {chances.low:0.#}%\n" +
            $"실패  ★☆☆☆☆     {chances.failed:0.#}%";
    }

    // 고정 디자인 비율을 유지하면서 작은 Game 창에도 전체 창이 들어가게 합니다.
    private void FitWindow()
    {
        if (bookWindow == null || panel == null) return;
        RectTransform panelRect = panel.transform as RectTransform;
        if (panelRect == null || panelRect.rect.width <= 0f || panelRect.rect.height <= 0f) return;
        if (journal != null)
        {
            JournalMenu.FitPage(bookWindow, panelRect);
            return;
        }
        float scale = Mathf.Min(1f,
            (panelRect.rect.width - 32f) / bookWindow.sizeDelta.x,
            (panelRect.rect.height - 32f) / bookWindow.sizeDelta.y);
        bookWindow.localScale = Vector3.one * Mathf.Max(0.05f, scale);
    }

    private static T FindChildComponent<T>(Transform root, string childName) where T : Component
    {
        Transform[] children = root.GetComponentsInChildren<Transform>(true);

        for (int i = 0; i < children.Length; i++)
        {
            if (children[i].name == childName)
            {
                return children[i].GetComponent<T>();
            }
        }

        return null;
    }

    internal static string GetProcessName(ItemProcessType processType)
    {
        switch (processType)
        {
            case ItemProcessType.Slice:
                return "손질";
            case ItemProcessType.Stove:
                return "가열";
            case ItemProcessType.Oven:
                return "오븐";
            case ItemProcessType.Fry:
                return "프라이팬";
            case ItemProcessType.Boil:
                return "냄비";
            default:
                return processType.ToString();
        }
    }
}
