using System;
using UnityEngine;

[Serializable]
public class PurchasableCookingTool
{
    [SerializeField] private string displayName = "조리 도구";
    [SerializeField] private GameObject toolRoot;
    [Min(0)]
    [SerializeField] private int price;
    [Tooltip("강화 가격 계산 기준. 0일 때만 구매 가격을 따릅니다.")]
    [Min(0)] [SerializeField] private int upgradeBasePrice;
    public int UpgradeBasePrice => upgradeBasePrice > 0 ? upgradeBasePrice : Price;
    [Min(1)]
    [SerializeField] private int requiredStage = 1;

    public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? "조리 도구" : displayName;
    public GameObject ToolRoot => toolRoot;
    public int Price => Mathf.Max(0, price);
    public int RequiredStage => Mathf.Max(1, requiredStage);

    public void SetUnlocked(bool unlocked)
    {
        if (toolRoot != null)
        {
            toolRoot.SetActive(unlocked);
        }
    }
}
