using System.Collections.Generic;
using UnityEngine;

/// 타격 순서대로 닫은 도형. 오목하거나 교차하는 경로도 같은 홀짝 규칙으로 표시/판정한다.
public sealed class ChainPolygonBurst : MonoBehaviour
{
    private LineRenderer outline;
    private Mesh mesh;
    private Color[] colors;
    private float elapsed;
    private const float Lifetime = 0.55f;
    private const float Epsilon = 0.0001f;

    public static int Play(IReadOnlyList<Vector2> hits, float damage, float scale = 2f, float stunDuration = 1f)
    {
        if (hits == null || hits.Count < 3) return 0;
        // 작은 로컬 좌표로 계산하여 맵이 원점에서 멀어도 오차가 커지지 않게 한다.
        Vector2 origin = Vector2.zero;
        foreach (var point in hits) origin += point - hits[0];
        origin = hits[0] + origin / hits.Count;
        scale = Mathf.Max(1f, scale);
        var points = new List<Vector2>(hits.Count);
        Vector2 min = origin, max = origin;
        foreach (var point in hits)
        {
            Vector2 expanded = (point - origin) * scale;
            points.Add(expanded);
            min = Vector2.Min(min, origin + expanded); max = Vector2.Max(max, origin + expanded);
        }
        Mesh fill = BuildFill(points);
        // 일직선 타격처럼 면적이 없는 경로에는 억지로 공격 범위를 만들지 않는다.
        if (fill == null) return 0;
        var go = new GameObject("Chain polygon burst");
        go.transform.position = origin;
        var effect = go.AddComponent<ChainPolygonBurst>();
        effect.mesh = fill;
        effect.colors = new Color[fill.vertexCount];
        go.AddComponent<MeshFilter>().sharedMesh = fill;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = CombatSkillVfx.Material;
        var playerBody = Manager.Instance != null ? Manager.Instance.player.GetComponent<SpriteRenderer>() : null;
        renderer.sortingLayerID = playerBody != null ? playerBody.sortingLayerID : 0;
        renderer.sortingOrder = (playerBody != null ? playerBody.sortingOrder : 0) + 1;
        var lineObject = new GameObject("Closed hit path", typeof(LineRenderer));
        lineObject.transform.SetParent(go.transform, false);
        effect.outline = lineObject.GetComponent<LineRenderer>();
        effect.outline.sharedMaterial = CombatSkillVfx.Material;
        effect.outline.sortingLayerID = renderer.sortingLayerID;
        effect.outline.sortingOrder = renderer.sortingOrder + 1;
        effect.outline.useWorldSpace = false;
        effect.outline.loop = true;
        effect.outline.numCornerVertices = 4;
        effect.outline.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++) effect.outline.SetPosition(i, points[i]);
        effect.Draw(0f);

        int count = 0;
        var seen = new HashSet<Enemy>();
        foreach (var collider in Physics2D.OverlapAreaAll(min - Vector2.one * 0.05f, max + Vector2.one * 0.05f))
        {
            var enemy = collider.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.CanReceivePlayerAttack || !seen.Add(enemy)) continue;
            Vector2 target = enemy.PlayerAttackPoint;
            if (!Contains(points, target - origin)) continue;
            // 경로의 어느 지점에서도 보이지 않는 벽 너머의 적까지 관통하지 않는다.
            bool visible = false;
            foreach (var point in hits)
                if (PlayerSkillHit.ClearPath(point, target)) { visible = true; break; }
            if (visible && enemy.ReceivePlayerFixedDamage(damage))
            {
                enemy.ApplyStun(stunDuration);
                count++;
            }
        }
        return count;
    }

    internal static bool Contains(IReadOnlyList<Vector2> points, Vector2 point)
    {
        bool inside = false;
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 a = points[i], b = points[(i + 1) % points.Count];
            Vector2 edge = b - a;
            float t = edge.sqrMagnitude > Epsilon ? Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude) : 0f;
            if ((point - (a + t * edge)).sqrMagnitude <= 0.0009f) return true; // 경계 포함
            if ((a.y > point.y) != (b.y > point.y) && point.x < XAt(a, b, point.y)) inside = !inside;
        }
        return inside;
    }

    // 꼭짓점 및 교차점의 높이로 나눠 사다리꼴을 채운다. 교차 경로를 볼록 껍질로 넓히지 않는다.
    internal static Mesh BuildFill(IReadOnlyList<Vector2> points)
    {
        var levels = new List<float>();
        foreach (var p in points) levels.Add(p.y);
        for (int i = 0; i < points.Count; i++)
        for (int j = i + 1; j < points.Count; j++)
        {
            Vector2 a = points[i], r = points[(i + 1) % points.Count] - a;
            Vector2 b = points[j], s = points[(j + 1) % points.Count] - b;
            float cross = Cross(r, s);
            if (Mathf.Abs(cross) < Epsilon) continue;
            float t = Cross(b - a, s) / cross, u = Cross(b - a, r) / cross;
            if (t > 0f && t < 1f && u > 0f && u < 1f) levels.Add(a.y + t * r.y);
        }
        levels.Sort();
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        var edges = new List<int>();
        float totalArea = 0f;
        for (int band = 1; band < levels.Count; band++)
        {
            float bottom = levels[band - 1], top = levels[band];
            if (top - bottom < Epsilon) continue;
            float middle = (bottom + top) * 0.5f;
            edges.Clear();
            for (int i = 0; i < points.Count; i++)
                if ((points[i].y > middle) != (points[(i + 1) % points.Count].y > middle)) edges.Add(i);
            edges.Sort((a, b) => XAt(points[a], points[(a + 1) % points.Count], middle)
                .CompareTo(XAt(points[b], points[(b + 1) % points.Count], middle)));
            for (int i = 0; i + 1 < edges.Count; i += 2)
            {
                int left = edges[i], right = edges[i + 1];
                float lb = XAt(points[left], points[(left + 1) % points.Count], bottom);
                float lt = XAt(points[left], points[(left + 1) % points.Count], top);
                float rb = XAt(points[right], points[(right + 1) % points.Count], bottom);
                float rt = XAt(points[right], points[(right + 1) % points.Count], top);
                float area = ((rb - lb) + (rt - lt)) * 0.5f * (top - bottom);
                if (area < Epsilon) continue;
                totalArea += area;
                int v = vertices.Count;
                vertices.Add(new Vector3(lb, bottom)); vertices.Add(new Vector3(rb, bottom));
                vertices.Add(new Vector3(rt, top)); vertices.Add(new Vector3(lt, top));
                triangles.Add(v); triangles.Add(v + 1); triangles.Add(v + 2);
                triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 3);
            }
        }
        if (totalArea < 0.01f) return null;
        var mesh = new Mesh { name = "Chain polygon fill" };
        mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
        return mesh;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    private static float XAt(Vector2 a, Vector2 b, float y) => a.x + (y - a.y) * (b.x - a.x) / (b.y - a.y);
    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Lifetime) { Destroy(gameObject); return; }
        Draw(elapsed / Lifetime);
    }
    private void Draw(float t)
    {
        Color gold = Color.Lerp(new Color(1f, 0.95f, 0.65f), new Color(1f, 0.4f, 0.08f), t);
        gold.a = (1f - t) * 0.3f;
        for (int i = 0; i < colors.Length; i++) colors[i] = gold;
        mesh.colors = colors;
        gold.a = 1f - t;
        outline.startColor = outline.endColor = gold;
        outline.widthMultiplier = Mathf.Lerp(0.16f, 0.025f, t);
    }
    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
