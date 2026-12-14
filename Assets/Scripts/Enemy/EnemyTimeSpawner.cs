using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// 진입 → 시간표 소환 → 일반 적 전멸 → 보스 소환. 재진입해도 한 번만 시작한다.
[DisallowMultipleComponent, RequireComponent(typeof(BoxCollider2D))]
public class EnemyTimeSpawner : MonoBehaviour
{
    [Serializable]
    public class SpawnEntry
    {
        [Tooltip("전투 시작 후 흙 예고를 시작하는 시각(초). 적 등장은 지점의 예고 시간만큼 늦습니다.")]
        [Min(0f)] public float time;
        public EnemySpawnSelection enemy = new EnemySpawnSelection();
        [HideInInspector] public Enemy enemyPrefab; // 기존 씬 호환 / 실행 시 확정한 프리팹
        public EncounterSpawnPoint spawnPoint;
        [Min(1)] public int count = 1;
    }
    public enum EncounterState { Ready, Running, WaitingForClear, SpawningBoss, BossActive, Completed, Cancelled, Failed }
    [SerializeField, Min(0)] private int maxSimultaneousEnemies;
    private bool AtCapacity => maxSimultaneousEnemies > 0 && LivingNormalEnemies + pending >= maxSimultaneousEnemies;
    [Header("Normal Enemy Timeline")]
    [SerializeField] private List<SpawnEntry> schedule = new List<SpawnEntry>();
    [Header("Boss After All Normal Enemies Are Defeated")]
    [SerializeField, Min(0f)] private float bossRestSeconds;
    private float bossRestRemaining;
    [SerializeField] private EncounterSpawnPoint bossSpawnPoint;
    [SerializeField] private EnemySpawnSelection bossEnemy = new EnemySpawnSelection(EnemyKind.Boss);
    [SerializeField, HideInInspector] private Enemy bossPrefab;
    [SerializeField] private Enemy secondBossPrefab;
    [SerializeField] private BossHealthHUD bossHealthHUD;
    [Tooltip("보스 광역 패턴의 중심. 비워두면 이 오브젝트의 BoxCollider2D 중심을 사용합니다.")]
    [SerializeField] private Transform bossSkillCenter;
    [SerializeField] private UnityEvent onCompleted = new UnityEvent();
    [Header("Runtime (read only during play)")]
    [SerializeField] private EncounterState state;
    [SerializeField] private float elapsed;
    [SerializeField] private GameObject caveWall;
    private readonly List<SpawnEntry> timeline = new List<SpawnEntry>();
    private readonly List<Enemy> normalEnemies = new List<Enemy>();
    private readonly List<Enemy> ownedEnemies = new List<Enemy>();
    private readonly HashSet<EncounterSpawnPoint> usedPoints = new HashSet<EncounterSpawnPoint>();
    private int nextEntry;
    private int pending;
    private Enemy boss;
    private bool secondBossRequested;
    private Enemy resolvedBossPrefab;
    public EncounterState State => state;
    public float Elapsed => elapsed;
    public int PendingSpawns => pending;
    public int LivingNormalEnemies
    {
        get
        {
            int count = 0;
            foreach (Enemy enemy in normalEnemies) if (enemy != null && enemy.isActiveAndEnabled && !enemy.IsDead) count++;
            return count;
        }
    }

