using UnityEngine;

/// 테스트 지급과 플레이어 전투 수치를 제어합니다. 기존 세이브의 소지품은 변경하지 않습니다.
[DisallowMultipleComponent]
public sealed class GameplayTestSettings : MonoBehaviour
{
    [Tooltip("새 게임 시작 시 테스트 아이템과 돈을 지급합니다. 플레이어 스탯 테스트와 별개입니다.")]
    public bool enableTestGrants;
    [Tooltip("게임 시작 또는 불러오기 후 마을 귀환석 1개를 소지품에 지급합니다. 플레이 중에도 켤 수 있습니다.")]
    public bool enableTestReturnStone;
    private bool returnStoneGranted;
    [Min(0)] public int normalStartingMoney = 1000;
    [Min(0)] public int testStartingMoney = 1000000;
    [Header("Test Player Stats")]
    [Tooltip("켜면 아래 이동 속도/공격 간격을 사용합니다. Play 중에도 적용되며 아이템/돈 지급과 별개입니다.")]
    public bool enableTestStat;
    [Tooltip("이동 속도만 테스트 값으로 바꿉니다. 공격 간격을 유지하려면 Enable Test Stat은 꺼 두세요.")]
    public bool enableTestMoveSpeed;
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

    private void Update()
    {
        if (!enableTestReturnStone)
        {
            returnStoneGranted = false;
            return;
        }
        if (returnStoneGranted) return;
        // 로드가 소지품을 덮어쓴 뒤 지급한다. 잃어버려도 매 프레임 다시 주지 않는다.
        var save = GameSaveManager.Instance;
        if (save != null && (!save.HasSession || save.IsBusy)) return;
        var inventory = FindAnyObjectByType<InventoryManager>();
        if (inventory == null) return;
        returnStoneGranted = true;
        if (inventory.ItemHolder?.HeldItem is TownReturnStone ||
            inventory.items.Exists(slot => slot?.item is TownReturnStone && slot.count > 0)) return;

        var stone = Resources.Load<TownReturnStone>("TownReturnStone");
        if (stone == null || !inventory.TryAddItem(stone))
            Debug.LogWarning("테스트 귀환석 지급 실패. 귀환석 에셋과 소지품 빈칸을 확인하고 옵션을 다시 켜 주세요.", this);
    }

    // 이 설정을 배치하지 않은 다른 팀원의 씬은 기존 지급 동작을 유지합니다.
    public static bool AllowsTestGrants => Current == null || Current.enableTestGrants;
    public static int StartingMoney(int fallback)
    {
        var settings = Current;
        return settings == null ? fallback : settings.enableTestGrants
            ? settings.testStartingMoney : settings.normalStartingMoney;
    }
}
