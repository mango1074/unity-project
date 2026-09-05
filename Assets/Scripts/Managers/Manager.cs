using System.Collections.Generic;
using UnityEngine;
public class Manager : MonoBehaviour
{
    public static Manager Instance { get; private set; }

    [Header("# Knife Info")]
    public int knifeNum;
    public bool isKnifeStuck = false;
    public bool isAttacking = false;
    public float knifeDistance;
    public float knifeDamage;
    public float knifeThrowDamage;

    [Header("# Interact Info")]
    public bool isInteracting = false;
    public float interactDistance = 2f;

    [Header("# Player Info")]
    public float health;
    public float maxhealth=100f;
    public float defence=50;
    public float criticalChance=50;
    public float criticalMultiplier=2;

    [Header("# Stove Info")]
    public float temperature = 0f;
    public int stoveLevel = 1;

    [Header("# Game Object")]
    public GameObject player;
    public PoolManager pool;
    public GameObject knifeStuck;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        health = maxhealth;

        Instance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
    }
}
