using System.Collections.Generic;
using UnityEngine;

/// 동굴 한 구역의 방문 상태. 포탈 이동·부활·저장 위치 복원 모두 같은 출입 규칙을 쓴다.
[DefaultExecutionOrder(-1000)]
public sealed class CaveVisitReset : MonoBehaviour
{
    [Tooltip("이 동굴과 연결 통로를 포함하는 월드 좌표 범위. 다른 동굴과 겹치지 않게 설정합니다.")]
    [SerializeField] private Rect worldArea;
    private static readonly List<CaveVisitReset> regions = new List<CaveVisitReset>();
    private readonly HashSet<Enemy> spawned = new HashSet<Enemy>();
    private readonly List<PlacedEnemy> placed = new List<PlacedEnemy>();
    private EnemySpawner[] repeating;
    private AreaEnemySpawner[] triggered;
    private EnemyTimeSpawner[] timed;
    private EncounterSpawnPoint[] points;
    private Boss2Encounter[] bosses;
    private bool started;
    public bool IsOccupied { get; private set; }

    private struct PlacedEnemy
    {
        public Enemy enemy;
        public Vector3 position;
        public Quaternion rotation;
        public bool active;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => regions.Clear();

    private bool Contains(Vector2 point) => worldArea.Contains(point);
    private void Awake()
    {
        regions.Add(this);
        repeating = InArea<EnemySpawner>();
        triggered = InArea<AreaEnemySpawner>();
        timed = InArea<EnemyTimeSpawner>();
        points = InArea<EncounterSpawnPoint>();
        bosses = InArea<Boss2Encounter>();
        var managed = new HashSet<Enemy>();
        foreach (var boss in bosses) managed.Add(boss.ManagedBoss);
        foreach (var enemy in InArea<Enemy>())
            if (!managed.Contains(enemy)) placed.Add(new PlacedEnemy
            { enemy = enemy, position = enemy.transform.position, rotation = enemy.transform.rotation, active = enemy.gameObject.activeSelf });
        CLickTeleport.Transitioned += OnTravel;
    }

    private T[] InArea<T>() where T : Component
    {
        var result = new List<T>();
        foreach (var item in FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (item.gameObject.scene == gameObject.scene && Contains(item.transform.position)) result.Add(item);
        return result.ToArray();
    }

    private void Start()
    {
        started = true;
        ClearVisit();
        CheckPlayer();
    }
    private void Update() => CheckPlayer();
    private void OnTravel(Vector2 previous, Vector2 destination) { if (started) SetOccupied(Contains(destination)); }
    private void CheckPlayer()
    {
        if (!started || Manager.Instance?.player == null) return;
        SetOccupied(Contains(Manager.Instance.player.transform.position));
    }

    private void SetOccupied(bool inside)
    {
        if (inside == IsOccupied) return;
        IsOccupied = inside;
        if (!inside) { ClearVisit(); return; }
        foreach (var entry in placed)
        {
            if (entry.enemy == null || !entry.active) continue;
            entry.enemy.transform.SetPositionAndRotation(entry.position, entry.rotation);
            entry.enemy.gameObject.SetActive(true);
            var body = entry.enemy.GetComponent<Rigidbody2D>();
            if (body != null) body.position = entry.position;
            entry.enemy.Init();
        }
        foreach (var spawner in repeating) if (spawner != null) spawner.EnterVisit();
    }

    private void ClearVisit()
    {
        foreach (var encounter in timed) if (encounter != null) encounter.ResetForVisit();
        foreach (var point in points) if (point != null) point.CancelPendingSpawns();
        foreach (var spawner in repeating) if (spawner != null) spawner.ResetForVisit();
        foreach (var spawner in triggered) if (spawner != null) spawner.ResetForVisit();
        foreach (var boss in bosses) if (boss != null) boss.ResetForDeparture();
        foreach (var enemy in spawned) if (enemy != null) enemy.gameObject.SetActive(false);
        spawned.Clear();
        foreach (var entry in placed) if (entry.enemy != null) entry.enemy.gameObject.SetActive(false);
        foreach (var arrow in FindObjectsByType<EnemyArrowProjectile>(FindObjectsSortMode.None))
            if (Contains(arrow.Origin)) { arrow.gameObject.SetActive(false); Destroy(arrow.gameObject); }
    }

    internal static bool AllowsSpawning(Component source)
    {
        foreach (var region in regions)
            if (region != null && region.isActiveAndEnabled && region.gameObject.scene == source.gameObject.scene && region.Contains(source.transform.position))
                return region.IsOccupied;
        return true; // 관리 구역이 없는 다른 씬은 기존 동작을 유지한다.
    }

    /// <summary>
    /// 전투 입구를 막기 직전에 기존 적만 치웁니다. 방문/트리거/시간표/소환 대기 상태는 건드리지 않습니다.
    /// 사망 함수를 호출하지 않아 처치 보상이나 추가 드롭이 생기지 않습니다.
    /// </summary>
    internal static int ClearEnemiesForBarrier(Component source, Enemy preservedBoss = null)
    {
        if (source == null) return 0;
        CaveVisitReset region = regions.Find(r => r != null && r.isActiveAndEnabled &&
            r.gameObject.scene == source.gameObject.scene && r.Contains(source.transform.position));
        var trigger = source.GetComponent<Collider2D>();
        // 관리 구역이 없는 씬에서는 해당 전투 영역까지만 정리합니다.
        bool InScope(Vector2 position) => region != null ? region.Contains(position)
            : trigger != null && trigger.OverlapPoint(position);

        var targets = new HashSet<Enemy>();
        if (region != null)
        {
            // 소환 후 추적 이동으로 구역 경계를 벗어난 적도 포함합니다.
            targets.UnionWith(region.spawned);
            foreach (var entry in region.placed) if (entry.enemy != null) targets.Add(entry.enemy);
        }
        foreach (var enemy in FindObjectsByType<Enemy>(FindObjectsInactive.Exclude))
            if (enemy.gameObject.scene == source.gameObject.scene && InScope(enemy.transform.position)) targets.Add(enemy);
        int removed = 0;
        foreach (var enemy in targets)
        {
            if (enemy == null || enemy == preservedBoss || !enemy.gameObject.activeInHierarchy) continue;
            enemy.gameObject.SetActive(false); // 풀 재사용 및 퇴장 시 원래 복구 절차 유지
            removed++;
        }
        foreach (var arrow in FindObjectsByType<EnemyArrowProjectile>())
            if (arrow.gameObject.scene == source.gameObject.scene && InScope(arrow.Origin))
            { arrow.gameObject.SetActive(false); Destroy(arrow.gameObject); }
        return removed;
    }

    internal static void RegisterEnemy(Component source, Enemy enemy)
    {
        foreach (var region in regions)
            if (region != null && region.gameObject.scene == source.gameObject.scene && region.Contains(source.transform.position))
            { region.spawned.Add(enemy); return; }
    }

    private void OnDestroy()
    {
        CLickTeleport.Transitioned -= OnTravel;
        regions.Remove(this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(worldArea.center, worldArea.size);
    }
}
