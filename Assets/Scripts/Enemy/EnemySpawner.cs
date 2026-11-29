using UnityEngine;

[RequireComponent(typeof(EnemySpawnSequence))]
public class EnemySpawner : MonoBehaviour
{
    [Header("소환 대기 시간(초)")]
    [SerializeField] private float spawnInterval = 5f;
    [SerializeField] private bool spawnOnStart;

    // 현재 대기 시간 누적용 타이머
    private float timer = 0f;
    private EnemySpawnSequence sequence;

    private void Awake()
    {
        sequence = GetComponent<EnemySpawnSequence>();
        if (sequence == null) sequence = gameObject.AddComponent<EnemySpawnSequence>();
    }

    private void Start()
    {
        if (spawnOnStart) sequence.TrySpawn();
    }

    private void Update()
    {
        if (!CaveVisitReset.AllowsSpawning(this)) { timer = 0f; return; }
        // 활성화된(진짜 살아있는) 자식이 있으면 아무것도 하지 않음
        if (sequence.IsSpawning || sequence.HasLivingEnemy)
        {
            timer = 0f;
            return;
        }

        // 활성화된 자식이 없으면 타이머 누적
        timer += Time.deltaTime;

        if (timer >= spawnInterval)
        {
            sequence.TrySpawn();
            timer = 0f;
        }
    }
    internal void ResetForVisit()
    {
        timer = 0f;
        if (sequence != null) sequence.ResetForVisit();
    }
    internal void EnterVisit()
    {
        timer = 0f;
        if (spawnOnStart && isActiveAndEnabled) sequence.TrySpawn();
    }
    private void OnDisable()
    {
        timer = 0f;
        if (sequence != null) sequence.CancelSpawn();
    }
}
