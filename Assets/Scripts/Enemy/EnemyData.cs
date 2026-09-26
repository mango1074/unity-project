using UnityEngine;

[CreateAssetMenu(fileName = "Enemy", menuName = "Scriptable Object/EnemyData")]
public class EnemyData : ScriptableObject
{
    [Header("# Main Info")]
    public int EnemyId;
    public string EnemyName;
    public string EnemyDesc;
    public RuntimeAnimatorController animCon;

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
    public float attackDur;
    public float attackEnd;
}
