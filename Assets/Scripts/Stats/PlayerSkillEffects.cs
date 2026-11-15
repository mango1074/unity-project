using System.Collections.Generic;
using UnityEngine;

public enum StorePurchaseKind { Expansion, Table, CookingTool, Upgrade }

// 별도 컴포넌트 없이 PlayerProgression이 이번 Play의 스킬 상태를 보관합니다.
public sealed class PlayerSkillEffects
{
    private readonly PlayerProgression owner;
    private readonly PlayerHealth health;
    private readonly HashSet<string> recipeRotation = new HashSet<string>();
    private float lastHit = float.NegativeInfinity;
    private float invincibleUntil, graceReady, fortressReady, bastionReady, emergencyReady;
    private float battleRecoveryUntil, echoUntil, stationarySince;
    private Vector2 lastPosition;
    private bool secondLifeUsed;
    private string previousRecipe;
    private int repeatCount, cookingCount, tablePurchases, saleCount;
    private bool previousLowGrade;
    private int expansionCredit, upgradeCredit, expansionInvestment;

    public float Shield { get; private set; }
    public int ExpansionCredit => expansionCredit;
    public int UpgradeCredit => upgradeCredit;
    public int ExpansionInvestment => expansionInvestment;
    public string CookingStatus => $"같은 레시피 {repeatCount}회 / 연속 종류 {recipeRotation.Count}";

    public PlayerSkillEffects(PlayerProgression owner, PlayerHealth health)
    {
        this.owner = owner;
        this.health = health;
        lastPosition = owner.transform.position;
        stationarySince = Time.time;
    }

    private bool Has(PlayerSkill skill) => owner.HasSkill(skill);
    public SkillEffectsSaveData CaptureState()
    {
        float now = Time.time;
        return new SkillEffectsSaveData
        {
            shield = Shield, hasBeenHit = !float.IsNegativeInfinity(lastHit),
            sinceLastHit = float.IsNegativeInfinity(lastHit) ? 0 : Mathf.Max(0, now - lastHit),
            stationaryElapsed = Mathf.Max(0, now - stationarySince), secondLifeUsed = secondLifeUsed,
            remaining = new[] { Mathf.Max(0, invincibleUntil - now), Mathf.Max(0, graceReady - now),
                Mathf.Max(0, fortressReady - now), Mathf.Max(0, bastionReady - now),
                Mathf.Max(0, emergencyReady - now), Mathf.Max(0, battleRecoveryUntil - now), Mathf.Max(0, echoUntil - now) },
            previousRecipe = previousRecipe, recipeRotation = new List<string>(recipeRotation),
            repeatCount = repeatCount, cookingCount = cookingCount, tablePurchases = tablePurchases,
            saleCount = saleCount, previousLowGrade = previousLowGrade, expansionCredit = expansionCredit,
            upgradeCredit = upgradeCredit, expansionInvestment = expansionInvestment
        };
    }

    public void RestoreState(SkillEffectsSaveData data)
    {
        float now = Time.time;
        Shield = Mathf.Clamp(data.shield, 0, health.Maximum * 0.35f);
        lastHit = data.hasBeenHit ? now - data.sinceLastHit : float.NegativeInfinity;
        stationarySince = now - data.stationaryElapsed;
        lastPosition = owner.transform.position;
        invincibleUntil = now + data.remaining[0]; graceReady = now + data.remaining[1];
        fortressReady = now + data.remaining[2]; bastionReady = now + data.remaining[3];
        emergencyReady = now + data.remaining[4]; battleRecoveryUntil = now + data.remaining[5]; echoUntil = now + data.remaining[6];
        secondLifeUsed = data.secondLifeUsed; previousLowGrade = data.previousLowGrade;
        previousRecipe = data.previousRecipe;
        recipeRotation.Clear();
        foreach (string id in data.recipeRotation) recipeRotation.Add(id);
        repeatCount = data.repeatCount; cookingCount = data.cookingCount;
        tablePurchases = data.tablePurchases; saleCount = data.saleCount;
        expansionCredit = data.expansionCredit; upgradeCredit = data.upgradeCredit; expansionInvestment = data.expansionInvestment;
    }
    private bool LowHealth => health != null && health.Current <= health.Maximum * 0.3f;

    public void Tick(float deltaTime)
    {
        Vector2 position = owner.transform.position;
        if ((position - lastPosition).sqrMagnitude > 0.0001f) stationarySince = Time.time;
        lastPosition = position;
        if (health == null || health.IsDead || deltaTime <= 0) return;
        Shield = Mathf.Min(Shield, health.Maximum * 0.35f);
        float safeTime = Time.time - lastHit;
        if (safeTime >= 6 && Has(PlayerSkill.RestBarrier))
            Shield = Mathf.Max(Shield, health.Maximum * 0.08f);
        if (safeTime >= 4 && Has(PlayerSkill.RepairBarrier))
            AddShield(health.Maximum * 0.02f * deltaTime);
        float recoveryRate = 0;
        if (safeTime >= 6 && Has(PlayerSkill.RestRecovery)) recoveryRate += 0.01f;
        if (Time.time < battleRecoveryUntil && Has(PlayerSkill.BattleRecovery)) recoveryRate += 0.006f;
        if (Time.time < echoUntil && Has(PlayerSkill.RecoveryEcho)) recoveryRate += 0.02f;
        if (safeTime >= 6 && Has(PlayerSkill.EternalRecovery)) recoveryRate += 0.04f;
        if (recoveryRate > 0)
            Recover(health.Maximum * recoveryRate * deltaTime, Has(PlayerSkill.EternalRecovery));
    }

