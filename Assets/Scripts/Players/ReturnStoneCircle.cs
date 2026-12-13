using System.Collections.Generic;
using UnityEngine;

/// 귀환석의 금빛 문양과 남은 집중 시간을 한 메시로 그린다.
public sealed class ReturnStoneCircle : MonoBehaviour
{
    private const float Turn = 2f * Mathf.PI;
    private const float Flatten = 0.49f;
    private readonly List<Vector3> vertices = new List<Vector3>(2304);
    private readonly List<Color> colors = new List<Color>(2304);
    private readonly List<int> indices = new List<int>(3456);
    private Mesh mesh;

    internal static ReturnStoneCircle Create(Transform player)
    {
        var go = new GameObject("Return Stone Circle", typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(player, false);
        var circle = go.AddComponent<ReturnStoneCircle>();
        circle.mesh = new Mesh { name = "Return stone sigil" };
        circle.mesh.MarkDynamic();
        go.GetComponent<MeshFilter>().sharedMesh = circle.mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = CombatSkillVfx.Material;
        var body = player.GetComponent<SpriteRenderer>();
        if (body != null) renderer.sortingLayerID = body.sortingLayerID;
        renderer.sortingOrder = (body != null ? body.sortingOrder : 0) - 1;
        return circle;
    }

    internal void Draw(Vector3 feet, float elapsed, float progress)
    {
        transform.position = feet + Vector3.down * 0.18f;
        transform.rotation = Quaternion.identity;
        float open = Mathf.SmoothStep(0f, 1f, elapsed / 0.25f);
        transform.localScale = Vector3.one * Mathf.Lerp(0.65f, 1f, open);
        vertices.Clear();
        colors.Clear();
        indices.Clear();

        float light = open * (0.72f + 0.22f * progress + 0.06f * Mathf.Sin(elapsed * 6f));
        Color gold = new Color(1f, 0.71f, 0.21f, light);
        Color white = new Color(1f, 0.96f, 0.64f, open);
        Color glow = new Color(1f, 0.48f, 0.06f, light * 0.26f);
        Arc(0f, 1.56f, 1f, new Color(0.15f, 0.07f, 0.14f, light * 0.36f));
        Arc(0.87f, 0.91f, 1f, gold);
        Arc(1.20f, 1.23f, 1f, white);
        Arc(1.51f, 1.56f, 1f, gold);

        // 안쪽의 두 사각형과 바깥쪽 마름모는 서로 반대 방향으로 회전한다.
        for (int i = 0; i < 8; i++)
        {
            float a = i * Turn / 8f + elapsed * 0.42f;
            Stroke(Polar(a, 1.22f), Polar(a + Turn / 4f, 1.22f), 0.03f, gold);
            Diamond(Polar(a, 1.22f), 0.065f, 0.09f, white);
        }
        for (int i = 0; i < 24; i++)
        {
            float a = i * Turn / 24f - elapsed * 0.27f;
            if (i % 3 != 0) Stroke(Polar(a, 1.31f), Polar(a, 1.43f), 0.035f, gold);
            else
            {
                var p = Polar(a, 1.37f);
                Diamond(p, 0.11f, 0.09f, gold);
                Diamond(p, 0.055f, 0.05f, white);
            }
        }

        // 12시부터 시계 방향으로 차오르는 바깥 고리와 끝의 빛.
        Arc(1.53f, 1.73f, progress, glow);
        Arc(1.59f, 1.66f, progress, white);
        var tip = Polar(Turn * (0.25f - progress), 1.62f);
        Diamond(tip, 0.23f, 0.23f, glow);
        Diamond(tip, 0.08f, 0.18f, white);
        Diamond(tip, 0.16f, 0.045f, white);
        for (int i = 0; i < 12; i++)
        {
            float t = Mathf.Repeat(i * 0.37f + elapsed * 0.7f, 1f);
            var p = Polar(i * Turn / 12f - elapsed * 0.27f, 1.46f) + Vector2.up * (t * 0.85f);
            float r = Mathf.Sin(t * Mathf.PI) * 0.045f;
            Diamond(p, r, r * 1.8f, white);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(indices, 0);
    }

    private static Vector2 Polar(float angle, float radius) =>
        new Vector2(Mathf.Cos(angle), Mathf.Sin(angle) * Flatten) * radius;

    private void Arc(float inner, float outer, float fraction, Color color)
    {
        int count = Mathf.CeilToInt(80 * fraction);
        Vector2 a = Polar(Turn * 0.25f, inner), b = Polar(Turn * 0.25f, outer);
        for (int i = 1; i <= count; i++)
        {
            float angle = Turn * (0.25f - fraction * i / count);
            Vector2 c = Polar(angle, outer), d = Polar(angle, inner);
            Quad(a, b, c, d, color);
            a = d;
            b = c;
        }
    }

    private void Stroke(Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 offset = Vector2.Perpendicular(b - a).normalized * (width * 0.5f);
        Quad(a + offset, b + offset, b - offset, a - offset, color);
    }

    private void Diamond(Vector2 p, float w, float h, Color color) =>
        Quad(p + Vector2.up * h, p + Vector2.right * w, p - Vector2.up * h, p - Vector2.right * w, color);

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        for (int n = 0; n < 4; n++) colors.Add(color);
        indices.Add(i); indices.Add(i + 1); indices.Add(i + 2);
        indices.Add(i); indices.Add(i + 2); indices.Add(i + 3);
    }

    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
