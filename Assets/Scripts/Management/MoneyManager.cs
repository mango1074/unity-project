using System;
using UnityEngine;

public class MoneyManager : MonoBehaviour
{
    public static MoneyManager Instance { get; private set; }

    [Header("Money")]
    [Min(0)]
    [SerializeField] private int startingMoney;

    private int currentMoney;

    public int CurrentMoney => currentMoney;

    public event Action<int> MoneyChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        currentMoney = Mathf.Max(0, startingMoney);
    }

    public void AddMoney(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        currentMoney += amount;
        MoneyChanged?.Invoke(currentMoney);
    }

    public void RestoreMoney(int amount)
    {
        currentMoney = Mathf.Max(0, amount);
        MoneyChanged?.Invoke(currentMoney);
    }

    public bool CanAfford(int amount)
    {
        return amount >= 0 && currentMoney >= amount;
    }

    public bool TrySpendMoney(int amount)
    {
        if (amount < 0 || !CanAfford(amount))
        {
            return false;
        }

        currentMoney -= amount;
        MoneyChanged?.Invoke(currentMoney);
        return true;
    }

    [ContextMenu("Test/Add 5000 Money")]
    private void AddTestMoney()
    {
        AddMoney(5000);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
