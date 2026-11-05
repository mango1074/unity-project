using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class StoreManagementUI
{
    private TMP_Text contractText;
    private Button deliveryButton;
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
        PlaceContractControl(expandButton != null ? expandButton.transform as RectTransform : null, 0, -152, 740, 50);
        PlaceContractControl(tableButton != null ? tableButton.transform as RectTransform : null, -190, -210, 360, 46);
        PlaceContractControl(cookingToolButton != null ? cookingToolButton.transform as RectTransform : null, 190, -210, 360, 46);
        PlaceContractControl(closeButton != null ? closeButton.transform as RectTransform : null, 0, -313, 150, 38);
        PlaceContractControl(statusText != null ? statusText.rectTransform : null, 0, -263, 740, 56);
        if (statusText != null) statusText.fontSize = 18;
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>(true))
            if (label.GetComponentInParent<Button>() != null) label.fontSize = 18;

        var box = new GameObject("ExpansionRequirements", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(panel.transform, false);
        PlaceContractControl(box.transform as RectTransform, 0, 60, 740, 240);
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
        contractText.color = TavernUiTheme.Ink;
        contractText.alignment = TextAlignmentOptions.TopLeft;
        contractText.overflowMode = TextOverflowModes.Truncate;
        contractText.raycastTarget = false;
        if (tableButton != null)
        {
            deliveryButton = Instantiate(tableButton, panel.transform);
            deliveryButton.name = "DeliverHeldDishButton";
            PlaceContractControl(deliveryButton.transform as RectTransform, 0, -95, 440, 46);
            deliveryButton.onClick = new Button.ButtonClickedEvent();
            deliveryButton.onClick.AddListener(DeliverHeldDish);
            var label = deliveryButton.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = "손에 든 요리 1접시 납품";
            TavernUiTheme.SkinButton(deliveryButton);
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
