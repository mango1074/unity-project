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
