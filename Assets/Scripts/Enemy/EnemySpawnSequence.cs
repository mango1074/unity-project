using System.Collections;
using UnityEngine;

/// 시간제/구역형 스포너가 공유하는 흙 예고 -> 풀에서 적 꺼내기 처리.
public class EnemySpawnSequence : MonoBehaviour
{
    [SerializeField] private EnemySpawnSelection enemy = new EnemySpawnSelection();
    // 아직 변환하지 않은 다른 씬의 설정도 기존과 동일하게 동작한다.
    [SerializeField, HideInInspector] private int enemyPoolIndex = -1;
    [SerializeField, Min(0f)] private float emergenceDuration = 3f;
    [Tooltip("비워두면 스포너 위치. 이 위치는 적 루트의 위치입니다.")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("적 루트에서 발밑까지의 월드 좌표 차이. 현재 SPUM 적은 Y=-1입니다.")]
    [SerializeField] private Vector2 groundOffset = new Vector2(0f, -1f);
    [SerializeField] private DirtSpawnEffect dirtEffectPrefab;
    private Coroutine routine;
    private DirtSpawnEffect effect;
    private Enemy spawnedEnemy;
    public bool IsSpawning { get; private set; }
    public bool HasLivingEnemy
    {
        get
        {
            if (spawnedEnemy != null && spawnedEnemy.transform.parent == transform
                && spawnedEnemy.gameObject.activeSelf) return true;
            foreach (Transform child in transform)
                if (child.gameObject.activeSelf && child.GetComponent<Enemy>() != null) return true;
            return false;
        }
    }

    public bool TrySpawn() => TrySpawn(false);

    public bool TrySpawn(bool alwaysChasePlayer)
    {
        if (!isActiveAndEnabled || !CaveVisitReset.AllowsSpawning(this) || IsSpawning || HasLivingEnemy) return false;
        if (Manager.Instance == null || Manager.Instance.pool == null) return false;
        PoolManager pool = Manager.Instance.pool;
        EnemyData data = enemy != null ? enemy.Data : null;
        EnemyKind kind = enemy != null ? enemy.Kind : EnemyKind.Enemy;
        // 다른 씬의 프리팹 인스턴스에 남은 번호 오버라이드가 새 기본 선택보다 우선한다.
        if (enemyPoolIndex >= 0)
        {
            pool.TryGetEnemyData(enemyPoolIndex, out data);
            if (data != null) kind = data.kind;
        }
        // 첫 채집 구간의 일반 소환만 교체한다. 보스 웨이브는 별도 소환기를 쓴다.
        if (FirstDayTutorial.Hunting && data != null && (data.EnemyId == 2 || data.EnemyId == 4 || data.EnemyId == 6))
        {
            for (int i = 0; i < pool.prefabs.Length; i++)
            {
                if (!pool.TryGetEnemyData(i, out var basic) || basic.EnemyId != 1) continue;
                data = basic;
                kind = basic.kind;
                break;
            }
        }
        if (!pool.TryGetEnemyPrefab(kind, data, out _))
        {
            Debug.LogError("소환할 적의 종류와 이름을 선택하고, 해당 프리팹을 PoolManager에 등록하세요.", this);
            return false;
        }
        if (dirtEffectPrefab == null)
            dirtEffectPrefab = Resources.Load<DirtSpawnEffect>("EnemySpawn/DirtSpawnEffect");
        if (dirtEffectPrefab == null)
        {
            Debug.LogError("Dirt Effect Prefab을 연결하세요.", this);
            return false;
        }
        IsSpawning = true;
        routine = StartCoroutine(SpawnRoutine(pool, kind, data, alwaysChasePlayer));
        return true;
    }

    private IEnumerator SpawnRoutine(PoolManager pool, EnemyKind kind, EnemyData data, bool alwaysChasePlayer)
    {
        // 예고 위치를 고정한다. 스포너가 움직여도 같은 흙 자리에서 등장한다.
        Vector3 position = spawnPoint != null ? spawnPoint.position : transform.position;
        effect = Instantiate(dirtEffectPrefab, position + (Vector3)groundOffset, Quaternion.identity);
        float elapsed = 0f;
        while (elapsed < emergenceDuration)
        {
            effect.Animate(elapsed);
            yield return null;
            elapsed += Time.deltaTime;
        }
        Destroy(effect.gameObject);
        effect = null;
        spawnedEnemy = pool != null ? pool.GetEnemy(kind, data) : null;
        if (spawnedEnemy == null)
        {
            IsSpawning = false;
            routine = null;
            yield break;
        }
        spawnedEnemy.transform.SetParent(transform, true);
        spawnedEnemy.transform.position = position;
        var body = spawnedEnemy.GetComponent<Rigidbody2D>();
        if (body != null) body.position = position;
        spawnedEnemy.Init();
        spawnedEnemy.SetAlwaysChasePlayer(alwaysChasePlayer);
        CaveVisitReset.RegisterEnemy(this, spawnedEnemy);
        IsSpawning = false;
        routine = null;
    }

    public void CancelSpawn()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        if (effect != null) Destroy(effect.gameObject);
        effect = null;
        IsSpawning = false;
    }
    private void OnDisable() => CancelSpawn();
    internal void ResetForVisit()
    {
        CancelSpawn();
        // 사망 처리를 호출하지 않으므로 퇴장 정리에 보상이나 아이템 드롭이 없다.
        var children = GetComponentsInChildren<Enemy>(true);
        foreach (var child in children)
        {
            child.gameObject.SetActive(false);
            if (Manager.Instance != null && Manager.Instance.pool != null)
                child.transform.SetParent(Manager.Instance.pool.transform, true);
        }
        spawnedEnemy = null;
    }
}
