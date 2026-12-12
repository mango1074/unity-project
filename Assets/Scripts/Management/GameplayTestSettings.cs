using UnityEngine;

/// 테스트 지급과 플레이어 전투 수치를 제어합니다. 기존 세이브의 소지품은 변경하지 않습니다.
[DisallowMultipleComponent]
public sealed class GameplayTestSettings : MonoBehaviour
{
    [Tooltip("새 게임 시작 시 테스트 아이템과 돈을 지급합니다. 플레이어 스탯 테스트와 별개입니다.")]
    public bool enableTestGrants;
    [Min(0)] public int normalStartingMoney = 1000;
    [Min(0)] public int testStartingMoney = 1000000;
    [Header("Test Player Stats")]
    [Tooltip("켜면 아래 이동 속도/공격 간격을 사용합니다. Play 중에도 적용되며 아이템/돈 지급과 별개입니다.")]
    public bool enableTestStat;
    [Min(0f)] public float testMoveSpeed = 15f;
    [Min(0.1f)] public float testAttackInterval = 0.1f;

    [Header("Test Combat Skills")]
    [Tooltip("켜면 모아 베기와 연쇄 투척을 즉시 사용할 수 있습니다. Play 중에도 적용되며 테스트 해금은 저장하지 않습니다. 끄면 실제 보스 처치로 해금한 상태로 돌아갑니다.")]
    public bool enableTestSkills;

    [Header("Test Player Health")]
    [Tooltip("켜면 플레이어가 공격 피해를 받지 않습니다. Play 중에도 즉시 적용되며 아이템 지급/스탯/스킬 테스트와 별개입니다.")]
    public bool enableTestInvincibility;

    [Header("Restaurant Progression")]
    [Tooltip("재료별 영구 연구 해금, 첫날 안내와 수면 부족 페널티를 사용합니다.")]
    public bool monsterRestaurantProgression;
    public static bool UsesRestaurantProgression => Current != null && Current.monsterRestaurantProgression;

    public static GameplayTestSettings Current => FindFirstObjectByType<GameplayTestSettings>();
    // 이 설정을 배치하지 않은 다른 팀원의 씬은 기존 지급 동작을 유지합니다.
    public static bool AllowsTestGrants => Current == null || Current.enableTestGrants;
    public static int StartingMoney(int fallback)
    {
        var settings = Current;
        return settings == null ? fallback : settings.enableTestGrants
            ? settings.testStartingMoney : settings.normalStartingMoney;
    }
}
