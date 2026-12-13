using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.EventSystems;

/// 실제 플레이어/풀을 사용하되 상태를 복구하고 저장 파일을 쓰지 않는 회귀 검사.
public static class CombatSkillChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly Vector2 Origin = new Vector2(10000, 10000);
    public static string RingMovementResult { get; private set; }

    public static System.Collections.IEnumerator CheckRingMovement()
    {
        var manager = Manager.Instance;
        var skills = PlayerCombatSkills.Current;
        var controller = manager.player.GetComponent<PlayerController>();
        var body = manager.player.GetComponent<Rigidbody2D>();
        var aura = skills.GetComponent<CombatChargeAura>();
        var ring = (CombatChargeRing)typeof(CombatChargeAura).GetField("meleeRing", Private).GetValue(aura);
        var snapshot = skills.Capture();
        Vector3 position = manager.player.transform.position;
        Vector2 physicsPosition = body.position;
        var settings = InputSystem.settings;
        var focus = settings.editorInputBehaviorInPlayMode; var background = settings.backgroundBehavior;
        Keyboard keyboard = null;
        RingMovementResult = "Running";
        try
        {
            skills.Restore(new CombatSkillSaveData { heavyAttack = true, chainThrow = true });
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("Ring movement check");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D)); InputSystem.Update();
            float maxError = 0f, oldPhysicsError = 0f;
            for (int frame = 0; frame < 16; frame++)
            {
                yield return null;
                Call(aura, "LateUpdate");
                Vector3 expected = controller.VisualFootPosition + Vector3.up * skills.chargeRingYOffset;
                maxError = Mathf.Max(maxError, Vector3.Distance(ring.transform.position, expected));
                oldPhysicsError = Mathf.Max(oldPhysicsError, Vector3.Distance(controller.FootPosition, controller.VisualFootPosition));
            }
            float moved = Vector2.Distance(body.position, physicsPosition);
            RingMovementResult = moved > 0.05f && maxError < 0.001f
                ? $"PASS: moved {moved:F3}; ring/render error {maxError:F6}; physics/render gap {oldPhysicsError:F4}"
                : $"FAIL: moved {moved:F3}; ring/render error {maxError:F6}";
        }
        finally
        {
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            settings.editorInputBehaviorInPlayMode = focus; settings.backgroundBehavior = background;
            body.linearVelocity = Vector2.zero; body.position = physicsPosition;
            manager.player.transform.position = position;
            typeof(PlayerController).GetField("moveInput", Private).SetValue(controller, Vector2.zero);
            skills.Restore(snapshot);
            Call(aura, "LateUpdate");
        }
    }

    [MenuItem("Tools/Combat/Check Chain Polygon Geometry")]
    public static void CheckPolygonGeometry()
    {
        var type = typeof(Knife).Assembly.GetType("ChainPolygonBurst");
        var build = type.GetMethod("BuildFill", BindingFlags.Static | BindingFlags.NonPublic);
        var contains = type.GetMethod("Contains", BindingFlags.Static | BindingFlags.NonPublic);
        void Shape(Vector2[] points, float expectedArea, Vector2 inside, Vector2 outside)
        {
            var mesh = (Mesh)build.Invoke(null, new object[] { points });
            try
            {
                Check(mesh != null, "Polygon fill missing");
                var v = mesh.vertices; var indices = mesh.triangles;
                float area = 0;
                for (int i = 0; i < indices.Length; i += 3)
                    area += Vector3.Cross(v[indices[i + 1]] - v[indices[i]], v[indices[i + 2]] - v[indices[i]]).magnitude * 0.5f;
                Check(Mathf.Abs(area - expectedArea) < 0.001f, "Polygon fill area mismatch: " + area);
                Check((bool)contains.Invoke(null, new object[] { points, inside }), "Inside polygon missed");
                Check(!(bool)contains.Invoke(null, new object[] { points, outside }), "Outside polygon included");
            }
            finally { if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh); }
        }
        Shape(new[] { Vector2.zero, new Vector2(4, 0), new Vector2(4, 4), new Vector2(0, 4) },
            16, new Vector2(2, 2), new Vector2(5, 2));
        Shape(new[] { Vector2.zero, new Vector2(4, 0), new Vector2(4, 1), new Vector2(1, 1), new Vector2(1, 4), new Vector2(0, 4) },
            7, new Vector2(0.5f, 3), new Vector2(3, 3));
        Shape(new[] { Vector2.zero, new Vector2(4, 4), new Vector2(0, 4), new Vector2(4, 0) },
            8, new Vector2(2, 0.5f), new Vector2(0.5f, 2));
        Check(build.Invoke(null, new object[] { new[] { Vector2.zero, Vector2.right, Vector2.right * 2, Vector2.right * 3 } }) == null,
            "Collinear hits created an area");
        Debug.Log("Chain polygon geometry PASS: convex, concave, crossed path, collinear path; fill matches damage region.");
    }

    [MenuItem("Tools/Combat/Check Test Skill Option")]
    public static void CheckTestSkillOption()
    {
        var preview = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Temporary test skill option checks");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, preview);
            root.SetActive(false);
            var settings = root.AddComponent<GameplayTestSettings>();
            var skills = root.AddComponent<PlayerCombatSkills>();
            typeof(PlayerCombatSkills).GetField("testSettings", Private).SetValue(skills, settings);
            settings.enableTestGrants = settings.enableTestStat = true;
            Check(!skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Other test options unlocked skills");
            settings.enableTestSkills = true;
            Check(skills.HeavyAttackUnlocked && skills.ChainThrowUnlocked, "Test option failed to enable both skills");
            Check((bool)Call(skills, "TryUseChain"), "Test chain throw unusable");
            var saved = JsonUtility.FromJson<CombatSkillSaveData>(JsonUtility.ToJson(skills.Capture()));
            Check(!saved.heavyAttack && !saved.chainThrow, "Temporary skill unlock leaked into save");
            skills.Restore(saved);
            Check(skills.HeavyAttackUnlocked && skills.ChainThrowUnlocked, "Loading save overrode test access");
            settings.enableTestSkills = false;
            Check(!skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Turning test off retained temporary access");
            Check(!(bool)Call(skills, "TryUseChain"), "Locked chain throw still usable");
            settings.enableTestSkills = true;
            Check(skills.Unlock(CombatSkillReward.HeavyAttack), "Test mode swallowed Boss1 reward");
            Check(!skills.Unlock(CombatSkillReward.HeavyAttack), "Duplicate boss reward accepted");
            settings.enableTestSkills = false;
            Check(skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Earned/temporary rewards mixed");
            settings.enableTestSkills = true;
            Check(skills.Unlock(CombatSkillReward.ChainThrow), "Test mode swallowed Boss2 reward");
            saved = JsonUtility.FromJson<CombatSkillSaveData>(JsonUtility.ToJson(skills.Capture()));
            skills.Restore(saved); settings.enableTestSkills = false;
            Check(skills.HeavyAttackUnlocked && skills.ChainThrowUnlocked, "Earned rewards failed save round trip");
            skills.Restore(new CombatSkillSaveData { slamWave = true });
            Check(skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Legacy reward migration failed");
            Debug.Log("Test skill option PASS: live toggle, independent options, temporary unlock excluded from saves, boss rewards retained during test, load/legacy compatibility. No save file written.");
        }
        finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview); }
    }

    [MenuItem("Tools/Combat/Check Active Skills (Play Mode)")]
    public static void Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play mode only.");
        var manager = Manager.Instance;
        var progress = PlayerProgression.Current;
        var skills = progress.Combat;
        var previousSkills = skills.Capture();
        var testSettings = GameplayTestSettings.Current;
        bool previousTestSkills = testSettings != null && testSettings.enableTestSkills;
        var previousProgress = progress.CaptureProgression();
        var previousPassives = progress.Skills.CaptureState();
        var discoveries = new GameSaveData();
        GameSaveManager.Instance.Discoveries.Capture(discoveries);
        int originalKnives = manager.knifeNum;
        float originalHealth = manager.Vitality.Current;
        var root = new GameObject("Temporary active skill checks");
        var data = ScriptableObject.CreateInstance<EnemyData>();
        var prefab = manager.pool.prefabs.Select(p => p != null ? p.GetComponent<Enemy>() : null)
            .First(e => e != null && e.GetType() == typeof(Enemy));
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(prefab.Data), data);
        data.maxHealth = 10000; data.speed = 0; data.detectRange = 0; data.contactDamage = 0;
        data.combatSkillReward = CombatSkillReward.None; data.deathDrops = Array.Empty<EnemyItemDrop>();
        Knife knife = null;
        manager.Stats.SetModifier("CombatChecks", new StatValues { criticalChance = -100, skillDamage = 3 });
        try
        {
            if (testSettings != null) testSettings.enableTestSkills = false;
            skills.Restore(null);
            Check(!skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Legacy save unlocks skills");

            // 일반 적 3마리 처치로 기술이 해금되지 않아야 한다.
            for (int i = 0; i < 3; i++)
                Kill(Spawn(prefab, data, root.transform, Origin + Vector2.up * (10 + i * 3)));
            Check(!skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Normal enemies unlocked combat skills");

            // 실제 Boss 데이터 보상과 퇴장/벽 정리를 구분한다.
            data.combatSkillReward = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/Boss1.asset").combatSkillReward;
            var boss = Spawn(prefab, data, root.transform, Origin + Vector2.up * 25);
            boss.gameObject.SetActive(false);
            Check(!skills.HeavyAttackUnlocked, "Despawn granted boss reward");
            boss.gameObject.SetActive(true); boss.Init(); Kill(boss);
            Check(skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Boss1 reward missing or unlocked Boss2 reward");
            Check(!skills.Unlock(CombatSkillReward.HeavyAttack), "Duplicate reward accepted");
            data.combatSkillReward = AssetDatabase.LoadAssetAtPath<EnemyData>("Assets/Data/EnemyData/Boss2.asset").combatSkillReward;
            Kill(Spawn(prefab, data, root.transform, Origin + Vector2.up * 28));
            Check(skills.ChainThrowUnlocked, "Boss2 reward missing");
            data.combatSkillReward = CombatSkillReward.None;

            var line = new List<Enemy>();
            for (int i = 0; i < 7; i++)
            {
                var enemy = Spawn(prefab, data, root.transform, Origin + Vector2.right * (2 + i * 2));
                // 같은 적의 두 콜라이더가 걸려도 한 번만 맞아야 한다.
                enemy.gameObject.AddComponent<CircleCollider2D>().radius = 0.25f;
                line.Add(enemy);
            }
            Physics2D.SyncTransforms();
            var stats = manager.Stats.Current;
            float damage = stats.meleeDamage * skills.chainMeleeMultiplier + stats.skillDamage;
            float polygon = skills.chainPolygonDamage + damage;
            float squareDamage = polygon * (1f + skills.chainPolygonBonusPerHit);
            Check(Mathf.Approximately(skills.CurrentChainDamage, damage), "Chain attack bonus mismatch");
            Check(PlayerCombatSkills.PolygonMultiplier(2, 0.2f) == 0f, "Two hits enabled polygon");
            for (int hits = 3; hits <= 6; hits++)
                Check(Mathf.Approximately(PlayerCombatSkills.PolygonMultiplier(hits, 0.2f), 1f + 0.2f * (hits - 3)),
                    "Polygon bonus mismatch at " + hits);
            manager.Stats.SetModifier("CombatChecks", new StatValues { criticalChance = 100, skillDamage = 50 });
            Check(line[0].ReceivePlayerAttack(true) && line[0].CurrentHealth == data.maxHealth - 1f,
                "Normal knife scaled with bonus or critical chance");
            manager.Stats.SetModifier("CombatChecks", new StatValues { criticalChance = -100, skillDamage = 3 });
            line[0].Init();
            Check(line[0].ReceivePlayerAttack(false) && Mathf.Abs(line[0].CurrentHealth - (data.maxHealth - stats.meleeDamage)) < 0.01f,
                "Skill bonus leaked into normal melee");
            line[0].Init();
            int before = manager.knifeNum;
            Check((bool)Call(skills, "TryUseChain"), "Unlocked chain unusable");
            Check(!(bool)Call(skills, "TryUseChain"), "Cooldown ignored");
            knife = Launch(skills, Origin + new Vector2(0, data.centerOffset.y));
            for (int i = 0; i < 200 && knife.gameObject.activeSelf; i++)
            { Call(knife, "FixedUpdate"); Physics2D.SyncTransforms(); }
            Check(!knife.gameObject.activeSelf && manager.knifeNum == before, "Chain failed to return one knife");
            for (int i = 0; i < 7; i++)
            {
                float expected = i < 6 ? damage * Mathf.Pow(skills.bounceDamageRetention, i) : 0f;
                Check(Mathf.Abs((data.maxHealth - line[i].CurrentHealth) - expected) < 0.02f,
                    "Chain count / repeat / damage falloff mismatch at target " + i);
            }
            knife.KnifeCollect();
            Check(manager.knifeNum == before, "Double return duplicated knife");
            foreach (var enemy in line) enemy.Init();
            var wall = new GameObject("Blocking wall", typeof(BoxCollider2D));
            wall.transform.SetParent(root.transform);
            wall.transform.position = Origin + Vector2.right * 3;
            wall.GetComponent<BoxCollider2D>().size = new Vector2(0.3f, 8);
            Physics2D.SyncTransforms();
            knife = Launch(skills, Origin + new Vector2(0, data.centerOffset.y));
            for (int i = 0; i < 120 && knife.gameObject.activeSelf; i++)
            { Call(knife, "FixedUpdate"); Physics2D.SyncTransforms(); }
            Check(line[0].CurrentHealth < data.maxHealth && line.Skip(1).All(e => e.CurrentHealth == data.maxHealth),
                "Chain jumped through wall");
            Check(manager.knifeNum == before, "Wall termination lost knife");

            var hitUtility = typeof(PlayerAttack).Assembly.GetType("PlayerSkillHit");
            var area = hitUtility.GetMethod("Area", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (var enemy in line) enemy.Init();
            var seen = new HashSet<Enemy>();
            Vector2 start = Origin + new Vector2(0, data.centerOffset.y);
            Physics2D.SyncTransforms();
            area.Invoke(null, new object[] { start, Vector2.right, 8f, 70f, skills.CurrentHeavyDamage, seen });
            Check(seen.Count == 1 && line[1].CurrentHealth == data.maxHealth, "Heavy attack crossed wall / hit duplicate colliders");
            Check(Mathf.Abs((data.maxHealth - line[0].CurrentHealth) - (stats.meleeDamage * skills.heavyDamageMultiplier + stats.skillDamage)) < 0.02f,
                "Heavy damage multiplier / collider deduplication mismatch");

            // 타격 당시 위치로 닫힌 영역을 만들고 확대된 영역에도 같은 피해를 준다.
            Vector2 zone = Origin + Vector2.up * 60;
            var corners = new[] {
                Spawn(prefab, data, root.transform, zone), Spawn(prefab, data, root.transform, zone + Vector2.right * 4),
                Spawn(prefab, data, root.transform, zone + new Vector2(4, 4)), Spawn(prefab, data, root.transform, zone + Vector2.up * 4) };
            var inside = Spawn(prefab, data, root.transform, zone + new Vector2(2, 2));
            inside.gameObject.AddComponent<CircleCollider2D>().radius = 0.2f;
            var outside = Spawn(prefab, data, root.transform, zone + new Vector2(8, 2));
            var expandedEdge = Spawn(prefab, data, root.transform, zone + new Vector2(5.5f, 2));
            Physics2D.SyncTransforms();
            knife = Launch(skills, zone - Vector2.right);
            for (int i = 0; i < 3; i++) Call(knife, "HitChainEnemy", corners[i]);
            Check(inside.CurrentHealth == data.maxHealth, "Polygon fired before chain finished");
            typeof(Knife).GetField("remainingBounces", Private).SetValue(knife, 0);
            Call(knife, "HitChainEnemy", corners[3]);
            Check(Mathf.Abs(inside.CurrentHealth - (data.maxHealth - squareDamage)) < 0.01f,
                "Polygon fixed damage / collider deduplication failed");
            Check(outside.CurrentHealth == data.maxHealth, "Polygon hit outside target");
            Check(inside.IsStunned && expandedEdge.IsStunned && !outside.IsStunned, "Polygon stun did not match damage region");
            Check(inside.CanReceivePlayerAttack, "Stun incorrectly granted invulnerability");
            typeof(Enemy).GetField("stunnedUntil", Private).SetValue(inside, Time.time - 1f);
            Call(inside, "FixedUpdate");
            Check(!inside.IsStunned, "Stun did not expire");
            Call(inside, "StartAttack");
            inside.ApplyStun(1f);
            Check(typeof(Enemy).GetField("attackCoroutine", Private).GetValue(inside) == null &&
                typeof(Enemy).GetField("enemyAttackArea", Private).GetValue(inside) == null,
                "Stun left the pending attack/warning active");
            inside.Init();
            Check(!inside.IsStunned, "Pooled enemy retained stun");
            inside.ReceivePlayerFixedDamage(squareDamage);
            Check(Mathf.Abs(expandedEdge.CurrentHealth - (data.maxHealth - squareDamage)) < 0.01f,
                "Expanded polygon visual and damage region disagree");
            var burst = UnityEngine.Object.FindObjectsByType<ChainPolygonBurst>(FindObjectsSortMode.None)
                .First(e => Vector2.Distance(e.transform.position, zone + new Vector2(2, 2) + data.centerOffset) < 0.02f);
            Check(Mathf.Abs(burst.GetComponent<MeshFilter>().sharedMesh.bounds.size.x - 4f * skills.chainPolygonScale) < 0.01f,
                "Polygon visual was not scaled around its center");
            Call(knife, "FinishChain");
            Check(Mathf.Abs(inside.CurrentHealth - (data.maxHealth - squareDamage)) < 0.01f,
                "Polygon resolved more than once");

            Vector2 triangleZone = Origin + Vector2.up * 100;
            var triangle = new[] { Spawn(prefab, data, root.transform, triangleZone),
                Spawn(prefab, data, root.transform, triangleZone + Vector2.right * 4),
                Spawn(prefab, data, root.transform, triangleZone + Vector2.up * 4) };
            var triangleInside = Spawn(prefab, data, root.transform, triangleZone + new Vector2(1, 1));
            triangleInside.gameObject.AddComponent<CircleCollider2D>().radius = 0.2f;
            var triangleOutside = Spawn(prefab, data, root.transform, triangleZone + new Vector2(8, 8));
            Physics2D.SyncTransforms();
            knife = Launch(skills, triangleZone - Vector2.right);
            Call(knife, "HitChainEnemy", triangle[0]); Call(knife, "HitChainEnemy", triangle[1]);
            Call(knife, "FinishChain");
            Check(triangleInside.CurrentHealth == data.maxHealth, "Two targets produced polygon damage");
            knife = Launch(skills, triangleZone - Vector2.right);
            Call(knife, "HitChainEnemy", triangle[0]); Call(knife, "HitChainEnemy", triangle[1]);
            typeof(Knife).GetField("remainingBounces", Private).SetValue(knife, 0);
            Call(knife, "HitChainEnemy", triangle[2]);
            Check(Mathf.Abs(triangleInside.CurrentHealth - (data.maxHealth - polygon)) < 0.01f,
                "Exactly three targets did not produce one triangle hit");
            Check(triangleOutside.CurrentHealth == data.maxHealth, "Triangle damaged outside target");

            // 이동용 칼로 풀 재사용 시 연쇄 상태/트레일/물리 모드가 남지 않는다.
            knife = manager.pool.Get(0).GetComponent<Knife>();
            knife.transform.position = Origin + Vector2.down * 10; manager.knifeNum--;
            knife.Init(Vector2.right);
            Check(!knife.IsChainThrow && knife.GetComponent<Rigidbody2D>().bodyType == RigidbodyType2D.Dynamic &&
                knife.GetComponent<LineRenderer>().enabled, "Pool reuse retained chain behavior");
            Check(((List<Vector2>)typeof(Knife).GetField("chainPoints", Private).GetValue(knife)).Count == 0,
                "Pool reuse retained polygon points");
            knife.KnifeCollect();

            var save = (GameSaveData)Call(GameSaveManager.Instance, "Capture");
            Check(save.combatSkills != null && save.combatSkills.heavyAttack && save.combatSkills.chainThrow,
                "Save capture omitted combat skills");
            var json = JsonUtility.FromJson<GameSaveData>(JsonUtility.ToJson(save));
            skills.Restore(json.combatSkills);
            Check(skills.HeavyAttackUnlocked && skills.ChainThrowUnlocked, "Save round trip lost skills");
            skills.Restore(JsonUtility.FromJson<GameSaveData>("{\"version\":1}").combatSkills);
            Check(!skills.HeavyAttackUnlocked && !skills.ChainThrowUnlocked, "Legacy save migration failed");
            Debug.Log("Combat skill checks PASS: no early reward, Boss1/Boss2 rewards, despawn/duplicate guard, cooldown, 6 unique chain targets/falloff/multi-collider, wall blocking, heavy damage, pool reuse/refund, save capture/JSON/legacy. No save file written.");
        }
        finally
        {
            if (knife != null && knife.gameObject.activeSelf) knife.KnifeCollect();
            root.SetActive(false); UnityEngine.Object.Destroy(root); UnityEngine.Object.Destroy(data);
            manager.Stats.RemoveModifier("CombatChecks");
            progress.RestoreProgression(previousProgress); progress.Skills.RestoreState(previousPassives);
            skills.Restore(previousSkills); manager.knifeNum = originalKnives;
            if (testSettings != null) testSettings.enableTestSkills = previousTestSkills;
            manager.Vitality.RestoreHealth(originalHealth);
            GameSaveManager.Instance.Discoveries.Restore(discoveries);
        }
    }

    [MenuItem("Tools/Combat/Check Charge Inputs (Play Mode)")]
    public static void CheckInputs()
    {
        if (!Application.isPlaying || Manager.Instance == null || !Manager.Instance.CanAct || Time.timeScale <= 0)
            throw new InvalidOperationException("Run in an unpaused gameplay session, outside dialogues.");
        var manager = Manager.Instance;
        if (manager.isAttacking || manager.isKnifeStuck) throw new InvalidOperationException("Finish current attack first.");
        var skills = PlayerCombatSkills.Current;
        var attack = manager.player.GetComponentInChildren<PlayerAttack>();
        var shooter = UnityEngine.Object.FindAnyObjectByType<KnifeShoot>();
        var aura = skills.GetComponent<CombatChargeAura>();
        var controller = manager.player.GetComponent<PlayerController>();
        float normalSpeedMultiplier = controller.MovementSpeedMultiplier;
        var clicks = UnityEngine.Object.FindAnyObjectByType<ClickInteractor>();
        var events = EventSystem.current;
        bool eventsEnabled = events != null && events.enabled, clicksEnabled = clicks != null && clicks.enabled;
        var snapshot = skills.Capture();
        var testSettings = GameplayTestSettings.Current;
        bool previousTestSkills = testSettings != null && testSettings.enableTestSkills;
        int knives = manager.knifeNum;
        var existing = new HashSet<GameObject>(manager.pool.pools[0].Where(k => k != null && k.activeSelf));
        var settings = InputSystem.settings;
        var focus = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        float timescale = Time.timeScale;
        Mouse mouse = null;
        try
        {
            if (events != null) events.enabled = false;
            if (testSettings != null) testSettings.enableTestSkills = false;
            if (clicks != null) clicks.enabled = false;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            mouse = InputSystem.AddDevice<Mouse>("Combat input checks");
            var screen = new Vector2(Screen.width * 0.6f, Screen.height * 0.6f);
            void Buttons(bool left = false, bool right = false)
            {
                InputSystem.QueueStateEvent(mouse, new MouseState { position = screen }
                    .WithButton(MouseButton.Left, left).WithButton(MouseButton.Right, right));
                InputSystem.Update();
            }

            skills.Restore(null);
            Buttons(left: true); attack.AttackStart();
            Check(manager.isAttacking && !attack.IsCharging, "Locked skill changed normal attack");
            attack.CancelAttack();
            skills.Restore(new CombatSkillSaveData { heavyAttack = true, chainThrow = true });
            // 후딜 중 누르기/놓기를 받되 공격을 겹치지 않고 한 번만 예약한다.
            manager.isAttacking = true;
            attack.AttackStart(); Call(attack, "Update");
            Check(attack.IsCharging, "Attack recovery swallowed charge press");
            typeof(PlayerAttack).GetField("chargeStarted", Private).SetValue(attack, Time.time - 1f);
            Buttons(); Call(attack, "Update");
            Check(!attack.IsCharging && (bool)typeof(PlayerAttack).GetField("releaseQueued", Private).GetValue(attack),
                "Release during recovery was not buffered");
            Buttons(left: true); attack.AttackStart();
            Check(attack.IsCharging, "Queued release swallowed the next held press");
            manager.isAttacking = false; Call(attack, "Update");
            Check(manager.isAttacking && !(bool)typeof(PlayerAttack).GetField("releaseQueued", Private).GetValue(attack),
                "Buffered attack did not fire once after recovery");
            Check(attack.IsCharging, "Executing queued attack erased the next charge");
            attack.CancelAttack(); Buttons(left: true);
            attack.AttackStart();
            Check(attack.IsCharging && !manager.isAttacking, "Holding left also performed a normal attack");
            Check(Mathf.Approximately(controller.MovementSpeedMultiplier, normalSpeedMultiplier * skills.heavyChargeMoveMultiplier),
                "Charging did not apply walking slowdown");
            Call(aura, "LateUpdate");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.None, "Aura appeared before full charge");
            Check(aura.MeleeIndicatorVisible, "Melee ring missing before charge completion");
            typeof(PlayerAttack).GetField("chargeStarted", Private).SetValue(attack, Time.time - skills.heavyChargeTime * 0.5f);
            Call(aura, "LateUpdate");
            var meleeRing = (CombatChargeRing)typeof(CombatChargeAura).GetField("meleeRing", Private).GetValue(aura);
            var meleeVertices = meleeRing.GetComponent<MeshFilter>().sharedMesh.vertices;
            Check((meleeVertices[0].y + meleeVertices[1].y) * 0.5f < -0.17f &&
                (meleeVertices[meleeVertices.Length - 2].y + meleeVertices[meleeVertices.Length - 1].y) * 0.5f > 0.17f,
                "Melee charge arc does not erase clockwise from top");
            Check(Mathf.Abs(meleeRing.transform.position.y - (controller.VisualFootPosition.y + skills.chargeRingYOffset)) < 0.001f,
                "Foot rings do not use configured lower offset");
            typeof(PlayerAttack).GetField("chargeStarted", Private).SetValue(attack, Time.time - 1f);
            Check(attack.ChargeProgress == 1f, "Heavy charge not ready");
            Call(aura, "LateUpdate");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.Melee, "Charged melee aura missing");
            Check(!aura.MeleeIndicatorVisible, "Fully charged melee ring did not disappear");
            Buttons(); Call(attack, "Update");
            Check(manager.isAttacking && !attack.IsCharging, "Release failed to start heavy attack");
            Call(aura, "LateUpdate");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.None &&
                Mathf.Approximately(controller.MovementSpeedMultiplier, normalSpeedMultiplier), "Release retained aura/slowdown");
            attack.CancelAttack();
            Buttons(left: true); attack.AttackStart();
            Time.timeScale = 0; Call(attack, "Update");
            Call(aura, "LateUpdate");
            Check(!attack.IsCharging && !manager.isAttacking, "Pause did not cancel charge");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.None &&
                Mathf.Approximately(controller.MovementSpeedMultiplier, normalSpeedMultiplier), "Pause retained aura/slowdown");
            Time.timeScale = timescale;
            Buttons(); Call(attack, "Update");
            Check(!manager.isAttacking, "Cancelled charge fired after resume");

            // 우클릭 우선: 어느 스크립트가 먼저 Update되어도 좌클릭 충전이 겹치지 않는다.
            Buttons(left: true, right: true); attack.AttackStart(); Call(shooter, "Update");
            Check(!attack.IsCharging && !manager.isAttacking && shooter.IsAiming, "Simultaneous buttons started melee");
            shooter.CancelAim(); Buttons();
            Buttons(left: true); attack.AttackStart();
            Buttons(left: true, right: true); Call(shooter, "Update"); Call(attack, "Update");
            Check(!attack.IsCharging && !manager.isAttacking && shooter.IsAiming, "Right press failed to cancel melee charge");
            Check(Mathf.Approximately(controller.MovementSpeedMultiplier, normalSpeedMultiplier), "Right takeover retained melee slowdown");
            Buttons(right: true); Call(attack, "Update");
            Check(!manager.isAttacking, "Cancelled left release attacked during right aim");
            shooter.CancelAim(); Buttons();
            Buttons(left: true); attack.AttackStart();
            Buttons(left: true, right: true); Call(attack, "Update"); Call(shooter, "Update");
            Check(!attack.IsCharging && shooter.IsAiming, "Melee-first update broke right priority");
            // 우클릭 해제 프레임에도 조준 처리가 끝나기 전에는 좌클릭을 시작하지 않는다.
            Buttons(left: true); attack.AttackStart();
            Check(!attack.IsCharging && !manager.isAttacking, "Aim release frame allowed melee");
            shooter.CancelAim(); Buttons();

            Check(aura != null && ReferenceEquals(typeof(CombatChargeAura).GetField("shooter", Private).GetValue(aura), shooter),
                "Aura did not find root-level KnifeShoot");
            Check(GameObject.Find("Skill status") == null && GameObject.Find("Combat records") == null,
                "Old gauge/side panel still visible");
            manager.knifeNum = Mathf.Max(1, knives);
            Call(aura, "LateUpdate");
            Check(aura.ReadyIndicatorVisible, "Available chain throw missing foot marker");
            var innerBand = meleeRing.GetComponent<MeshFilter>().sharedMesh.vertices;
            var outerRing = (CombatChargeRing)typeof(CombatChargeAura).GetField("readyRing", Private).GetValue(aura);
            var outerBand = outerRing.GetComponent<MeshFilter>().sharedMesh.vertices;
            for (int i = 0; i < innerBand.Length; i += 2)
                Check(Vector3.Distance(innerBand[i + 1], outerBand[i]) < 0.0001f, "Charge ring borders have a gap/overlap");
            typeof(KnifeShoot).GetField("isAiming", Private).SetValue(shooter, true);
            typeof(KnifeShoot).GetField("aimStartedAt", Private).SetValue(shooter, Time.time - 2f);
            typeof(KnifeShoot).GetField("lastFireTime", Private).SetValue(shooter, Time.time - 10f);
            Check(shooter.ChargeProgress == 1f, "Throw charge not ready");
            Call(aura, "LateUpdate");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.Throw, "Charged throw aura missing");
            Check(!aura.ReadyIndicatorVisible, "Fully charged throw ring did not disappear");
            int available = manager.knifeNum;
            manager.knifeNum = 0; Call(aura, "LateUpdate");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.Throw, "Empty normal knife stock blocked skill aura");
            var travelKnife = manager.pool.Get(0).GetComponent<Knife>();
            travelKnife.transform.position = manager.player.transform.position;
            travelKnife.Init(Vector2.up);
            manager.isKnifeStuck = true; manager.knifeStuck = travelKnife.gameObject;
            int before = manager.knifeNum;
            Call(shooter, "Update");
            var chain = manager.pool.pools[0].Where(k => k != null && k.activeSelf && !existing.Contains(k))
                .Select(k => k.GetComponent<Knife>()).FirstOrDefault(k => k.IsChainThrow);
            Check(chain != null && manager.knifeNum == before && skills.ChainCooldownRemaining > 0 &&
                manager.isKnifeStuck && manager.knifeStuck == travelKnife.gameObject,
                "Charged release did not launch chain throw independently of teleport");
            chain.KnifeCollect();
            Check(manager.knifeNum == before && manager.isKnifeStuck, "Skill collection changed stock/teleport");
            travelKnife.KnifeCollect(); manager.knifeNum = available; before = available;
            typeof(KnifeShoot).GetField("isAiming", Private).SetValue(shooter, true);
            Call(aura, "LateUpdate");
            Check(aura.ActiveKind == CombatChargeAura.AuraKind.None, "Cooldown displayed ready aura");
            Check(!aura.ReadyIndicatorVisible, "Cooldown retained foot marker");
            float cooldown = skills.ChainCooldownRemaining;
            typeof(KnifeShoot).GetField("lastFireTime", Private).SetValue(shooter, Time.time - 10f);
            Call(shooter, "Update");
            var ordinary = manager.pool.pools[0].Where(k => k != null && k.activeSelf && !existing.Contains(k))
                .Select(k => k.GetComponent<Knife>()).FirstOrDefault();
            Check(ordinary != null && !ordinary.IsChainThrow && manager.knifeNum == before - 1,
                "Cooldown charge release did not fall back to a normal knife");
            Check(Mathf.Approximately(cooldown, skills.ChainCooldownRemaining), "Normal fallback restarted skill cooldown");
            ordinary.KnifeCollect();
            typeof(PlayerCombatSkills).GetField("nextChainAt", Private).SetValue(skills, Time.time - 1f);
            Call(aura, "LateUpdate");
            Check(aura.ReadyIndicatorVisible, "Foot marker failed to return after cooldown");
            // 오래 누른 상태에서 쿨타임이 끝나도 그 시점부터 다시 한 바퀴 충전해야 한다.
            var nextChain = typeof(PlayerCombatSkills).GetField("nextChainAt", Private);
            typeof(KnifeShoot).GetField("isAiming", Private).SetValue(shooter, true);
            typeof(KnifeShoot).GetField("aimStartedAt", Private).SetValue(shooter, Time.time - 10f);
            nextChain.SetValue(skills, Time.time + 1f); Call(aura, "LateUpdate");
            Check(shooter.ChargeProgress == 0f && !aura.ReadyIndicatorVisible, "Cooldown time counted as charging");
            nextChain.SetValue(skills, Time.time); Call(aura, "LateUpdate");
            Check(shooter.ChargeProgress == 0f && aura.ReadyIndicatorVisible && !shooter.IsChargedThrowReady,
                "Cooldown completion instantly readied charged throw");
            nextChain.SetValue(skills, Time.time - skills.throwChargeTime * 0.5f); Call(aura, "LateUpdate");
            Check(Mathf.Abs(shooter.ChargeProgress - 0.5f) < 0.001f && aura.ReadyIndicatorVisible && !shooter.IsChargedThrowReady,
                "Post-cooldown half charge failed");
            var throwRing = (CombatChargeRing)typeof(CombatChargeAura).GetField("readyRing", Private).GetValue(aura);
            var throwVertices = throwRing.GetComponent<MeshFilter>().sharedMesh.vertices;
            Check((throwVertices[0].y + throwVertices[1].y) * 0.5f < -0.28f,
                "Throw ring is not the larger clockwise arc");
            nextChain.SetValue(skills, Time.time - skills.throwChargeTime - 0.01f); Call(aura, "LateUpdate");
            Check(shooter.IsChargedThrowReady && !aura.ReadyIndicatorVisible && aura.ActiveKind == CombatChargeAura.AuraKind.Throw,
                "Throw became ready before/after its ring disappeared");
            Debug.Log("Combat input checks PASS: locked normal attack; melee charge/release; 70% walking multiplier and restoration; aura only when ready; distinct melee/throw aura; pause/empty/cooldown cleanup; no side panels; charged throw/refund. Input settings restored; no save file written.");
        }
        finally
        {
            attack.CancelAttack(); shooter.CancelAim();
            if (aura != null) Call(aura, "LateUpdate");
            foreach (var obj in manager.pool.pools[0])
                if (obj != null && obj.activeSelf && !existing.Contains(obj)) obj.GetComponent<Knife>().KnifeCollect();
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            settings.editorInputBehaviorInPlayMode = focus; settings.backgroundBehavior = background;
            Time.timeScale = timescale;
            skills.Restore(snapshot); manager.knifeNum = knives;
            if (testSettings != null) testSettings.enableTestSkills = previousTestSkills;
            if (events != null) events.enabled = eventsEnabled;
            if (clicks != null) clicks.enabled = clicksEnabled;
        }
    }

    // 월드에서 충전 완료한 뒤 UI 위에서 놓는 입력과, UI에서 시작한 입력을 구분한다.
    public static bool CheckChargedReleaseOverUI(bool startOverUI = false)
    {
        var manager = Manager.Instance;
        Check(Application.isPlaying && manager != null && manager.CanAct && !manager.isAttacking, "Use idle gameplay session");
        var skills = PlayerCombatSkills.Current;
        var shooter = UnityEngine.Object.FindAnyObjectByType<KnifeShoot>();
        var clicks = UnityEngine.Object.FindAnyObjectByType<ClickInteractor>();
        var originalEvents = EventSystem.current;
        bool clicksEnabled = clicks != null && clicks.enabled, eventsEnabled = originalEvents != null && originalEvents.enabled;
        var settings = InputSystem.settings;
        var focus = settings.editorInputBehaviorInPlayMode; var background = settings.backgroundBehavior;
        var snapshot = skills.Capture(); int knives = manager.knifeNum;
        var existing = new HashSet<GameObject>(manager.pool.pools[0].Where(k => k != null && k.activeSelf));
        GameObject ui = null; Mouse mouse = null;
        try
        {
            if (clicks != null) clicks.enabled = false;
            if (originalEvents != null) originalEvents.enabled = false;
            ui = new GameObject("Temporary combat UI input check", typeof(EventSystem), typeof(CombatPointerCheckModule));
            var events = ui.GetComponent<EventSystem>();
            var module = ui.GetComponent<CombatPointerCheckModule>();
            typeof(EventSystem).GetField("m_CurrentInputModule", Private).SetValue(events, module);
            module.OverUI = startOverUI;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            mouse = InputSystem.AddDevice<Mouse>("Charged release UI check");
            Vector2 pointer = Camera.main.WorldToScreenPoint(manager.player.transform.position + Vector3.up * 3);
            skills.Restore(new CombatSkillSaveData { heavyAttack = true, chainThrow = true });
            manager.knifeNum = Mathf.Max(1, knives);
            shooter.CancelAim();
            typeof(KnifeShoot).GetField("lastFireTime", Private).SetValue(shooter, Time.time - 10f);
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer }.WithButton(MouseButton.Right, true));
            InputSystem.Update(); Call(shooter, "Update");
            if (!startOverUI)
            {
                typeof(KnifeShoot).GetField("aimStartedAt", Private).SetValue(shooter, Time.time - 2f);
                Check(shooter.IsChargedThrowReady, "Reproduction never reached gold ready state");
            }
            module.OverUI = true;
            Check(EventSystem.current.IsPointerOverGameObject(), "UI hover fixture failed");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = pointer });
            InputSystem.Update(); Call(shooter, "Update");
            return manager.pool.pools[0].Any(k => k != null && k.activeSelf && !existing.Contains(k) && k.GetComponent<Knife>().IsChainThrow);
        }
        finally
        {
            shooter.CancelAim();
            foreach (var obj in manager.pool.pools[0])
                if (obj != null && obj.activeSelf && !existing.Contains(obj)) obj.GetComponent<Knife>().KnifeCollect();
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            if (ui != null) { ui.SetActive(false); UnityEngine.Object.Destroy(ui); }
            skills.Restore(snapshot); manager.knifeNum = knives;
            settings.editorInputBehaviorInPlayMode = focus; settings.backgroundBehavior = background;
            if (originalEvents != null) originalEvents.enabled = eventsEnabled;
            if (clicks != null) clicks.enabled = clicksEnabled;
        }
    }

    public static void CheckKnifeReuse()
    {
        var manager = Manager.Instance;
        Check(Application.isPlaying && manager != null, "Play mode required");
        int knives = manager.knifeNum;
        var knife = manager.pool.Get(0).GetComponent<Knife>();
        var wall = new GameObject("Temporary old knife position wall", typeof(BoxCollider2D));
        Vector2 old = Origin + Vector2.up * 160, destination = old + Vector2.right * 20;
        try
        {
            wall.transform.position = old;
            wall.GetComponent<BoxCollider2D>().size = Vector2.one;
            knife.transform.position = old;
            knife.GetComponent<Rigidbody2D>().position = old;
            knife.InitChain(Vector2.right, PlayerCombatSkills.Current); manager.knifeNum--;
            knife.KnifeCollect(); Physics2D.SyncTransforms();
            knife = manager.pool.Get(0).GetComponent<Knife>();
            // Shoot와 똑같이 Transform만 옮기고 Init을 호출한다. 검사 쪽에서 물리 좌표를 보정하지 않는다.
            knife.transform.position = destination;
            knife.InitChain(Vector2.right, PlayerCombatSkills.Current); manager.knifeNum--;
            var rb = knife.GetComponent<Rigidbody2D>();
            Check(Vector2.Distance(rb.position, destination) < 0.01f, "Reused knife kept old physics position");
            Call(knife, "FixedUpdate");
            Check(knife.gameObject.activeSelf && rb.position.x > destination.x,
                "Reused chain knife disappeared at its previous wall position");
            knife.KnifeCollect();
            knife = manager.pool.Get(0).GetComponent<Knife>();
            knife.transform.position = destination + Vector2.up * 5;
            knife.Init(Vector2.right); manager.knifeNum--;
            Check(Vector2.Distance(knife.GetComponent<Rigidbody2D>().position, destination + Vector2.up * 5) < 0.01f,
                "Normal knife reuse kept old physics position");
            Debug.Log("Knife reuse PASS: old wall position cleared, chain survives first tick, normal throw starts at new position.");
        }
        finally
        {
            knife.KnifeCollect(); manager.knifeNum = knives;
            wall.SetActive(false); UnityEngine.Object.Destroy(wall);
        }
    }

    private static Knife Launch(PlayerCombatSkills skills, Vector2 position)
    {
        var knife = Manager.Instance.pool.Get(0).GetComponent<Knife>();
        knife.transform.SetParent(null); knife.transform.position = position;
        knife.GetComponent<Rigidbody2D>().position = position;
        Manager.Instance.knifeNum--;
        knife.InitChain(Vector2.right, skills);
        return knife;
    }

    private static Enemy Spawn(Enemy prefab, EnemyData data, Transform parent, Vector2 point)
    {
        var enemy = UnityEngine.Object.Instantiate(prefab, point, Quaternion.identity, parent);
        typeof(Enemy).GetField("enemyData", Private).SetValue(enemy, data);
        enemy.Init();
        return enemy;
    }

    private static void Kill(Enemy enemy) => enemy.ReceivePlayerAttack(false, 100000f);
    private static object Call(object target, string name, params object[] args) =>
        target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Check(bool valid, string message) { if (!valid) throw new InvalidOperationException(message); }
}

// 검사에서만 쓰는 포인터 모듈. 씬/프리팹에는 저장하지 않는다.
public sealed class CombatPointerCheckModule : BaseInputModule
{
    public bool OverUI;
    public override void Process() { }
    public override bool IsPointerOverGameObject(int pointerId) => OverUI;
}
