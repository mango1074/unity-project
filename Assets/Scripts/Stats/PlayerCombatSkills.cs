using System;
using UnityEngine;

public enum CombatSkillReward { None = 0, HeavyAttack = 1, ChainThrow = 3 }

[Serializable]
public sealed class CombatSkillSaveData
{
    public bool heavyAttack, chainThrow;
    public bool slamWave; // 이전 개발 중 저장의 보스 보상을 강공격으로 읽기 위한 호환 필드.
}

/// 탐험으로 습득하는 액티브 기술. 스탯 투자 패시브 및 사망 시 떨어지는 아이템과 별개로 저장한다.
[DisallowMultipleComponent]
public sealed class PlayerCombatSkills : MonoBehaviour
{
    [Header("모아 베기")]
    [Min(0.1f)] public float heavyChargeTime = 0.65f;
    [Tooltip("강공격 후 기존 공격 간격에 더하는 대기 시간입니다. 충전 시간과 짧게 누르는 일반 공격에는 영향을 주지 않습니다.")]
    [Min(0f)] public float heavyExtraRecoveryTime = 1f;
    [Min(1f)] public float heavyDamageMultiplier = 2.5f;
    [Min(0.5f)] public float heavyRange = 3f;
    [Range(10f, 90f)] public float heavyHalfAngle = 80f;
    [Tooltip("좌클릭을 눌러 모으는 동안의 걷기 속도 배율. 놓거나 취소하면 바로 복구합니다.")]
    [Range(0.1f, 1f)] public float heavyChargeMoveMultiplier = 0.7f;
    [Header("연쇄 투척")]
    [Min(0.1f)] public float throwChargeTime = 0.9f;
    [Tooltip("연쇄 투척 첫 타격과 도형 폭발에 적용할 근접 공격력 배율입니다. 스킬 공격력은 따로 한 번 더합니다.")]
    [Min(0f)] public float chainMeleeMultiplier = 1.5f;
    [Range(0, 10)] public int extraBounces = 5;
    [Min(0.5f)] public float bounceRange = 5f;
    [Range(0.1f, 1f)] public float bounceDamageRetention = 0.85f;
    [Min(0f)] public float chainCooldown = 4f;
    [Tooltip("도형 폭발 시 연쇄 투척의 첫 타격 피해에 더하는 기본 피해입니다.")]
    [Min(0f)] public float chainPolygonDamage = 15f;
    [Tooltip("서로 다른 적을 3마리보다 더 맞히면 6마리까지 한 마리마다 더할 피해 비율입니다.")]
    [Min(0f)] public float chainPolygonBonusPerHit = 0.2f;

    public float CurrentHeavyDamage => SkillDamage(heavyDamageMultiplier);
    public float CurrentChainDamage => SkillDamage(chainMeleeMultiplier);

    private float SkillDamage(float meleeMultiplier)
    {
        var stats = GetComponent<PlayerStats>();
        var values = stats != null ? stats.Current : StatValues.Default;
        return values.meleeDamage * Mathf.Max(0f, meleeMultiplier) + values.skillDamage;
    }

    public static float PolygonMultiplier(int uniqueHits, float bonusPerHit) =>
        uniqueHits < 3 ? 0f : 1f + Mathf.Min(uniqueHits - 3, 3) * Mathf.Max(0f, bonusPerHit);

    [Tooltip("타격 지점들의 중심을 기준으로 도형과 피해 범위를 함께 확대합니다.")]
    [Min(1f)] public float chainPolygonScale = 2f;
    [Min(0f)] public float chainPolygonStunDuration = 1f;
    [Header("Charge Rings")]
    [Tooltip("발 위치를 기준으로 충전 원의 높이를 조정합니다.")]
    public float chargeRingYOffset = -0.18f;

    // 실제 보스 보상만 보관한다. 테스트 옵션은 사용 가능 여부에만 적용한다.
    private bool heavyAttackEarned, chainThrowEarned;
    private GameplayTestSettings testSettings;
    private bool TestSkillsEnabled
    {
        get
        {
            if (testSettings == null) testSettings = GameplayTestSettings.Current;
            return testSettings != null && testSettings.enableTestSkills;
        }
    }
    public bool HeavyAttackUnlocked => heavyAttackEarned || TestSkillsEnabled;
    public bool ChainThrowUnlocked => chainThrowEarned || TestSkillsEnabled;
    public float ChainCooldownRemaining => Mathf.Max(0f, nextChainAt - Time.time);
    public string Notice { get; private set; }
    public float NoticeUntil { get; private set; }
    private float nextChainAt;

    public static PlayerCombatSkills Current => PlayerProgression.Current != null
        ? PlayerProgression.Current.Combat : null;

    public bool Unlock(CombatSkillReward reward)
    {
        switch (reward)
        {
            case CombatSkillReward.HeavyAttack:
                if (heavyAttackEarned) return false;
                heavyAttackEarned = true;
                ShowNotice("모아 베기 습득!\n좌클릭을 길게 눌렀다 놓아 보세요.");
                break;
            case CombatSkillReward.ChainThrow:
                if (chainThrowEarned) return false;
                chainThrowEarned = true;
                ShowNotice("연쇄 투척 습득!\n우클릭 충전 후 놓으면 최대 5회 튕깁니다.");
                break;
            default: return false;
        }
        Sfx.Play(SfxId.RecipeLearn);
        return true;
    }

    public void ShowNotice(string text)
    {
        Notice = text;
        NoticeUntil = Time.unscaledTime + 8f;
    }

    internal bool TryUseChain()
    {
        if (!ChainThrowUnlocked || ChainCooldownRemaining > 0f) return false;
        nextChainAt = Time.time + chainCooldown;
        return true;
    }

    // 쿨타임 전에 누르고 있었던 시간은 충전에 포함하지 않는다.
    internal float GetThrowChargeProgress(float holdStartedAt) => ChainThrowUnlocked
        ? Mathf.Clamp01((Time.time - Mathf.Max(holdStartedAt, nextChainAt)) / Mathf.Max(0.1f, throwChargeTime)) : 0f;

    public CombatSkillSaveData Capture() => new CombatSkillSaveData
    { heavyAttack = heavyAttackEarned, chainThrow = chainThrowEarned };

    public void Restore(CombatSkillSaveData data)
    {
        heavyAttackEarned = data != null && (data.heavyAttack || data.slamWave);
        chainThrowEarned = data != null && data.chainThrow;
        nextChainAt = 0f;
        Notice = null;
    }

    private void Start()
    {
        if (GetComponent<CombatSkillHUD>() == null) gameObject.AddComponent<CombatSkillHUD>();
        if (GetComponent<CombatChargeAura>() == null) gameObject.AddComponent<CombatChargeAura>();
    }
}
