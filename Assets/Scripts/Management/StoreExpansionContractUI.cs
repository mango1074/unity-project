using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class StoreManagementUI
{
    private TMP_Text contractText;
    private Button deliveryButton;
    private Button previewButton;
    private Button recipesButton;
    private Button interiorButton, expansionTab, suppliesTab;
    private GameObject requirementsPanel, supplyPanel;
    private Text requestHint;
    private bool showingSupplies;
    private StoreExpansionReview expansionReview;
    private float nextContractRefresh;

    private void BuildContractUI()
    {
        if (panel == null) return;
        var rect = panel.transform as RectTransform;
        rect.sizeDelta = new Vector2(820, 690);
        PlaceContractControl(panel.transform.Find("Title") as RectTransform, 0, 300, 740, 42);
        PlaceContractLabel(moneyText, -180, 250, 350, 36);
        PlaceContractLabel(stageText, 180, 250, 350, 36);
        PlaceContractLabel(tableText, -180, 210, 350, 36);
        PlaceContractLabel(cookingToolText, 180, 210, 350, 36);
        PlaceContractControl(expandButton != null ? expandButton.transform as RectTransform : null,
            TavernUiTheme.Active ? 190 : 0, -117, TavernUiTheme.Active ? 360 : 740, 50);
        PlaceContractControl(tableButton != null ? tableButton.transform as RectTransform : null, -190, 15, 360, 46);
        PlaceContractControl(cookingToolButton != null ? cookingToolButton.transform as RectTransform : null, 190, 15, 360, 46);
        PlaceContractControl(closeButton != null ? closeButton.transform as RectTransform : null, 0, -313, 150, 38);
        PlaceContractControl(statusText != null ? statusText.rectTransform : null, 0, -235, 740, 56);
        if (statusText != null) statusText.fontSize = 18;
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            if (label.GetComponentInParent<Button>() != null) label.fontSize = 18;

        var box = new GameObject("ExpansionRequirements", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(panel.transform, false);
        requirementsPanel = box;
        PlaceContractControl(box.transform as RectTransform, 0, 52, 740, 170);
        var paper = box.GetComponent<Image>();
        TavernUiTheme.SkinLedgerPaper(paper);
        paper.raycastTarget = false;
        var text = new GameObject("ContractDetails", typeof(RectTransform), typeof(TextMeshProUGUI));
        text.transform.SetParent(box.transform, false);
        var textRect = text.transform as RectTransform;
        textRect.anchorMin = Vector2.zero; textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(18, 12); textRect.offsetMax = new Vector2(-18, -12);
        contractText = text.GetComponent<TMP_Text>();
        if (stageText != null) contractText.font = stageText.font;
        contractText.fontSize = 20;
        contractText.lineSpacing = 4;
        contractText.color = TavernUiTheme.Ink;
        contractText.alignment = TextAlignmentOptions.TopLeft;
        contractText.overflowMode = TextOverflowModes.Ellipsis;
        contractText.raycastTarget = false;
        if (tableButton != null)
        {
            deliveryButton = Instantiate(tableButton, panel.transform);
            deliveryButton.name = "DeliverHeldDishButton";
            PlaceContractControl(deliveryButton.transform as RectTransform,
                TavernUiTheme.Active ? -190 : 0, TavernUiTheme.Active ? -117 : -62, TavernUiTheme.Active ? 360 : 440, 46);
            deliveryButton.onClick = new Button.ButtonClickedEvent();
            deliveryButton.onClick.AddListener(DeliverHeldDish);
            var label = deliveryButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "손에 든 요리 1접시 납품";
            TavernUiTheme.SkinButton(deliveryButton);
        }

        if (!TavernUiTheme.Active) return;
        var stats = FindAnyObjectByType<PlayerStatsWindow>(FindObjectsInactive.Include);
        var labelSample = stats != null ? stats.GetComponentInChildren<Text>(true) : null;
        Font font = GameFonts.Resolve(labelSample != null ? labelSample.font : null);
        expansionTab = StoreEditorControls.Button(rect, "ExpansionTab", "증축", font, 40, 161, 170, 36, () => ShowPage(false));
        suppliesTab = StoreEditorControls.Button(rect, "SuppliesTab", "설비 구매", font, 222, 161, 170, 36, () => ShowPage(true));
        previewButton = StoreEditorControls.Button(rect, "ExpansionBlueprint", "증축 도면", font, 40, 385, 230, 44, OpenExpansionBlueprint);
        recipesButton = StoreEditorControls.Button(rect, "ExpansionRecipes", "납품 요리 보기", font, 295, 385, 230, 44, OpenExpansionRecipes);
        interiorButton = StoreEditorControls.Button(rect, "InteriorEditor", "가게 인테리어", font, 550, 385, 230, 44, OpenInteriorEditor);
        requestHint = StoreEditorControls.Label(rect, "ExpansionRequestHint", "", font, 40, 490, 740, 45, 18, TavernUiTheme.Gold);
        requestHint.alignment = TextAnchor.MiddleRight;

        var supplies = StoreEditorControls.Rect(rect, "SupplyDetails", 40, 208, 740, 98);
        supplyPanel = supplies.gameObject;
        var supplyPaper = supplies.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinLedgerPaper(supplyPaper);
        supplyPaper.raycastTarget = false;
        StoreEditorControls.Label(supplies, "TableTitle", "테이블", font, 18, 12, 330, 34, 23, TavernUiTheme.Ink);
        StoreEditorControls.Label(supplies, "ToolTitle", "조리 도구", font, 388, 12, 330, 34, 23, TavernUiTheme.Ink);
        StoreEditorControls.Label(supplies, "TableGuide", "증축 단계에 따라 테이블 한도가 늘어납니다.", font, 18, 49, 330, 29, 16, TavernUiTheme.Ink);
        StoreEditorControls.Label(supplies, "ToolGuide", "현재 구매 가능한 도구와 가격을 확인하세요.", font, 388, 49, 330, 29, 16, TavernUiTheme.Ink);
        BuildExtraToolPage(supplies, font);
        BuildStaffPage(rect, font);
        expansionReview = new StoreExpansionReview(rect, font);
        ShowPage(false);
    }

    private Button[] extraButtons;
    private Text[] extraLabels;

    private void BuildExtraToolPage(RectTransform supplies, Font font)
    {
        if (expansionManager == null || !CookingStationIndicator.UseWorldControls) return;
        // 기본 설비 구매 버튼 아래에 두 줄로 정렬한다.
        StoreEditorControls.Label(supplies, "MoreTools", "추가 구매   ·   보유 / 한도   ·   구입 후 인테리어에서 배치", font,
            0, 156, 740, 30, 17, TavernUiTheme.Cream);
        int count = expansionManager.CookingToolCount;
        extraButtons = new Button[count];
        extraLabels = new Text[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            var button = StoreEditorControls.Button(supplies, "ExtraTool" + index, "", font,
                i % 3 * 250, 190 + i / 3 * 68, 240, 60, () =>
                {
                    expansionManager.TryPurchaseExtraCookingTool(index, out string message);
                    SetStatus(message);
                    Refresh();
                });
            extraButtons[i] = button;
            extraLabels[i] = button.GetComponentInChildren<Text>(true);
        }
    }

    private void RefreshExtraTools()
    {
        if (extraButtons == null || !showingSupplies) return;
        for (int i = 0; i < extraButtons.Length; i++)
        {
            bool available = expansionManager.AdditionalToolQuote(i, out int cost, out string reason);
            int count = expansionManager.OwnedCookingTools(i);
            var tool = expansionManager.GetCookingTool(i);
            extraButtons[i].interactable = available && moneyManager != null && moneyManager.CanAfford(cost);
            string detail = available ? $"{cost:N0}원" : reason;
            extraLabels[i].text = $"{tool.DisplayName}   {count} / {expansionManager.CookingToolLimit}\n{detail}";
        }
    }

    private static void StylePageTab(Button tab)
    {
        var colors = tab.colors;
        colors.normalColor = new Color32(208, 174, 137, 255);
        colors.disabledColor = Color.white;
        tab.colors = colors;
    }

    private void ShowPage(bool supplies, bool employees = false)
    {
        if (supplyPanel == null) return;
        showingSupplies = supplies;
        RefreshExtraTools();
        bool expansion = !supplies && !employees;
        supplyPanel.SetActive(supplies);
        staffPanel?.SetActive(employees);
        requirementsPanel.SetActive(expansion);
        tableButton?.gameObject.SetActive(supplies);
        cookingToolButton?.gameObject.SetActive(supplies);
        expandButton?.gameObject.SetActive(expansion);
        deliveryButton?.gameObject.SetActive(expansion);
        previewButton.gameObject.SetActive(expansion);
        recipesButton.gameObject.SetActive(expansion);
        interiorButton.gameObject.SetActive(expansion);
        requestHint.gameObject.SetActive(expansion);
        StylePageTab(expansionTab);
        StylePageTab(suppliesTab);
        StylePageTab(staffTab);
        expansionTab.interactable = !expansion;
        suppliesTab.interactable = !supplies;
        staffTab.interactable = !employees;
        SetStatus(string.Empty);
        RefreshStaffPage();
    }

    private void OpenExpansionBlueprint()
    {
        var plan = expansionManager?.BuildExpansionPreview();
        if (plan != null) expansionReview?.ShowBlueprint(plan);
    }

    private void OpenExpansionRecipes()
    {
        if (expansionManager == null) return;
        expansionReview?.ShowRecipes(expansionManager.GetExpansionRecipes(), TrackExpansionRecipe);
    }

    private void TrackExpansionRecipe(CookingRecipe recipe)
    {
        RecipeBookManager.Instance?.TrackRecipe(recipe);
        Close();
        StartCoroutine(OpenRecipeAfterService(recipe));
    }

    private System.Collections.IEnumerator OpenRecipeAfterService(CookingRecipe recipe)
    {
        // Service closing suppresses world input through the following frame.
        yield return null;
        yield return null;
        if (Manager.Instance != null && Manager.Instance.CanAct)
            FindAnyObjectByType<RecipeBookUI>(FindObjectsInactive.Include)?.OpenRecipe(recipe);
    }

    private void OpenInteriorEditor()
    {
        var editor = expansionManager?.PlacementMode;
        if (editor == null) { SetStatus("가게 배치 화면을 찾을 수 없습니다."); return; }
        if (!editor.CanOpenFromManagement(out string reason))
        { SetStatus(reason); return; }

        Close();
        if (!editor.OpenFromManagement(() => { if (isActiveAndEnabled) Open(); }))
        {
            Open();
            SetStatus("가게 배치 화면을 열 수 없습니다.");
        }
    }

    private void DeliverHeldDish()
    {
        if (expansionManager == null) return;
        expansionManager.TryDeliverHeldDish(out string message);
        SetStatus(message);
        Refresh();
    }

    private void LateUpdate()
    {
        if (panel == null || !panel.activeSelf) return;
        servicePause.Maintain();
        var rect = panel.transform as RectTransform;
        var parent = rect.parent as RectTransform;
        if (parent != null && parent.rect.width > 0 && parent.rect.height > 0)
        {
            float scale = Mathf.Min(1f, (parent.rect.width - 32f) / 820f, (parent.rect.height - 32f) / 690f);
            rect.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        }
        if (Time.unscaledTime < nextContractRefresh) return;
        nextContractRefresh = Time.unscaledTime + 0.25f;
        Refresh();
    }

    private static void PlaceContractLabel(TMP_Text label, float x, float y, float width, float height)
    {
        if (label == null) return;
        PlaceContractControl(label.rectTransform, x, y, width, height);
        label.fontSize = 20;
        label.alignment = TextAlignmentOptions.MidlineLeft;
    }

    private static void PlaceContractControl(RectTransform rect, float x, float y, float width, float height)
    {
        if (rect == null) return;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