    public void AddShield(float amount)
    {
        if (health == null || health.IsDead || amount <= 0) return;
        Shield = Mathf.Min(health.Maximum * 0.35f, Shield + amount);
    }

    // 방어율 적용 후의 피해를 받아 기존 방어율이 두 번 적용되지 않게 합니다.
    public float ModifyDamage(float damage)
    {
        if (health == null || health.IsDead || damage <= 0) return damage;
        if (Time.time < invincibleUntil) return 0;
        if (Has(PlayerSkill.HeavyGuard) && damage >= health.Maximum * 0.15f) damage *= 0.75f;
        if (Has(PlayerSkill.FirmStance) && Time.time - stationarySince >= 1) damage *= 0.85f;
        if (Has(PlayerSkill.AdaptiveGuard) && Time.time - lastHit <= 2) damage *= 0.8f;
        lastHit = Time.time;
        if (Has(PlayerSkill.ImpactGrace) && Time.time >= graceReady)
        {
            invincibleUntil = Time.time + 0.4f;
            graceReady = Time.time + 8;
        }
        if (Shield > 0)
        {
            float efficiency = Has(PlayerSkill.CrisisBarrier) && LowHealth ? 2f : 1f;
            float absorbed = Mathf.Min(damage, Shield * efficiency);
            Shield = Mathf.Max(0, Shield - absorbed / efficiency);
            damage -= absorbed;
            if (Shield <= 0.0001f && Has(PlayerSkill.UnbrokenFortress) && Time.time >= fortressReady)
            {
                invincibleUntil = Time.time + 2;
                fortressReady = Time.time + 20;
                damage = 0;
            }
        }
        if (damage >= health.Current && Has(PlayerSkill.LastBastion) && Time.time >= bastionReady)
        {
            damage = 0;
            bastionReady = Time.time + 60;
            AddShield(health.Maximum * 0.3f);
        }
        if (damage >= health.Current && Has(PlayerSkill.SecondLife) && !secondLifeUsed)
        {
            damage = 0;
            secondLifeUsed = true;
            Recover(health.Maximum * 0.4f);
        }
        return Mathf.Max(0, damage);
    }

    public void AfterDamage()
    {
        if (health == null || health.IsDead || !LowHealth || !Has(PlayerSkill.EmergencyRecovery) ||
            Time.time < emergencyReady) return;
        emergencyReady = Time.time + 30;
        Recover(health.Maximum * 0.2f);
    }

    public float ModifyHealing(float amount)
    {
        if (Has(PlayerSkill.BetterRecovery)) amount *= 1.25f;
        if (Has(PlayerSkill.RecoveryEcho)) echoUntil = Time.time + 5;
        if (Has(PlayerSkill.OverflowBarrier)) AddShield(Mathf.Max(0, amount - (health.Maximum - health.Current)));
        return amount;
    }

    private void Recover(float amount, bool overflow = false)
    {
        if (health == null || health.IsDead) return;
        float missing = Mathf.Max(0, health.Maximum - health.Current);
        if (overflow || Has(PlayerSkill.OverflowBarrier))
            AddShield(Mathf.Max(0, amount - missing));
        // 내부 회복은 외부 회복 스킬을 다시 발동하지 않아 무한 재귀와 증폭을 막습니다.
        if (missing > 0) health.Heal(amount, false);
    }

    public void OnEnemyDefeated()
    {
        if (health == null || health.IsDead) return;
        bool low = LowHealth;
        if (Has(PlayerSkill.HuntBarrier)) AddShield(health.Maximum * 0.1f);
        if (Has(PlayerSkill.HuntRecovery)) Recover(health.Maximum * 0.03f);
        if (Has(PlayerSkill.FinishRecovery) && low) Recover(health.Maximum * 0.12f);
        battleRecoveryUntil = Time.time + 10;
    }

