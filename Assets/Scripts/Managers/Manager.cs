using System.Collections.Generic;
using UnityEngine;
[DefaultExecutionOrder(-300)]
public class Manager : MonoBehaviour
{
    public static Manager Instance { get; private set; }
    // 다른 씬의 기존 데이터는 유지하고, 새 컴포넌트가 있는 플레이어는 새 시스템을 사용합니다.
    public PlayerStats Stats => player != null ? player.GetComponent<PlayerStats>() : null;
    public PlayerHealth Vitality => player != null ? player.GetComponent<PlayerHealth>() : null;
    public bool CanAct => !isInteracting && !NpcDialogueUI.BlocksWorldInput && !StorageChestUI.BlocksWorldInput && (Vitality == null || !Vitality.IsDead);

    [Header("# Knife Info")]
    [Tooltip("현재 남은 칼 수. PlayerStats가 있으면 시작 최대치는 PlayerBaseStats에서 가져옵니다.")]
    public int knifeNum;
    private int initialKnifeCapacity;
    public int MaxKnifeCount => Stats != null && Stats.HasBaseData ? Stats.MaxKnifeCount : initialKnifeCapacity;
    public bool isKnifeStuck = false;
    public bool isAttacking = false;
    public float knifeDistance;
    public float knifeDamage;
    public float knifeThrowDamage;

    [Header("# Interact Info")]
    public bool isInteracting = false;
    public float interactDistance = 2f;

    [Header("# Legacy Player Info (PlayerStats가 없는 씬 전용)")]
    public float health;
    public float maxhealth=100f;
    public float defence=50;
    public float criticalChance=50;
    public float criticalMultiplier=2;

    [Header("# Stove Info")]
    public float temperature = 0f;

    [Header("# Game Object")]
    public GameObject player;
    public PoolManager pool;
    public GameObject knifeStuck;

#if UNITY_EDITOR
    [SerializeField, HideInInspector] private bool disableDayNightOverlayForTesting;
    public bool DisableDayNightOverlayForTesting => disableDayNightOverlayForTesting;

    public void SetDayNightOverlayDisabledForTesting(bool disabled)
    {
        disableDayNightOverlayForTesting = disabled;
        foreach (var overlay in FindObjectsByType<DayNightOverlay>())
            overlay.UpdateOverlay();
    }
#endif

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        health = maxhealth;
        initialKnifeCapacity = Stats != null && Stats.HasBaseData ? Stats.MaxKnifeCount : Mathf.Max(0, knifeNum);
        knifeNum = initialKnifeCapacity;

        Instance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
    }
}


