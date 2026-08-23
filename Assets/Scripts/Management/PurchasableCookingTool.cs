using System;
using UnityEngine;

[Serializable]
public class PurchasableCookingTool
{
    [SerializeField] private string displayName = "조리 도구";
    [SerializeField] private GameObject toolRoot;
    [Min(0)]
    [SerializeField] private int price;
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