    internal DishGrade PreviewDish(CookingRecipe recipe, DishGrade rolledGrade, float mastery, int previousCookCount)
    {
        string id = recipe.RecipeId;
        int nextRepeat = previousRecipe == id ? repeatCount + 1 : 1;
        int nextRotation = recipeRotation.Contains(id) ? 1 : recipeRotation.Count + 1;
        DishGrade floor = DishGrade.Failed;
        if (Has(PlayerSkill.QualitySafety) && (cookingCount + 1) % 3 == 0) floor = DishGrade.Low;
        if (Has(PlayerSkill.FirstRecipe) && previousCookCount == 0) floor = DishGrade.Medium;
        if ((Has(PlayerSkill.RepeatPractice) && nextRepeat % 3 == 0) ||
            (Has(PlayerSkill.VarietyPractice) && nextRotation % 3 == 0) ||
            (Has(PlayerSkill.MasterRecipe) && mastery >= 80) ||
            (Has(PlayerSkill.LearnFromFailure) && previousLowGrade)) floor = DishGrade.High;
        if ((Has(PlayerSkill.SignatureDish) && nextRepeat % 5 == 0) ||
            (Has(PlayerSkill.TastingCourse) && nextRotation % 5 == 0)) floor = DishGrade.Best;
        return (DishGrade)Mathf.Max((int)rolledGrade, (int)floor);
    }

    internal void RecordDish(CookingRecipe recipe, DishGrade grade)
    {
        string id = recipe.RecipeId;
        repeatCount = previousRecipe == id ? repeatCount + 1 : 1;
        if (recipeRotation.Contains(id)) recipeRotation.Clear();
        recipeRotation.Add(id);
        cookingCount++;
        previousLowGrade = grade == DishGrade.Failed || grade == DishGrade.Low;
    }

    internal void RecordRecipe(CookingRecipe recipe) => previousRecipe = recipe.RecipeId;

    public float GetMasteryMultiplier(CookingRecipe recipe)
    {
        float multiplier = Has(PlayerSkill.RecipeStudy) ? 1.5f : 1;
        if (Has(PlayerSkill.RecipeExplorer) && previousRecipe != recipe.RecipeId) multiplier *= 2;
        previousRecipe = recipe.RecipeId;
        return multiplier;
    }

    private float Discount(StorePurchaseKind kind, int level)
    {
        float discount = owner.ManagementDiscount;
        if (kind == StorePurchaseKind.Table)
        {
            if (Has(PlayerSkill.FurnitureContract)) discount += 0.05f;
            if (Has(PlayerSkill.BulkFurniture) && (tablePurchases + 1) % 3 == 0) discount += 0.4f;
        }
        if (kind == StorePurchaseKind.CookingTool && Has(PlayerSkill.EquipmentContract)) discount += 0.05f;
        if (kind == StorePurchaseKind.Upgrade && level == 3 && Has(PlayerSkill.FinalUpgrade)) discount += 0.3f;
        return Mathf.Clamp(discount, 0, 0.5f);
    }

    private int CreditUsed(int discountedPrice, StorePurchaseKind kind)
    {
        int credit = kind == StorePurchaseKind.Expansion && Has(PlayerSkill.ExpansionSavings) ? expansionCredit :
            kind == StorePurchaseKind.Upgrade && Has(PlayerSkill.WorkshopSavings) ? upgradeCredit : 0;
        return Mathf.Min(credit, discountedPrice / 2);
    }

    public int GetCost(int basePrice, StorePurchaseKind kind, int level = 0)
    {
        if (basePrice <= 0) return 0;
        int discounted = Mathf.Max(1, Mathf.CeilToInt(basePrice * (1f - Discount(kind, level))));
        return discounted - CreditUsed(discounted, kind);
    }

    public void PurchaseCompleted(int basePrice, StorePurchaseKind kind, int level = 0)
    {
        int paid = GetCost(basePrice, kind, level);
        int discounted = basePrice <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(basePrice * (1f - Discount(kind, level))));
        int credit = CreditUsed(discounted, kind);
        if (kind == StorePurchaseKind.Expansion)
        {
            expansionCredit -= credit;
            expansionInvestment += paid;
        }
        if (kind == StorePurchaseKind.Upgrade) upgradeCredit -= credit;
        if (kind == StorePurchaseKind.Table) tablePurchases++;
    }

    public int RecordSale(int originalRevenue, DishGrade grade, float waitedRatio)
    {
        if (originalRevenue <= 0) return 0;
        saleCount++;
        float multiplier = 1;
        if (Has(PlayerSkill.PremiumService) && (grade == DishGrade.High || grade == DishGrade.Best)) multiplier += 0.25f;
        if (Has(PlayerSkill.ExpressService) && waitedRatio <= 0.25f) multiplier += 0.25f;
        if (Has(PlayerSkill.ChainSales) && saleCount % 5 == 0) multiplier *= 2;
        int revenue = Mathf.RoundToInt(originalRevenue * multiplier);
        int savings = Mathf.FloorToInt(revenue * 0.2f);
        if (Has(PlayerSkill.ExpansionSavings)) expansionCredit = Mathf.Min(1000, expansionCredit + savings);
        if (Has(PlayerSkill.WorkshopSavings)) upgradeCredit = Mathf.Min(1000, upgradeCredit + savings);
        if (Has(PlayerSkill.DevelopmentDividend))
        {
            int refund = Mathf.Min(expansionInvestment, savings);
            expansionInvestment -= refund;
            revenue += refund;
        }
        return revenue;
    }
}
