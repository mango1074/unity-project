using System;

public enum PlayerSkill
{
    RestBarrier, HeavyGuard, ImpactGrace, FirmStance, HuntBarrier, AdaptiveGuard,
    CrisisBarrier, RepairBarrier, UnbrokenFortress, LastBastion,
    RestRecovery, HuntRecovery, BetterRecovery, OverflowBarrier, EmergencyRecovery,
    BattleRecovery, FinishRecovery, RecoveryEcho, SecondLife, EternalRecovery,
    RecipeStudy, RecipeExplorer, QualitySafety, FirstRecipe, RepeatPractice,
    VarietyPractice, MasterRecipe, LearnFromFailure, SignatureDish, TastingCourse,
    FurnitureContract, EquipmentContract, ExpansionSavings, WorkshopSavings,
    BulkFurniture, FinalUpgrade, PremiumService, ExpressService,
    DevelopmentDividend, ChainSales, DoublePlateTray
}

public sealed class PlayerSkillDefinition
{
    public PlayerSkill Id { get; }
    public string Description { get; }
    public PlayerSkillDefinition(PlayerSkill id, string description)
    {
        Id = id;
        Description = description;
    }
}

// 각 배열은 10/20/30/40/50포인트 순서입니다. 같은 단계의 두 선택지는 서로 배타적입니다.
public static class PlayerSkillCatalog
{
    internal const int DoublePlateTrayPoints = PlayerProgression.SkillMilestone;
    private static PlayerSkillDefinition S(PlayerSkill id, string description) =>
        new PlayerSkillDefinition(id, description);
    private static readonly PlayerSkillDefinition[] defence =
    {
        S(PlayerSkill.RestBarrier, "6초간 무피격 시 최대 체력 8% 보호막"),
        S(PlayerSkill.HeavyGuard, "체력 15% 이상의 큰 피해를 25% 감소"),
        S(PlayerSkill.ImpactGrace, "피격 후 0.4초 무적 · 재사용 8초"),
        S(PlayerSkill.FirmStance, "1초간 제자리 유지 시 받는 피해 15% 감소"),
        S(PlayerSkill.HuntBarrier, "적 처치 시 최대 체력 10% 보호막 추가"),
        S(PlayerSkill.AdaptiveGuard, "2초 안에 다시 맞으면 피해 20% 감소"),
        S(PlayerSkill.CrisisBarrier, "체력 30% 이하에서 보호막 효율 2배"),
        S(PlayerSkill.RepairBarrier, "4초간 무피격 시 보호막을 초당 체력 2% 충전"),
        S(PlayerSkill.UnbrokenFortress, "보호막 파괴 시 2초 무적 · 재사용 20초"),
        S(PlayerSkill.LastBastion, "치명적 피해 무효 + 체력 30% 보호막 · 60초")
    };
    private static readonly PlayerSkillDefinition[] health =
    {
        S(PlayerSkill.RestRecovery, "6초간 무피격 시 체력을 초당 1% 회복"),
        S(PlayerSkill.HuntRecovery, "적 처치 시 최대 체력 3% 회복"),
        S(PlayerSkill.BetterRecovery, "음식 등 외부 회복량 25% 증가"),
        S(PlayerSkill.OverflowBarrier, "최대 체력을 넘은 회복량을 보호막으로 전환"),
        S(PlayerSkill.EmergencyRecovery, "체력 30% 이하 피격 시 20% 회복 · 30초"),
        S(PlayerSkill.BattleRecovery, "처치 후 10초간 초당 체력 0.6% 회복"),
        S(PlayerSkill.FinishRecovery, "체력 30% 이하에서 처치하면 추가 12% 회복"),
        S(PlayerSkill.RecoveryEcho, "외부 회복 후 5초간 초당 체력 2% 회복"),
        S(PlayerSkill.SecondLife, "치명적 피해 무효 + 체력 40% 회복 · 플레이당 1회"),
        S(PlayerSkill.EternalRecovery, "6초간 무피격 시 초당 4% 회복 · 초과량 보호막")
    };
    private static readonly PlayerSkillDefinition[] cooking =
    {
        S(PlayerSkill.RecipeStudy, "매 조리의 레시피 숙련도 획득량 50% 증가"),
        S(PlayerSkill.RecipeExplorer, "직전과 다른 레시피 조리 시 숙련도 획득 2배"),
        S(PlayerSkill.QualitySafety, "매 3번째 등급 판정은 최소 하급"),
        S(PlayerSkill.FirstRecipe, "처음 제작하는 레시피의 등급은 최소 중급"),
        S(PlayerSkill.RepeatPractice, "같은 레시피 연속 3회마다 최소 상급"),
        S(PlayerSkill.VarietyPractice, "서로 다른 레시피 연속 3개마다 최소 상급"),
        S(PlayerSkill.MasterRecipe, "숙련도 80 이상인 레시피는 최소 상급"),
        S(PlayerSkill.LearnFromFailure, "실패·하급 판정 다음 요리는 최소 상급"),
        S(PlayerSkill.SignatureDish, "같은 레시피 연속 5회마다 최상급"),
        S(PlayerSkill.TastingCourse, "서로 다른 레시피 연속 5개마다 최상급")
    };
    private static readonly PlayerSkillDefinition[] management =
    {
        S(PlayerSkill.FurnitureContract, "테이블 구매 비용 추가 5% 할인"),
        S(PlayerSkill.EquipmentContract, "조리 도구 구매 비용 추가 5% 할인"),
        S(PlayerSkill.ExpansionSavings, "매출 20% 확장 적립 · 최대 1,000원"),
        S(PlayerSkill.WorkshopSavings, "매출 20% 강화 적립 · 최대 1,000원"),
        S(PlayerSkill.BulkFurniture, "플레이 중 매 3번째 테이블 구매 40% 추가 할인"),
        S(PlayerSkill.FinalUpgrade, "조리 도구의 3단계 강화 비용 30% 추가 할인"),
        S(PlayerSkill.PremiumService, "상급·최상급 요리 판매 대금 25% 추가"),
        S(PlayerSkill.ExpressService, "손님 대기시간 25% 이내 제공 시 대금 25% 추가"),
        S(PlayerSkill.DevelopmentDividend, "매출 20%로 실제 지불한 확장비를 모두 환급"),
        S(PlayerSkill.ChainSales, "매 5번째 판매 대금 2배 · 프리미엄/신속과 중첩")
    };
    public static bool HasSkills(InvestableStat stat) => GetDefinitions(stat).Length > 0;
    public static PlayerSkillDefinition[] GetDefinitions(InvestableStat stat)
    {
        switch (stat)
        {
            case InvestableStat.Defence: return defence;
            case InvestableStat.MaxHealth: return health;
            case InvestableStat.Cooking: return cooking;
            case InvestableStat.Management: return management;
            default: return Array.Empty<PlayerSkillDefinition>();
        }
    }
}
