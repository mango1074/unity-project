using TMPro;
using UnityEngine;
using UnityEngine.UI;

public partial class StoreManagementUI : MonoBehaviour
{
    [Header("Managers")]
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private StoreExpansionManager expansionManager;

    [Header("Panel")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text moneyText;
    [SerializeField] private TMP_Text stageText;
    [SerializeField] private TMP_Text tableText;
    [SerializeField] private TMP_Text cookingToolText;
    [SerializeField] private TMP_Text statusText;

    [Header("Buttons")]
    [SerializeField] private Button expandButton;
    [SerializeField] private TMP_Text expandButtonText;
    [SerializeField] private Button tableButton;
    [SerializeField] private TMP_Text tableButtonText;
    [SerializeField] private Button cookingToolButton;
    [SerializeField] private TMP_Text cookingToolButtonText;
    [SerializeField] private Button closeButton;

    private readonly NpcServicePause servicePause = new NpcServicePause();
    private int openedFrame;
    public bool IsOpen => panel != null && panel.activeSelf;

    private void Awake()
    {
        if (moneyManager == null)
        {
            moneyManager = FindAnyObjectByType<MoneyManager>();
        }

        if (expansionManager == null)
        {
            expansionManager = FindAnyObjectByType<StoreExpansionManager>();
        }

        BuildContractUI();
        expandButton?.onClick.AddListener(ExpandStore);
        tableButton?.onClick.AddListener(PurchaseTable);
        cookingToolButton?.onClick.AddListener(PurchaseCookingTool);
        closeButton?.onClick.AddListener(Close);

        if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    private void OnEnable()
    {
        if (moneyManager != null)
        {
            moneyManager.MoneyChanged += HandleMoneyChanged;
        }

        if (expansionManager != null)
        {
            expansionManager.StateChanged += Refresh;
        }

        Refresh();
    }

    private void OnDisable()
    {
        Close();
        if (moneyManager != null)
        {
            moneyManager.MoneyChanged -= HandleMoneyChanged;
        }

        if (expansionManager != null)
        {
            expansionManager.StateChanged -= Refresh;
        }
    }

    private void Update()
    {
        if (!IsOpen || openedFrame == Time.frameCount || UnityEngine.InputSystem.Keyboard.current == null ||
            !UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (expansionReview != null && expansionReview.IsOpen) expansionReview.Close();
        else Close();
    }

    public void Open() => OpenPage(false);

    internal void OpenSupplies() => OpenPage(true);

    private void OpenPage(bool supplies)
    {
        if (panel == null)
        {
            return;
        }

        if (IsOpen || !servicePause.TryAcquire()) return;
        panel.SetActive(true);
        ShowPage(supplies);
        openedFrame = Time.frameCount;
        if (expansionManager != null && (expansionManager.RelocationCount > 0 || expansionManager.SkippedExpansionTiles > 0))
            SetStatus($"인테리어에서 재배치 가구 {expansionManager.RelocationCount}개와 적용할 수 없었던 타일 {expansionManager.SkippedExpansionTiles}칸을 확인할 수 있습니다.");
        else if (!showingSupplies && expansionManager != null && expansionManager.CanDeliverDish)
            SetStatus("납품할 요리를 손에 들어 주세요.");
        Refresh();
    }

    public void Close()
    {
        expansionReview?.Close();
        if (panel != null)
        {
            panel.SetActive(false);
        }
        servicePause.Release();
    }

    public void Toggle()
    {
        if (panel != null && panel.activeSelf)
        {
            Close();
            return;
        }

        Open();
    }

    private void ExpandStore()
    {
        if (expansionManager == null)
        {
            SetStatus("가게 확장 관리자를 찾을 수 없습니다.");
            return;
        }

        expansionManager.TryExpandStore(out string message);
        SetStatus(message);
        Refresh();
    }

    private void PurchaseTable()
    {
        if (expansionManager == null)
        {
            SetStatus("가게 확장 관리자를 찾을 수 없습니다.");
            return;
        }

        expansionManager.TryPurchaseNextTable(out string message);
        SetStatus(message);
        Refresh();
    }

    private void PurchaseCookingTool()
    {
        if (expansionManager == null)
        {
            SetStatus("가게 확장 관리자를 찾을 수 없습니다.");
            return;
        }

        expansionManager.TryPurchaseNextCookingTool(out string message);
        SetStatus(message);
        Refresh();
    }

    private void HandleMoneyChanged(int value)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (moneyText != null)
        {
            int money = moneyManager != null ? moneyManager.CurrentMoney : 0;
            moneyText.text = $"보유 금액: {money:N0}원";
        }

        if (expansionManager == null)
        {
            return;
        }

        if (stageText != null)
        {
            stageText.text = $"가게 단계: {expansionManager.CurrentStage}단계";
        }

        if (tableText != null)
        {
            tableText.text = $"테이블: {expansionManager.PurchasedTableCount}/{expansionManager.CurrentTableCapacity}";
        }

        if (cookingToolText != null)
        {
            cookingToolText.text =
                $"조리 도구 {expansionManager.PurchasedCookingToolCount}/{expansionManager.CookingToolCount}종";
        }

        if (expandButton != null)
        {
            expandButton.interactable = expansionManager.CanRequestExpansion;
        }

        if (expandButtonText != null)
        {
            expandButtonText.text = expansionManager.IsMaxStage ? "최대 증축 완료"
                : expansionManager.IsConstructionPending ? "공사 중 · 다음 게임 날짜에 완료"
                : $"증축 신청 ({expansionManager.GetNextExpansionCost():N0}원)";
        }

        if (contractText != null) contractText.text = expansionManager.GetExpansionDescription();
        if (requestHint != null) requestHint.text = expansionManager.GetExpansionRequestHint();
        if (deliveryButton != null) deliveryButton.interactable = expansionManager.CanDeliverDish;
        if (previewButton != null) previewButton.interactable = !expansionManager.IsMaxStage;
        if (recipesButton != null) recipesButton.interactable = expansionManager.CanDeliverDish;

        bool canBuyTable = expansionManager.TryGetNextTablePrice(out int tablePrice);

        if (tableButton != null)
        {
            tableButton.interactable = canBuyTable && !FirstDayTutorial.BuyingBasics;
        }

        if (tableButtonText != null)
        {
            var nextTable = expansionManager.ActiveLayout?.GetTableRoot(expansionManager.PurchasedTableCount);
            int seatCount = nextTable != null ? nextTable.GetComponentsInChildren<TableSlot>(true).Length : 1;
            tableButtonText.text = FirstDayTutorial.BuyingBasics ? "기본 설비 구매 후 이용" : canBuyTable
                ? $"{seatCount}인 테이블 구매 ({tablePrice:N0}원)"
                : "현재 단계 테이블 구매 완료";
        }


        bool hasNextTool = expansionManager.TryGetNextCookingToolInfo(
            out string toolName,
            out int toolPrice,
            out _,
            out _
        );

        string toolRequirements = expansionManager.GetCookingToolPurchaseRequirements(expansionManager.NextCookingToolIndex);
        if (cookingToolButton != null)
        {
            cookingToolButton.interactable = hasNextTool && string.IsNullOrEmpty(toolRequirements);
        }

        if (cookingToolButtonText != null)
        {
            cookingToolButtonText.enableAutoSizing = true;
            cookingToolButtonText.fontSizeMin = 12f;
            cookingToolButtonText.fontSizeMax = 22f;
            if (!hasNextTool)
            {
                cookingToolButtonText.text = "기본 설비 구매 완료";
            }
            else if (!string.IsNullOrEmpty(toolRequirements))
            {
                cookingToolButtonText.text = $"{toolName}\n{toolRequirements}";
            }
            else
            {
                cookingToolButtonText.text = FirstDayTutorial.BuyingBasics
                    ? $"[필수] {toolName} 구매 ({toolPrice:N0}원)" : $"{toolName} 구매 ({toolPrice:N0}원)";
            }
        }
        RefreshExtraTools();
        RefreshStaffPage();
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
    }
}
