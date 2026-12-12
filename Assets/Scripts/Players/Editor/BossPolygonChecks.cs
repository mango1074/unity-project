using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class BossPolygonChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object Call(Boss2 boss, string name, params object[] args) => typeof(Boss2).GetMethod(name, Private).Invoke(boss, args);
    private static void Set(Boss2 boss, string name, object value) => typeof(Boss2).GetField(name, Private).SetValue(boss, value);
    private static void Require(bool valid, string message) { if (!valid) throw new Exception(message); }

    public static string Run()
    {
        Require(Application.isPlaying && Time.deltaTime > 0f, "Run in gameplay");
        var arena = UnityEngine.Object.FindFirstObjectByType<BossMeteorArena>();
        Require(arena != null, "Arena missing");
        var root = new GameObject("Temporary polygon checks");
        var dummy = new GameObject("Polygon target", typeof(Rigidbody2D));
        dummy.transform.SetParent(root.transform);
        var target = dummy.GetComponent<Rigidbody2D>(); target.simulated = false;
        target.position = arena.Area.center;
        var boss = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<Boss2>("Assets/Prefabs/Boss2.prefab"),
            (Vector3)(arena.Area.center + Vector2.down * 6f), Quaternion.identity, root.transform);
        boss.Init(); boss.enabled = false;
        typeof(Enemy).GetField("target", Private).SetValue(boss, target);
        typeof(Enemy).GetField("damage", Private).SetValue(boss, 5f);
        Set(boss, "meteorArena", arena); Set(boss, "polygonThrowTime", 0.1f); Set(boss, "polygonWarningTime", 0.1f);
        var health = Manager.Instance.Vitality;
        float originalHealth = health.Current;
        var passives = Manager.Instance.player.GetComponent<PlayerProgression>().Skills;
        var savedPassives = passives.CaptureState();
        int hits = 0;
        Action<float> onHit = _ => hits++;
        health.Damaged += onHit;
        try
        {
            health.RestoreHealth(health.Maximum);
            Require((int)Call(boss, "SelectSpecialPattern") == 2, "First special must demonstrate polygon");
            int last = 2;
            for (int i = 0; i < 30; i++) { int next = (int)Call(boss, "SelectSpecialPattern"); Require(next != last && next >= 0 && next <= 2, "Special repeated/out of range"); last = next; }
            for (int phase = 0; phase < 2; phase++)
            {
                Set(boss, "attackPhaseTwo", phase == 1);
                target.position = arena.Area.center + new Vector2(0.23f, 0.17f);
                object[] args = { null };
                Require((bool)Call(boss, "TryBuildPolygon", args), "No valid polygon");
                var points = (Vector2[])args[0];
                Require(points.Length == (phase == 0 ? 3 : 4), "Wrong phase vertex count");
                Vector2 centroid = Vector2.zero;
                foreach (var point in points) centroid += point / points.Length;
                Require(Vector2.Distance(centroid, target.position) < 0.001f,
                    "Open-floor polygon must center on exact player position");
                foreach (var point in points) Require(arena.CanFit(point, Vector2.one * 0.2f), "Vertex inside wall/void");
                Call(boss, "BeginGroundEffect");
                var routine = (IEnumerator)Call(boss, "PolygonRoutine");
                int before = hits, frames = 0;
                while (routine.MoveNext()) Require(++frames < 10000, "Routine did not finish");
                Require(hits == before + 1, "Inside player must be hit exactly once");

                // 완성된 경고 이후 플레이어가 이동하면 도형은 고정되고 피해를 피할 수 있다.
                routine = (IEnumerator)Call(boss, "PolygonRoutine");
                before = hits; frames = 0; bool escaped = false; Vector3 firstVertex = default;
                var mesh = (Mesh)typeof(Boss2).GetField("effectMesh", Private).GetValue(boss);
                int warningVertices = phase == 0 ? 39 : 54;
                while (routine.MoveNext())
                {
                    Require(++frames < 10000, "Escape routine did not finish");
                    if (mesh.vertexCount != warningVertices) continue;
                    if (!escaped) { firstVertex = mesh.vertices[0]; target.position += Vector2.one * 100f; escaped = true; }
                    else Require(mesh.vertices[0] == firstVertex, "Warning followed moving target");
                }
                Require(escaped && hits == before, "Outside player was hit");
                Call(boss, "ClearGround");
            }
            boss.enabled = true;
            target.position = arena.Area.center;
            Set(boss, "completedNormalAttacks", 2); Set(boss, "lastSpecialPattern", -1);
            typeof(Enemy).GetMethod("StartAttack", Private).Invoke(boss, null);
            boss.ApplyStun(1f);
            Require(boss.IsStunned && typeof(Boss2).GetField("effectRoot", Private).GetValue(boss) == null,
                "Interrupted polygon retained warning/projectile objects");
            boss.Init();
            Require((int)Call(boss, "SelectSpecialPattern") == 2, "Reused boss retained previous pattern");
            return "PASS: triangle/quadrilateral; valid arena vertices; locked warning; inside one hit/outside none; first skill and random rotation; stun cleanup and pool reset.";
        }
        finally
        {
            health.Damaged -= onHit;
            passives.RestoreState(savedPassives);
            health.RestoreHealth(originalHealth);
            root.SetActive(false); UnityEngine.Object.Destroy(root);
        }
    }
}
