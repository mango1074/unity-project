using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CombatSettingsChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Check(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    private static void Call(object obj, string method) => obj.GetType().GetMethod(method, Private).Invoke(obj, null);
    private static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Private).SetValue(obj, value);

    public static string CheckStats()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Edit mode only");
        var settings = GameplayTestSettings.Current;
        bool mode = settings.enableTestStat;
        bool speedOnly = settings.enableTestMoveSpeed;
        bool grants = settings.enableTestGrants;
        var source = AssetDatabase.LoadAssetAtPath<PlayerStatData>("Assets/Data/Stats/PlayerBaseStats.asset");
        string before = EditorJsonUtility.ToJson(source);
        var data = UnityEngine.Object.Instantiate(source);
        data.values = StatValues.Default; data.maxKnifeCount = 2; data.maxPillarCount = 4;
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            settings.enableTestStat = false;
            settings.enableTestMoveSpeed = false;
            settings.enableTestGrants = true; // 지급만 켜도 일반 스탯을 사용해야 합니다.
            var go = new GameObject("Temporary stats check"); SceneManager.MoveGameObjectToScene(go, preview);
            var stats = go.AddComponent<PlayerStats>(); Set(stats, "baseData", data); Call(stats, "Awake");
            Check(stats.Current.moveSpeed == 5 && stats.Current.attackInterval == 0.5f, "Normal base stats");
            Check(stats.MaxKnifeCount == 2 && stats.MaxPillarCount == 4, "Base capacities");
            stats.SetModifier("check", new StatValues { moveSpeed = 2, attackInterval = -0.2f, meleeDamage = 3 });
            Check(stats.Current.moveSpeed == 7 && Mathf.Approximately(stats.Current.attackInterval, 0.3f), "Normal bonuses");
            settings.enableTestGrants = false;
            settings.enableTestMoveSpeed = true; Call(stats, "Update");
            Check(stats.Current.moveSpeed == 15 && Mathf.Approximately(stats.Current.attackInterval, 0.3f),
                "Movement test changed attack interval");
            settings.enableTestStat = true; Call(stats, "Update");
            Check(stats.Current.moveSpeed == 15 && stats.Current.attackInterval == 0.1f && stats.Current.meleeDamage == 8, "Test override only two fields");
            settings.enableTestMoveSpeed = false;
            settings.enableTestGrants = true; Call(stats, "Update");
            Check(stats.Current.moveSpeed == 15 && stats.Current.attackInterval == 0.1f, "Both toggles enabled");
            settings.enableTestGrants = false;
            settings.enableTestStat = false; Call(stats, "Update");
            Check(stats.Current.moveSpeed == 7 && Mathf.Approximately(stats.Current.attackInterval, 0.3f), "Toggle restores normal bonuses");
            data.maxKnifeCount = -2; data.maxPillarCount = 0;
            Check(stats.MaxKnifeCount == 0 && stats.MaxPillarCount == 0, "Zero capacity safety");
            Check(before == EditorJsonUtility.ToJson(source), "Original asset was modified");
            return "Independent grant/stat toggle combinations passed. Normal 5/0.5 + bonuses => 7/0.3; test => 15/0.1; OFF restores 7/0.3. Damage/capacities preserved, asset unchanged.";
        }
        finally { settings.enableTestStat = mode; settings.enableTestMoveSpeed = speedOnly; settings.enableTestGrants = grants; EditorSceneManager.ClosePreviewScene(preview); UnityEngine.Object.DestroyImmediate(data); }
    }

    // 실제 저장 없이 Play에서 임시 객체와 데이터 복사본만 이용합니다.
    public static string CheckRuntimeFlow()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play mode only");
        var manager = Manager.Instance;
        var stats = manager.Stats;
        var shooter = UnityEngine.Object.FindAnyObjectByType<KnifeShoot>();
        var queue = (Queue<GameObject>)typeof(KnifeShoot).GetField("installedPillars", Private).GetValue(shooter);
        Check(queue.Count == 0 && !manager.isKnifeStuck, "Run in a fresh Play session");
        var original = (PlayerStatData)typeof(PlayerStats).GetField("baseData", Private).GetValue(stats);
        var data = UnityEngine.Object.Instantiate(original); data.maxKnifeCount = 2; data.maxPillarCount = 2;
        int remaining = manager.knifeNum;
        var temporaries = new List<GameObject>();
        var random = UnityEngine.Random.state;
        try
        {
            Set(stats, "baseData", data); manager.knifeNum = 0;
            Call(shooter, "Shoot"); Check(manager.knifeNum == 0, "Throw with zero knives");
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Temporary knife check"); go.SetActive(false); temporaries.Add(go);
                go.AddComponent<Rigidbody2D>(); go.AddComponent<LineRenderer>();
                var knife = go.AddComponent<Knife>(); Call(knife, "Awake");
                knife.KnifeCollect(); knife.KnifeCollect();
            }
            Check(manager.knifeNum == 2, "Knife recovery exceeded capacity");
            for (int i = 0; i < 3; i++) { Call(shooter, "InstallPillar"); foreach (var p in queue) if (!temporaries.Contains(p)) temporaries.Add(p); }
            Check(queue.Count == 2, "Pillar capacity");
            data.maxPillarCount = 0; Call(shooter, "InstallPillar"); Check(queue.Count == 2, "Zero pillar capacity installed a new object");

            var bossGo = new GameObject("Temporary boss chain check"); bossGo.SetActive(false); temporaries.Add(bossGo);
            var boss = bossGo.AddComponent<Boss2>();
            typeof(Enemy).GetField("rb", Private).SetValue(boss, bossGo.AddComponent<Rigidbody2D>());
            typeof(Enemy).GetField("enemyData", Private).SetValue(boss, AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/Boss2.asset"));
            typeof(Enemy).GetField("target", Private).SetValue(boss, manager.player.GetComponent<Rigidbody2D>());
            var attackMethod = typeof(Boss2).GetMethod("AttackRoutine", Private);
            var countField = typeof(Boss2).GetField("completedNormalAttacks", Private);
            var specialField = typeof(Boss2).GetField("specialInProgress", Private);
            // 타격/스킬의 내부 애니메이션은 실행하지 않고, 완료 시 코루틴 연결과 대기 여부를 확인합니다.
            var first = (IEnumerator)attackMethod.Invoke(boss, null);
            Check(first.MoveNext() && first.Current is IEnumerator, "First slam missing");
            Check(!first.MoveNext() && (int)countField.GetValue(boss) == 1, "First attack has extra cooldown");
            Check((bool)typeof(Boss2).GetMethod("CanAttack", Private).Invoke(boss, null), "Normal attack cooldown remains");
            var second = (IEnumerator)attackMethod.Invoke(boss, null);
            Check(second.MoveNext() && second.Current is IEnumerator, "Second slam missing");
            Check(second.MoveNext() && second.Current is IEnumerator && (bool)specialField.GetValue(boss), "Special must start in same coroutine");
            Check(!second.MoveNext() && (int)countField.GetValue(boss) == 0, "Special did not reset normal count");
            foreach (bool phaseTwo in new[] { false, true })
            {
                Set(boss, "attackPhaseTwo", phaseTwo);
                var slams = (IEnumerator)typeof(Boss2).GetMethod("GroundSlamRoutine", Private).Invoke(boss, null);
                int steps = 0;
                while (slams.MoveNext()) { Check(slams.Current is IEnumerator, "Extra slam recovery delay"); steps++; }
                Check(steps == (phaseTwo ? 3 : 2), "Phase slam count changed");
            }
            return "Knife recovery capped at 2 (duplicate recovery safe); pillar oldest replacement capped at 2, zero blocks placement; normal -> normal -> special has no intervening cooldown or movement state.";
        }
        finally
        {
            Set(stats, "baseData", original); manager.knifeNum = remaining; queue.Clear();
            foreach (var go in temporaries) if (go != null) UnityEngine.Object.Destroy(go);
            UnityEngine.Object.Destroy(data); UnityEngine.Random.state = random;
        }
    }
}
