using System;
using UnityEngine;

public enum InvestableStat
{
    MeleeAttack,
    Defence,
    MaxHealth,
    SkillAttack = 3, // 기존 투척 공격력에 투자한 저장 데이터의 인덱스를 유지한다.
    Cooking,
    Management,
    Gathering
}

[RequireComponent(typeof(PlayerStats))]
[DisallowMultipleComponent]
public class PlayerProgression : MonoBehaviour
{
    public const int SkillMilestone = 10;
    public const int MaxStatPoints = 50;
    public const int MaxCookingPoints = MaxStatPoints;
    public const int StatCount = 7;

    [SerializeField, Range(0f, 1f)] private float pointChancePerKill = 0.15f;
    [SerializeField, Range(0f, 1f)] private float pointChancePerSuccessfulDish = 0.1f;
    [SerializeField, Min(1)] private int guaranteedAfterFailures = 8;
    [SerializeField, Min(0)] private int startingPoints;

    private readonly int[] invested = new int[StatCount];
    private readonly int[,] choices = new int[StatCount, 5];
    private readonly bool[] learnedSkills = new bool[Enum.GetValues(typeof(PlayerSkill)).Length];
    private PlayerStats stats;
    private int consecutiveFailures;

    public int AvailablePoints { get; private set; }
    public int ConsecutiveFailures => consecutiveFailures;
    public int CookingPoints => invested[(int)InvestableStat.Cooking];
    public int GatheringPoints => invested[(int)InvestableStat.Gathering];
    public GatheringStats Gathering => new GatheringStats(GatheringPoints)
        .WithEquipment(EquipmentManager.CurrentUtility)
        .WithSleepFatigue(TimeManager.Instance?.SleepFatigueStatus.PenaltyPercent ?? 0);
    public float CookingQualityBonus => GetBonus(InvestableStat.Cooking, CookingPoints);
    public float ManagementDiscount => GetBonus(InvestableStat.Management, GetInvested(InvestableStat.Management)) / 100f;
    public PlayerSkillEffects Skills { get; private set; }
    public PlayerCombatSkills Combat { get; private set; }
    public static PlayerProgression Current => Manager.Instance != null && Manager.Instance.player != null
        ? Manager.Instance.player.GetComponent<PlayerProgression>() : null;
    public event Action Changed;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
        Combat = GetComponent<PlayerCombatSkills>() ?? gameObject.AddComponent<PlayerCombatSkills>();
        AvailablePoints = startingPoints;
        for (int s = 0; s < StatCount; s++)
            for (int tier = 0; tier < 5; tier++) choices[s, tier] = -1;
        Skills = new PlayerSkillEffects(this, GetComponent<PlayerHealth>());
    }

    private void Start() => ApplyBonuses();
    public ProgressionSaveData CaptureProgression()
    {
        var data = new ProgressionSaveData { availablePoints = AvailablePoints, consecutiveFailures = consecutiveFailures };
        Array.Copy(invested, data.invested, StatCount);
        for (int s = 0; s < StatCount; s++)
            for (int tier = 0; tier < 5; tier++) data.choices[s * 5 + tier] = choices[s, tier];
        return data;
    }

    public void RestoreProgression(ProgressionSaveData data)
    {
        if (data == null || !data.HasSupportedLayout)
            throw new ArgumentException("지원하지 않는 스탯 저장 형식입니다.", nameof(data));
        AvailablePoints = data.availablePoints;
        consecutiveFailures = data.consecutiveFailures;
        Array.Clear(invested, 0, invested.Length);
        Array.Copy(data.invested, invested, Math.Min(data.invested.Length, StatCount));
        Array.Clear(learnedSkills, 0, learnedSkills.Length);
        for (int s = 0; s < StatCount; s++)
            for (int tier = 0; tier < 5; tier++)
            {
                int index = s * 5 + tier;
                int option = index < data.choices.Length ? data.choices[index] : -1;
                choices[s, tier] = option;
                if (option >= 0)
                    learnedSkills[(int)PlayerSkillCatalog.GetDefinitions((InvestableStat)s)[tier * 2 + option].Id] = true;
            }
        ApplyBonuses();
        Changed?.Invoke();
    }
    private void Update() => Skills.Tick(Time.deltaTime);

    public int GetInvested(InvestableStat stat) => IsValid(stat) ? invested[(int)stat] : 0;

    public bool CanInvest(InvestableStat stat)
    {
        return Application.isPlaying && AvailablePoints > 0 && IsValid(stat) && GetInvested(stat) < MaxStatPoints;
    }

    // 누적 보너스 곡선입니다. 다음 한 점의 증가량이 뒤로 갈수록 커집니다.
    public static float GetBonus(InvestableStat stat, int points)
    {
        float n = Mathf.Clamp(points, 0, MaxStatPoints);
        float rate = n * (n + 10f) / 3000f;
        switch (stat)
        {
            case InvestableStat.MeleeAttack: return 50f * rate;
            case InvestableStat.SkillAttack: return 30f * rate;
            case InvestableStat.MaxHealth: return 250f * rate;
            case InvestableStat.Defence: return 25f * rate;
            case InvestableStat.Cooking: return 20f * rate;
            case InvestableStat.Management: return 10f * rate;
            case InvestableStat.Gathering: return 50f * rate;
            default: return 0;
        }
    }

    public bool TryInvest(InvestableStat stat)
    {
        if (!CanInvest(stat)) return false;

        float previousHealth = stats.Current.maxHealth;
        invested[(int)stat]++;
        AvailablePoints--;
        ApplyBonuses();
        if (stat == InvestableStat.MaxHealth)
            GetComponent<PlayerHealth>()?.Heal(stats.Current.maxHealth - previousHealth, false);
        Changed?.Invoke();
        return true;
    }

    public bool OnEnemyDefeated()
    {
        if (!Application.isPlaying) return false;
        Skills.OnEnemyDefeated();

        if (consecutiveFailures >= guaranteedAfterFailures || UnityEngine.Random.value < pointChancePerKill)
        {
            consecutiveFailures = 0;
            AddPoints(1);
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

        AddPoints(1);
        return true;
    }

    [ContextMenu("Test/Add 5 Stat Points")]
    private void AddTestPoints()
    {
        AddPoints(5);
    }

    [ContextMenu("Test/Add 50 Stat Points")]
    private void AddManyTestPoints() => AddPoints(50);

    public void AddPoints(int amount)
    {
        if (!Application.isPlaying || amount <= 0) return;
        AvailablePoints += Mathf.Min(amount, int.MaxValue - AvailablePoints);
        Changed?.Invoke();
    }

    public int GetSkillChoice(InvestableStat stat, int tier) =>
        IsValid(stat) && tier >= 0 && tier < 5 ? choices[(int)stat, tier] : -1;

    public bool CanChooseSkill(InvestableStat stat, int tier) => IsValid(stat) && tier >= 0 && tier < 5 &&
        PlayerSkillCatalog.HasSkills(stat) && GetInvested(stat) >= (tier + 1) * SkillMilestone &&
        GetSkillChoice(stat, tier) == -1;

    public bool TryChooseSkill(InvestableStat stat, int tier, int option)
    {
        if (!Application.isPlaying || option < 0 || option > 1 || !CanChooseSkill(stat, tier)) return false;
        choices[(int)stat, tier] = option;
        learnedSkills[(int)PlayerSkillCatalog.GetDefinitions(stat)[tier * 2 + option].Id] = true;
        Changed?.Invoke();
        return true;
    }

    public bool HasSkill(PlayerSkill skill)
    {
        if (skill == PlayerSkill.DoublePlateTray)
            return GetInvested(InvestableStat.Management) >= PlayerSkillCatalog.DoublePlateTrayPoints;
        int index = (int)skill;
        return index >= 0 && index < learnedSkills.Length && learnedSkills[index];
    }

    private void ApplyBonuses()
    {
        stats.SetAllocatedBonus(new StatValues
        {
            meleeDamage = GetBonus(InvestableStat.MeleeAttack, GetInvested(InvestableStat.MeleeAttack)),
            defence = GetBonus(InvestableStat.Defence, GetInvested(InvestableStat.Defence)),
            maxHealth = GetBonus(InvestableStat.MaxHealth, GetInvested(InvestableStat.MaxHealth)),
            skillDamage = GetBonus(InvestableStat.SkillAttack, GetInvested(InvestableStat.SkillAttack))
        });
    }

    private static bool IsValid(InvestableStat stat) => (int)stat >= 0 && (int)stat < StatCount;
}

