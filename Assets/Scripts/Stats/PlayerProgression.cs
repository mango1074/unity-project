using System;
using UnityEngine;

public enum InvestableStat
{
    MeleeAttack,
    Defence,
    MaxHealth,
    ThrowAttack,
    Cooking
}

[RequireComponent(typeof(PlayerStats))]
[DisallowMultipleComponent]
public class PlayerProgression : MonoBehaviour
{
    public const int SkillMilestone = 5;
    public const int MaxCookingPoints = 20;

    [SerializeField, Range(0f, 1f)] private float pointChancePerKill = 0.15f;
    [SerializeField, Range(0f, 1f)] private float pointChancePerSuccessfulDish = 0.1f;
    [SerializeField, Min(1)] private int guaranteedAfterFailures = 8;
    [SerializeField, Min(0)] private int startingPoints;

    private readonly int[] invested = new int[5];
    private PlayerStats stats;
    private int consecutiveFailures;

    public int AvailablePoints { get; private set; }
    public int ConsecutiveFailures => consecutiveFailures;
    public int CookingPoints => invested[(int)InvestableStat.Cooking];
    public event Action Changed;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
        AvailablePoints = startingPoints;
    }

    private void Start() => ApplyBonuses();

    public int GetInvested(InvestableStat stat) => IsValid(stat) ? invested[(int)stat] : 0;

    public bool CanInvest(InvestableStat stat)
    {
        if (AvailablePoints <= 0 || !IsValid(stat)) return false;
        if (stat == InvestableStat.Cooking) return CookingPoints < MaxCookingPoints;
        if (stat == InvestableStat.Defence)
            return stats.BaseValues.defence + invested[(int)InvestableStat.Defence] * 2f < 80f;
        return true;
    }

    public bool TryInvest(InvestableStat stat)
    {
        if (!CanInvest(stat)) return false;

        invested[(int)stat]++;
        AvailablePoints--;
        ApplyBonuses();
        if (stat == InvestableStat.MaxHealth)
            GetComponent<PlayerHealth>()?.Heal(5f);
        Changed?.Invoke();
        return true;
    }

    public bool OnEnemyDefeated()
    {
        if (!Application.isPlaying) return false;

        if (consecutiveFailures >= guaranteedAfterFailures || UnityEngine.Random.value < pointChancePerKill)
        {
            consecutiveFailures = 0;
            AvailablePoints++;
            Changed?.Invoke();
            return true;
        }

        consecutiveFailures++;
        Changed?.Invoke();
        return false;
    }

    public bool OnCookingSucceeded()
    {
        if (!Application.isPlaying || UnityEngine.Random.value >= pointChancePerSuccessfulDish)
            return false;

        AvailablePoints++;
        Changed?.Invoke();
        return true;
    }

    [ContextMenu("Test/Add 5 Stat Points")]
    private void AddTestPoints()
    {
        if (!Application.isPlaying) return;
        AvailablePoints += 5;
        Changed?.Invoke();
    }

    private void ApplyBonuses()
    {
        stats.SetAllocatedBonus(new StatValues
        {
            meleeDamage = invested[(int)InvestableStat.MeleeAttack],
            defence = invested[(int)InvestableStat.Defence] * 2f,
            maxHealth = invested[(int)InvestableStat.MaxHealth] * 5f,
            throwDamage = invested[(int)InvestableStat.ThrowAttack]
        });
    }

    private static bool IsValid(InvestableStat stat) => (int)stat >= 0 && (int)stat < 5;
}
