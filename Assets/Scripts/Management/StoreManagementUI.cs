using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StoreManagementUI : MonoBehaviour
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
        if (moneyManager != null)
        {
            moneyManager.MoneyChanged -= HandleMoneyChanged;
        }

        if (expansionManager != null)
        {
            expansionManager.StateChanged -= Refresh;
        }
    }

    public void Open()
    {
        if (panel == null)
        {
            return;
        }

        panel.SetActive(true);
        SetStatus("원하는 항목을 선택하세요.");
        Refresh();
    }

    public void Close()
    {
        if (panel != null)
        {
            panel.SetActive(false);
        }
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
                $"조리 도구: {expansionManager.PurchasedCookingToolCount}/{expansionManager.CookingToolCount}";
        }

        if (expandButton != null)
        {
            expandButton.interactable = !expansionManager.IsMaxStage;
        }

        if (expandButtonText != null)
        {
            expandButtonText.text = expansionManager.IsMaxStage
                ? "최대 확장 완료"
                : $"가게 확장 ({expansionManager.GetNextExpansionCost():N0}원)";
        }

        bool canBuyTable = expansionManager.TryGetNextTablePrice(out int tablePrice);

        if (tableButton != null)
        {
            tableButton.interactable = canBuyTable;
        }

        if (tableButtonText != null)
        {
            tableButtonText.text = canBuyTable
                ? $"테이블 구매 ({tablePrice:N0}원)"
                : "현재 단계 테이블 구매 완료";
        }


        bool hasNextTool = expansionManager.TryGetNextCookingToolInfo(
            out string toolName,
            out int toolPrice,
            out int requiredStage,
            out bool stageUnlocked
        );

        if (cookingToolButton != null)
        {
            cookingToolButton.interactable = hasNextTool && stageUnlocked;
        }

        if (cookingToolButtonText != null)
        {
            if (!hasNextTool)
            {
                cookingToolButtonText.text = "모든 조리 도구 구매 완료";
            }
            else if (!stageUnlocked)
            {
                cookingToolButtonText.text = $"{toolName} (가게 {requiredStage}단계 필요)";
            }
            else
            {
                cookingToolButtonText.text = $"{toolName} 구매 ({toolPrice:N0}원)";
            }
        }
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }
    }
}
