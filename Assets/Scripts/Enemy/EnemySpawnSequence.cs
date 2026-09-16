using System.Collections;
using UnityEngine;

/// 시간제/구역형 스포너가 공유하는 흙 예고 -> 풀에서 적 꺼내기 처리.
public class EnemySpawnSequence : MonoBehaviour
{
    [SerializeField, Min(0)] private int enemyPoolIndex = 3;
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

    public bool TrySpawn()
    {
        if (!isActiveAndEnabled || IsSpawning || HasLivingEnemy) return false;
        if (Manager.Instance == null || Manager.Instance.pool == null) return false;
        var prefabs = Manager.Instance.pool.prefabs;
        if (enemyPoolIndex < 0 || enemyPoolIndex >= prefabs.Length || prefabs[enemyPoolIndex] == null
            || prefabs[enemyPoolIndex].GetComponent<Enemy>() == null)
        {
            Debug.LogError("Enemy Pool Index에 Enemy 프리팹을 지정하세요.", this);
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
        routine = StartCoroutine(SpawnRoutine());
        return true;
    }

    private IEnumerator SpawnRoutine()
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
        spawnedEnemy = Manager.Instance.pool.Get(enemyPoolIndex).GetComponent<Enemy>();
        spawnedEnemy.transform.SetParent(transform, true);
        spawnedEnemy.transform.position = position;
        var body = spawnedEnemy.GetComponent<Rigidbody2D>();
        if (body != null) body.position = position;
        spawnedEnemy.Init();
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
}
