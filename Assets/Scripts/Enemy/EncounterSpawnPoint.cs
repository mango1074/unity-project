using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// 호출 때 받은 적 프리팹을 자신의 위치에 소환한다. 이전 적의 생존 여부와 무관하다.
[DisallowMultipleComponent]
public class EncounterSpawnPoint : MonoBehaviour
{
    [SerializeField, Min(0f)] private float emergenceDuration = 3f;
    [SerializeField] private Vector2 groundOffset = new Vector2(0f, -1f);
    [SerializeField] private DirtSpawnEffect dirtEffectPrefab;
    private sealed class Request
    {
        public DirtSpawnEffect effect;
        public Action<Enemy> completed;
    }
    private readonly List<Request> requests = new List<Request>();
    public int PendingCount => requests.Count;

    public bool CanSpawn(Enemy prefab)
    {
        if (dirtEffectPrefab == null)
            dirtEffectPrefab = Resources.Load<DirtSpawnEffect>("EnemySpawn/DirtSpawnEffect");
        return isActiveAndEnabled && CaveVisitReset.AllowsSpawning(this) && prefab != null && !prefab.gameObject.scene.IsValid()
            && prefab.gameObject.activeSelf && dirtEffectPrefab != null;
    }

    /// <summary>예: point.Spawn(enemy2Prefab). 실패/취소 시 콜백에 null을 전달한다.</summary>
    public bool Spawn(Enemy prefab, Action<Enemy> onCompleted = null)
    {
        if (!CanSpawn(prefab)) return false;
        var request = new Request { completed = onCompleted };
        requests.Add(request);
        StartCoroutine(SpawnRoutine(prefab, transform.position, request));
        return true;
    }

    private IEnumerator SpawnRoutine(Enemy prefab, Vector3 position, Request request)
    {
        Enemy enemy = null;
        bool ready = false;
        try
        {
            request.effect = Instantiate(dirtEffectPrefab, position + (Vector3)groundOffset, Quaternion.identity);
            float elapsed = 0f;
            // 0초 설정도 호출한 쪽의 카운터 처리가 끝난 다음 완료한다.
            do
            {
                request.effect.Animate(elapsed);
                yield return null;
                elapsed += Time.deltaTime;
            } while (elapsed < emergenceDuration);

            // 공용 풀의 재사용과 전투 소유권이 섞이지 않도록 이 전투용 인스턴스를 만든다.
            enemy = Instantiate(prefab, position, Quaternion.identity);
            enemy.Init();
            CaveVisitReset.RegisterEnemy(this, enemy);
            ready = true;
        }
        finally
        {
            if (!ready && enemy != null) Destroy(enemy.gameObject);
            Finish(request, ready ? enemy : null);
        }
    }

    private void Finish(Request request, Enemy enemy)
    {
        if (!requests.Remove(request)) return;
        if (request.effect != null) Destroy(request.effect.gameObject);
        request.completed?.Invoke(enemy);
    }

    public void CancelPendingSpawns()
    {
        // 먼저 요청 목록을 비워 StopAllCoroutines의 finally에서도 중복 통지하지 않는다.
        Request[] cancelled = requests.ToArray();
        requests.Clear();
        StopAllCoroutines();
        foreach (Request request in cancelled)
        {
            if (request.effect != null) Destroy(request.effect.gameObject);
            request.completed?.Invoke(null);
        }
    }
    private void OnDisable() => CancelPendingSpawns();
}
