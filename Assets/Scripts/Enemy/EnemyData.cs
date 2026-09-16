using UnityEditor.Animations;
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
    public float centerYOffset;
    
    [Header("# Time")]
    public float attackReady;
    public float attackDur;
    public float attackEnd;
}
