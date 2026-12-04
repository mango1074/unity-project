using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// 별도 임시 씬에서만 전투 진입/정리/포탈 조건을 확인합니다. 사용자 씬/저장 데이터는 변경하지 않습니다.
public static class EncounterBarrierChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    [MenuItem("Tools/Enemy/Check Encounter Barriers (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play mode only.");
        var scene = SceneManager.CreateScene("Temporary encounter barrier checks");
        var root = new GameObject("Isolated encounter checks");
        root.SetActive(false);
        SceneManager.MoveGameObjectToScene(root, scene);
        var center = new Vector3(10000, 10000, 0);
        EnemyTimeSpawner timed = null;
        try
        {
            GameObject Child(string name, Vector3 position)
            {
                var obj = new GameObject(name); obj.transform.SetParent(root.transform);
                obj.transform.position = position; return obj;
            }
            var normalPrefab = Prefab("Enemy1").GetComponent<Enemy>();
            var bossPrefab = Prefab("Boss1").GetComponent<Enemy>();
            var boss = UnityEngine.Object.Instantiate(Prefab("Boss2"), root.transform).GetComponent<Boss2>();
            boss.transform.position = center;
            var encounter = Child("Boss encounter", center).AddComponent<Boss2Encounter>();
            encounter.GetComponent<BoxCollider2D>().size = new Vector2(20, 20);
            var wall = Child("Boss wall", center);
            Set(encounter, "boss", boss); Set(encounter, "entranceWall", wall);

            var passage = Child("Passage", center + Vector3.up * 7).AddComponent<BossDepthPassage>();
            var indicator = Child("Portal indicator", center);
            Set(passage, "encounter", encounter); Set(passage, "indicator", indicator);
            Set(passage, "destination", Child("Destination", center + Vector3.right * 100).transform);

            var spawnerObject = Child("Used one-shot and repeating state", center + Vector3.left * 3);
            var sequence = spawnerObject.AddComponent<EnemySpawnSequence>();
            var area = spawnerObject.AddComponent<AreaEnemySpawner>();
            var repeating = spawnerObject.AddComponent<EnemySpawner>();
            var old = UnityEngine.Object.Instantiate(normalPrefab, spawnerObject.transform);
            old.transform.position = center;
            var outside = UnityEngine.Object.Instantiate(normalPrefab, root.transform);
            outside.transform.position = center + Vector3.right * 50;
            var region = Child("Visit region", center).AddComponent<CaveVisitReset>();
            Set(region, "worldArea", new Rect((Vector2)center - Vector2.one * 15, Vector2.one * 30));

            timed = Child("Timed encounter", center).AddComponent<EnemyTimeSpawner>();
            var timeWall = Child("Timed wall", center); timeWall.SetActive(false);
            var point = Child("Encounter spawn point", center).AddComponent<EncounterSpawnPoint>();
            Set(timed, "caveWall", timeWall); Set(timed, "bossSpawnPoint", point);
            Set(timed, "bossEnemy", null); Set(timed, "bossPrefab", bossPrefab);
            Set(timed, "schedule", new List<EnemyTimeSpawner.SpawnEntry> {
                new EnemyTimeSpawner.SpawnEntry { time = 0, enemy = null, enemyPrefab = normalPrefab, spawnPoint = point },
                new EnemyTimeSpawner.SpawnEntry { time = 10, enemy = null, enemyPrefab = normalPrefab, spawnPoint = point }
            });
            root.SetActive(true);
            // Start/FixedUpdate가 돌기 전 한 호출 안에서 검사하므로 실제 플레이에 개입하지 않습니다.
            typeof(CaveVisitReset).GetProperty("IsOccupied").SetValue(region, true);
            Set(area, "hasTriggered", true); Set(repeating, "timer", 2.75f);
            typeof(CaveVisitReset).GetMethod("RegisterEnemy", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { sequence, old });
            // 소환된 적이 추적 중 원래 구역 밖으로 이동한 경우도 정리되어야 합니다.
            old.transform.position = center + Vector3.left * 40;
            Call(passage, "LateUpdate");
            Check(!indicator.activeSelf && !passage.GetComponent<Collider2D>().enabled, "Portal visible before fight");

            timed.BeginEncounter();
            Check(timeWall.activeSelf && timed.State == EnemyTimeSpawner.EncounterState.Running, "Timed entry did not start");
            Check(!old.gameObject.activeSelf && !old.IsDead, "Timed barrier must despawn without killing");
            Check(outside.gameObject.activeSelf, "Outside region enemy was removed");
            Check(area.HasTriggered && (float)Get(repeating, "timer") == 2.75f, "Spawner progress was reset");
            Check(timed.PendingSpawns == 1 && point.PendingCount == 1 && (int)Get(timed, "nextEntry") == 1,
                "New encounter spawns were removed/cancelled");
            Set(timed, "elapsed", 3f);

            old.gameObject.SetActive(true);
            encounter.BeginEncounter();
            Check(wall.activeSelf && encounter.State == Boss2Encounter.EncounterState.Entering && boss.gameObject.activeSelf,
                "Boss barrier must preserve entering boss");
            Check(!old.gameObject.activeSelf && !old.IsDead && outside.gameObject.activeSelf, "Boss barrier scope or death reward regression");
            Check(area.HasTriggered && (float)Get(repeating, "timer") == 2.75f && timed.Elapsed == 3f &&
                timed.PendingSpawns == 1 && point.PendingCount == 1 && (int)Get(timed, "nextEntry") == 1,
                "Barrier reset another spawn sequence/timeline");

            Set(encounter, "state", Boss2Encounter.EncounterState.Fighting);
            boss.transform.position = center + Vector3.right * 6;
            Call(passage, "LateUpdate");
            Check(!indicator.activeSelf && !passage.GetComponent<Collider2D>().enabled && passage.transform.position == center,
                "Portal follows boss or is usable during fight");
            typeof(Enemy).GetField("isDying", Private).SetValue(boss, true);
            Call(encounter, "Update"); Call(passage, "LateUpdate");
            Check(encounter.State == Boss2Encounter.EncounterState.Completed && !wall.activeSelf && indicator.activeSelf &&
                passage.GetComponent<Collider2D>().enabled && passage.transform.position == center, "Clear portal not at room center");
            Call(encounter, "ResetForDeparture"); Call(passage, "LateUpdate");
            Check(!indicator.activeSelf && !passage.GetComponent<Collider2D>().enabled, "Portal remains unlocked after visit reset");
            Debug.Log("Encounter barrier checks PASS: timed/boss entry cleanup, boss preserved, other region untouched, no kill reward, spawner flags/timers/pending timeline preserved; portal hidden before/during fight, fixed center after defeat, hidden on reset.");
        }
        finally
        {
            if (timed != null) timed.CancelEncounter();
            root.SetActive(false);
            SceneManager.UnloadSceneAsync(scene);
        }
    }

    private static GameObject Prefab(string name) => AssetDatabase.FindAssets(name + " t:Prefab")
        .Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileNameWithoutExtension(p) == name)
        .Select(AssetDatabase.LoadAssetAtPath<GameObject>).First(p => p.GetComponent<Enemy>() != null);
    private static object Get(object target, string name) => target.GetType().GetField(name, Private).GetValue(target);
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Private).SetValue(target, value);
    private static void Call(object target, string name) => target.GetType().GetMethod(name, Private).Invoke(target, null);
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