    private void Reset() => GetComponent<BoxCollider2D>().isTrigger = true;
    private void Awake()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
        state = EncounterState.Ready;
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        // InteractArea나 던진 칼이 아니라 Player 레이어의 몸체로만 시작한다.
        if (other.gameObject.layer != LayerMask.NameToLayer("Player") || other.isTrigger) return;
        if (other.GetComponentInParent<PlayerHealth>() != null)
        {
            BeginEncounter();
        }
    }

    public void BeginEncounter()
    {
        if (!isActiveAndEnabled || !CaveVisitReset.AllowsSpawning(this) || state != EncounterState.Ready) return;
        resolvedBossPrefab = ResolvePrefab(bossEnemy, bossPrefab);
        if (bossSpawnPoint == null || !bossSpawnPoint.CanSpawn(resolvedBossPrefab)
            || (secondBossPrefab != null && !bossSpawnPoint.CanSpawn(secondBossPrefab)))
        { Fail("보스 프리팹과 활성 소환 지점을 설정하세요."); return; }
        timeline.Clear();
        foreach (SpawnEntry entry in schedule)
        {
            Enemy prefab = entry != null ? ResolvePrefab(entry.enemy, entry.enemyPrefab) : null;
            if (entry == null || entry.spawnPoint == null || !entry.spawnPoint.CanSpawn(prefab)
                || entry.count < 1 || entry.time < 0f || float.IsNaN(entry.time) || float.IsInfinity(entry.time))
            { Fail("시간표의 시간, 적 프리팹, 활성 소환 지점, 수량을 확인하세요."); return; }
            // Inspector 순서는 그대로 두고 런타임 복사본만 시간순으로 정렬한다.
            timeline.Add(new SpawnEntry { time = entry.time, enemyPrefab = prefab,
                spawnPoint = entry.spawnPoint, count = entry.count });
        }
        timeline.Sort((a, b) => a.time.CompareTo(b.time));
        usedPoints.Add(bossSpawnPoint);
        foreach (SpawnEntry entry in timeline) usedPoints.Add(entry.spawnPoint);
        bossRestRemaining = bossRestSeconds;
        elapsed = 0f;
        nextEntry = 0;
        state = EncounterState.Running;
        if (caveWall != null)
        {
            CaveVisitReset.ClearEnemiesForBarrier(this);
            caveWall.SetActive(true);
        }
        TickTimeline();
    }

    private void Update()
    {
        // 사망 페이드가 끝난 전투 전용 인스턴스만 정리한다. 드롭 아이템은 독립되어 있다.
        for (int i = ownedEnemies.Count - 1; i >= 0; i--)
        {
            Enemy enemy = ownedEnemies[i];
            if (enemy == null) { ownedEnemies.RemoveAt(i); continue; }
            if (enemy.IsDead && !enemy.gameObject.activeSelf)
            { Destroy(enemy.gameObject); ownedEnemies.RemoveAt(i); }
        }
        if (state == EncounterState.Running)
        {
            // 대기 중에는 전투 시계를 멈춰 밀린 웨이브가 한꺼번에 나오지 않게 한다.
            if (!AtCapacity) elapsed += Time.deltaTime;
            TickTimeline();
        }
        if (state == EncounterState.WaitingForClear && pending == 0 && LivingNormalEnemies == 0)
        {
            if (bossRestRemaining > 0f)
            {
                if (Time.deltaTime <= 0f) return;
                if (bossRestRemaining == bossRestSeconds)
                    GameSaveManager.Instance?.SetNotice($"일반 몬스터 처치 완료 · {bossRestSeconds:0}초 후 보스 등장");
                bossRestRemaining -= Time.deltaTime;
                if (bossRestRemaining > 0f) return;
            }
            state = EncounterState.SpawningBoss; // 콜백/다음 프레임 전에 상태를 바꿔 중복 소환 방지.
            RequestSpawn(bossSpawnPoint, resolvedBossPrefab, true);
        }
        if (state == EncounterState.BossActive && (boss == null || boss.IsDead))
        {
            if (bossHealthHUD != null) bossHealthHUD.Hide(boss);
            if (secondBossPrefab != null && !secondBossRequested)
            {
                secondBossRequested = true;
                state = EncounterState.SpawningBoss;
                RequestSpawn(bossSpawnPoint, secondBossPrefab, true);
                return;
            }
            state = EncounterState.Completed;
            onCompleted.Invoke();
            if (caveWall != null) caveWall.SetActive(false);
        }
    }

    private Enemy ResolvePrefab(EnemySpawnSelection selection, Enemy legacyPrefab)
    {
        if (selection == null || selection.Data == null) return legacyPrefab;
        PoolManager pool = Manager.Instance != null ? Manager.Instance.pool : null;
        return pool != null && pool.TryGetEnemyPrefab(selection.Kind, selection.Data, out Enemy prefab)
            ? prefab : null;
    }

    private void TickTimeline()
    {
        // 프레임이 길어져 여러 시각을 지나쳐도 모든 항목을 빠짐없이 실행한다.
        while (state == EncounterState.Running && nextEntry < timeline.Count && timeline[nextEntry].time <= elapsed)
        {
            if (AtCapacity) break;
            SpawnEntry entry = timeline[nextEntry];
            if (--entry.count == 0) nextEntry++;
            RequestSpawn(entry.spawnPoint, entry.enemyPrefab, false);
        }
        if (state == EncounterState.Running && nextEntry == timeline.Count)
            state = EncounterState.WaitingForClear;
    }

    private void RequestSpawn(EncounterSpawnPoint point, Enemy prefab, bool isBoss)
    {
        pending++;
        bool accepted = point != null && point.Spawn(prefab, enemy =>
        {
            pending--;
            if (state == EncounterState.Cancelled || state == EncounterState.Failed)
            { if (enemy != null) Destroy(enemy.gameObject); return; }
            if (enemy == null) { Fail("소환이 취소되거나 실패했습니다. 보스 단계로 건너뛰지 않습니다."); return; }
            enemy.SetAlwaysChasePlayer(true);
            ownedEnemies.Add(enemy);
            if (isBoss)
            {
                boss = enemy;
                if (boss is Boss1 bladeBoss)
                    bladeBoss.ActivateEncounter(bossSkillCenter != null
                        ? (Vector2)bossSkillCenter.position : (Vector2)GetComponent<BoxCollider2D>().bounds.center);
                if (boss is Boss2 slamBoss)
                    slamBoss.SetSkillCenter(bossSkillCenter != null
                        ? (Vector2)bossSkillCenter.position : (Vector2)GetComponent<BoxCollider2D>().bounds.center);
                state = EncounterState.BossActive;
                if (bossHealthHUD != null) bossHealthHUD.Show(boss);
            }
            else normalEnemies.Add(enemy);
        });
        if (!accepted) { pending--; Fail("소환 지점이 비활성화되었거나 프리팹/흙 이펙트가 없습니다."); }
    }

    private void Fail(string reason)
    {
        state = EncounterState.Failed;
        if (bossHealthHUD != null) bossHealthHUD.Hide(boss);
        Debug.LogError("EnemyTimeSpawner: " + reason, this);
        foreach (EncounterSpawnPoint point in usedPoints) if (point != null) point.CancelPendingSpawns();
    }
    public void CancelEncounter()
    {
        if (state == EncounterState.Ready || state == EncounterState.Completed) return;
        state = EncounterState.Cancelled;
        if (bossHealthHUD != null) bossHealthHUD.Hide(boss);
        foreach (EncounterSpawnPoint point in usedPoints) if (point != null) point.CancelPendingSpawns();
    }
    private void OnDisable() => CancelEncounter();
    internal void ResetForVisit()
    {
        // 취소 콜백이 실패 처리나 뒤늦은 보스 소환을 하지 않도록 상태를 먼저 닫는다.
        state = EncounterState.Cancelled;
        if (bossHealthHUD != null) bossHealthHUD.Hide(boss);
        foreach (var point in usedPoints) if (point != null) point.CancelPendingSpawns();
        foreach (var enemy in ownedEnemies)
            if (enemy != null) { enemy.gameObject.SetActive(false); Destroy(enemy.gameObject); }
        ownedEnemies.Clear(); normalEnemies.Clear(); usedPoints.Clear(); timeline.Clear();
        boss = null; resolvedBossPrefab = null;
        pending = 0; nextEntry = 0; elapsed = 0; secondBossRequested = false;
        if (caveWall != null) caveWall.SetActive(false);
        state = EncounterState.Ready;
    }
    private void OnDestroy()
    {
        foreach (Enemy enemy in ownedEnemies) if (enemy != null) Destroy(enemy.gameObject);
    }
}
