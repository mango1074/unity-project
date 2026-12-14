using System;
using UnityEngine;

[DisallowMultipleComponent]
public class CookingToolUpgradeManager : MonoBehaviour
{
    public const int MaxLevel = 3;
    public static CookingToolUpgradeManager Instance { get; private set; }

    [SerializeField] private StoreExpansionManager expansionManager;
    [SerializeField] private MoneyManager moneyManager;

    private int[] levels;
    public event Action Changed;

    private void Awake()
    {
        Instance = this;
        if (expansionManager == null) expansionManager = FindAnyObjectByType<StoreExpansionManager>();
        if (moneyManager == null) moneyManager = FindAnyObjectByType<MoneyManager>();
        levels = new int[expansionManager != null ? expansionManager.CookingToolCount : 0];
    }

    public int GetLevel(int index) => index >= 0 && index < levels.Length ? levels[index] : 0;

    public void RestoreLevels(int[] savedLevels)
    {
        for (int i = 0; i < levels.Length; i++) levels[i] = Mathf.Clamp(savedLevels[i], 0, MaxLevel);
        Changed?.Invoke();
    }

    public int GetLevel(Component station)
    {
        if (station == null || expansionManager == null) return 0;
        for (int i = 0; i < levels.Length; i++)
        {
            GameObject root = expansionManager.GetCookingTool(i)?.ToolRoot;
            if (root != null && station.transform.IsChildOf(root.transform)) return levels[i];
        }
        return GetLevel(expansionManager.GetTestCookingToolIndex(station.transform));
    }

    internal static int UpgradePrice(int basePrice, int nextLevel)
    {
        int percent = nextLevel switch { 1 => 60, 2 => 120, 3 => 200, _ => 0 };
        return (Mathf.Max(1, basePrice) * percent + 99) / 100;
    }

    public bool TryGetNextCost(int index, out int cost)
    {
        cost = 0;
        if (expansionManager == null || !expansionManager.IsCookingToolPurchased(index) ||
            GetLevel(index) >= MaxLevel) return false;

        PurchasableCookingTool tool = expansionManager.GetCookingTool(index);
        int nextLevel = GetLevel(index) + 1;
        int baseCost = UpgradePrice(tool.UpgradeBasePrice, nextLevel);
        cost = PlayerProgression.Current?.Skills?.GetCost(baseCost, StorePurchaseKind.Upgrade, nextLevel) ?? baseCost;
        return true;
    }

    public bool TryUpgrade(int index, out string message)
    {
        if (expansionManager == null || expansionManager.GetCookingTool(index) == null)
        {
            message = "조리 도구를 찾을 수 없습니다.";
            return false;
        }

        PurchasableCookingTool tool = expansionManager.GetCookingTool(index);
        if (!expansionManager.IsCookingToolPurchased(index))
        {
            message = $"{tool.DisplayName}을 먼저 구매해야 합니다.";
            return false;
        }

        if (GetLevel(index) >= MaxLevel)
        {
            message = $"{tool.DisplayName}은 이미 최대 강화 단계입니다.";
            return false;
        }

        TryGetNextCost(index, out int cost);
        if (moneyManager == null || !moneyManager.TrySpendMoney(cost))
        {
            message = $"{tool.DisplayName} 강화에 {cost:N0}원이 필요합니다.";
            return false;
        }

        PlayerProgression.Current?.Skills?.PurchaseCompleted(
            UpgradePrice(tool.UpgradeBasePrice, levels[index] + 1), StorePurchaseKind.Upgrade, levels[index] + 1);
        levels[index]++;
        message = $"{tool.DisplayName} {levels[index]}단계 강화 완료!";
        Changed?.Invoke();
        return true;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
