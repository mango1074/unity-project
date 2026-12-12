using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Boss2
{
    [Header("Sealed Polygon")]
    [SerializeField, Min(2f)] private float polygonRadius = 5f;
    [SerializeField, Min(2f)] private float phaseTwoPolygonRadius = 6f;
    [SerializeField, Min(0.1f)] private float polygonThrowTime = 0.3f;
    [SerializeField, Min(0.1f)] private float polygonWarningTime = 1.25f;
    [SerializeField, Min(0.1f)] private float polygonDamageMultiplier = 1f;
    private int lastSpecialPattern = -1;
    private readonly List<Vector2> polygonCenters = new List<Vector2>();

    private int SelectSpecialPattern()
    {
        // 첫 특수 패턴은 보상으로 배우게 될 기술을 반드시 보여준다.
        // 이후에는 직전에 사용하지 않은 두 기술 중 무작위로 고른다.
        if (lastSpecialPattern < 0) return lastSpecialPattern = 2;
        return lastSpecialPattern = (lastSpecialPattern + 1 + Random.Range(0, 2)) % 3;
    }

    private bool TryBuildPolygon(out Vector2[] points)
    {
        points = null;
        var arena = ResolveMeteorArena();
        if (arena == null) return false;
        float radius = Mathf.Max(2f, attackPhaseTwo ? phaseTwoPolygonRadius : polygonRadius);
        // 도형 전체가 벽/허공을 침범하지 않는 바닥 안에 들어가야 한다.
        Vector2 aimed = Target != null ? Target.position : CenterPosition;
        Vector2 footprint = Vector2.one * (radius * 2f + 0.5f);
        Vector2 center = aimed;
        // 여유가 있으면 격자 후보로 반올림하지 않고 플레이어의 정확한 위치를 사용한다.
        if (!arena.CanFit(aimed, footprint))
        {
            arena.CollectCenters(footprint, polygonCenters);
            if (polygonCenters.Count == 0) return false;
            center = polygonCenters[0];
            foreach (var candidate in polygonCenters)
                if ((candidate - aimed).sqrMagnitude < (center - aimed).sqrMagnitude) center = candidate;
        }
        int count = attackPhaseTwo ? 4 : 3;
        float start = Random.Range(0f, Mathf.PI * 2f);
        points = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            float angle = start + i * Mathf.PI * 2f / count;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        return true;
    }

    private IEnumerator PolygonRoutine()
    {
        if (!TryBuildPolygon(out var points))
        {
            // 전투장 설정이 없는 씬에서는 예고 없는 광역 공격을 생성하지 않는다.
            yield return ChargeRoutine();
            yield break;
        }
        // 시작할 때 모든 착탄 지점을 확정한다. 이후 플레이어를 따라 움직이지 않는다.
        Vector2 origin = CenterPosition;
        float flight = Mathf.Max(0.1f, polygonThrowTime);
        for (int i = 0; i < points.Length; i++)
        {
            PlayAttackAnimation((points[i] - origin).normalized);
            Sfx.Play(SfxId.KnifeThrow);
            float elapsed = 0f;
            while (elapsed < flight)
            {
                float t = Mathf.Clamp01(elapsed / flight);
                Vector2 shard = Vector2.Lerp(origin, points[i], t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 2f);
                DrawPolygon(points, i, 0f, false, shard);
                yield return null;
                elapsed += Time.deltaTime;
            }
        }
        Sfx.Play(SfxId.StepDone);
        float warning = Mathf.Max(0.1f, polygonWarningTime);
        float time = 0f;
        while (time < warning)
        {
            DrawPolygon(points, points.Length, time / warning, false, null);
            yield return null;
            time += Time.deltaTime;
        }
        DamagePlayerInPolygon(points);
        Sfx.Play(SfxId.EnemyCritical);
        time = 0f;
        while (time < 0.4f)
        {
            DrawPolygon(points, points.Length, time / 0.4f, true, null);
            yield return null;
            time += Time.deltaTime;
        }
    }

    private bool DamagePlayerInPolygon(IReadOnlyList<Vector2> points)
    {
        if (Target == null || IsDead || IsStunned) return false;
        var controller = Target.GetComponent<PlayerController>();
        Vector2 point = controller != null ? (Vector2)controller.FootPosition : Target.position;
        if (!ChainPolygonBurst.Contains(points, point)) return false;
        DealDamageToPlayer(AttackDamage * Mathf.Max(0.1f, polygonDamageMultiplier));
        return true;
    }

    private void DrawPolygon(Vector2[] points, int landed, float progress, bool impact, Vector2? flyingShard)
    {
        vertices.Clear(); colors.Clear(); triangles.Clear();
        float fade = impact ? 1f - progress : 1f;
        Color edge = impact ? new Color(1f, 0.85f, 0.25f, fade) : new Color(1f, 0.18f, 0.08f, 1f);
        if (landed == points.Length)
        {
            Color fill = impact ? new Color(1f, 0.45f, 0.08f, fade * 0.8f)
                : new Color(1f, 0.05f, 0.05f, Mathf.Lerp(0.18f, 0.55f, progress));
            for (int i = 1; i < points.Length - 1; i++)
            {
                int first = vertices.Count;
                vertices.Add(points[0]); vertices.Add(points[i]); vertices.Add(points[i + 1]);
                colors.Add(fill); colors.Add(fill); colors.Add(fill);
                triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            }
            Line(points[points.Length - 1], points[0], 0.14f, edge);
        }
        for (int i = 0; i < landed; i++)
        {
            DrawPolygonShard(points[i], 0.32f, edge);
            if (i > 0) Line(points[i - 1], points[i], 0.14f, edge);
        }
        if (flyingShard.HasValue) DrawPolygonShard(flyingShard.Value, 0.4f, new Color(1f, 0.65f, 0.15f));
        UploadGroundMesh();
    }

    private void DrawPolygonShard(Vector2 center, float size, Color color)
    {
        Quad(center + Vector2.up * size, center + Vector2.right * size * 0.6f,
            center + Vector2.down * size, center + Vector2.left * size * 0.6f, color);
        Line(center - Vector2.up * size * 0.5f, center + Vector2.up * size * 0.5f, 0.07f, Color.white);
    }
}
