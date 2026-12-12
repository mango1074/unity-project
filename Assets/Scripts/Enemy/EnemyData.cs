using UnityEngine;

[CreateAssetMenu(fileName = "Enemy", menuName = "Scriptable Object/EnemyData")]
public class EnemyData : ScriptableObject
{
    [Header("# Main Info")]
    public EnemyKind kind;
    public int EnemyId;
    public string EnemyName;
    public string EnemyDesc;
    public RuntimeAnimatorController animCon;
    [Tooltip("실제 처치 시 한 번 습득하는 영구 전투 기술. 퇴장/벽 생성으로 제거될 때는 지급하지 않습니다.")]
    public CombatSkillReward combatSkillReward;

    [Header("# Enemy Stat")]
    public float speed;
    public int maxHealth;
    public float damage;

    [Header("# Contact Damage")]
    [Tooltip("Player 레이어의 몸체와 겹쳤을 때 피해. 0이면 접촉 피해 없음.")]
    [Min(0f)] public float contactDamage = 5f;
    [Tooltip("같은 적에게 다시 접촉 피해를 받기까지의 최소 시간 (초)")]
    [Min(0.05f)] public float contactDamageInterval = 0.75f;

    [Header("# Range")]
    public float detectRange;
    public float AttackRange;
    [Tooltip("루트 위치에서 감지/공격 중심까지의 월드 좌표 보정값. 외형의 좌우 반전에는 영향받지 않습니다.")]
    public Vector2 centerOffset;
    
    [Header("# Time")]
    public float attackReady;
    [Tooltip("Enemy1/Enemy2: 공격 모션 시작부터 실제 타격까지의 준비 시간(초). Enemy3은 Blade Launch Delay 사용.")]
    [Min(0f)] public float attackDur = 0.2f;
    public float attackEnd;

    [Header("# Death Drops")]
    [Tooltip("항목마다 독립적으로 확률을 판정해 지정된 수량을 드롭합니다. 비어 있으면 드롭하지 않습니다.")]
    public EnemyItemDrop[] deathDrops = new EnemyItemDrop[0];
}

[System.Serializable]
public class EnemyItemDrop
{
    public Item item;
    [Tooltip("드롭 확률 (%). 0 = 드롭 안 함, 100 = 항상 드롭")]
    [Range(0f, 100f)] public float chancePercent = 30f;
    [Min(1)] public int quantity = 1;
}
