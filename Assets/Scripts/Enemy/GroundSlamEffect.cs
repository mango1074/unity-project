using System.Collections.Generic;
using UnityEngine;

/// 보스가 착지한 위치에 균열, 먼지 충격파와 튀어 오르는 돌을 그린다.
/// 연출만 담당하므로 피해를 중복 적용하거나 이동을 막는 콜라이더는 없다.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class GroundSlamEffect : MonoBehaviour
{
    private const float Duration = 0.75f;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();
    private Mesh mesh;
    private Vector2 halfSize;
    private float elapsed;

    public static void Play(Vector2 center, Vector2 size)
    {
        Material material = Resources.Load<Material>("EnemySpawn/Dirt");
        if (material == null) return;
        var root = new GameObject("Boss1 Landing Impact");
        root.transform.position = center;
        var effect = root.AddComponent<GroundSlamEffect>();
        var renderer = root.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 4; // 캐릭터보다 아래에, 바닥 타일보다 위에 그린다.
        effect.halfSize = size * 0.5f;
        effect.mesh = new Mesh { name = "Landing cracks and dust" };
        effect.mesh.MarkDynamic();
        root.GetComponent<MeshFilter>().sharedMesh = effect.mesh;
        effect.Draw(0f);
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Duration) { Destroy(gameObject); return; }
        Draw(elapsed / Duration);
    }

    private void Draw(float t)
    {
        vertices.Clear(); colors.Clear(); triangles.Clear();
        float fade = 1f - Mathf.SmoothStep(0f, 1f, t);
        // 충격 순간 중심부의 섬광은 빠르게 사라지고 균열은 잠깐 더 남는다.
        Box(Vector2.zero, halfSize * 0.65f,
            new Color(1f, 0.78f, 0.48f, Mathf.Max(0f, 1f - t * 6f) * 0.7f));
        for (int i = 0; i < 10; i++)
        {
            float angle = i * Mathf.PI * 2f / 10f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 side = Vector2.Perpendicular(direction);
            Vector2 end = Vector2.Scale(direction, halfSize) * (0.72f + (i % 3) * 0.1f);
            Vector2 a = end * 0.12f;
            Vector2 b = end * 0.4f + side * 0.13f;
            Vector2 c = end * 0.7f - side * 0.08f;
            Color dark = new Color(0.13f, 0.07f, 0.04f, fade);
            Line(a, b, 0.09f, dark); Line(b, c, 0.07f, dark); Line(c, end, 0.035f, dark);
            Line(b, end * 0.55f + side * 0.3f, 0.04f, dark);
            // 돌 파편은 바깥으로 퍼지며 포물선처럼 튀어 오른다.
            Vector2 stone = end * Mathf.Lerp(0.35f, 0.9f, t);
            stone.y += Mathf.Sin(t * Mathf.PI) * 0.3f;
            Box(stone, Vector2.one * (0.1f + (i % 3) * 0.03f), new Color(0.48f, 0.32f, 0.18f, fade));
            Box(stone + Vector2.up * 0.025f, Vector2.one * 0.055f, new Color(0.8f, 0.64f, 0.4f, fade));
        }
        // 여러 짧은 선분으로 먼지 고리가 빠르게 퍼져 나가는 모습을 만든다.
        float expansion = Mathf.Lerp(0.2f, 0.96f, Mathf.Clamp01(t * 3f));
        for (int i = 0; i < 24; i++)
        {
            float angle = i * Mathf.PI * 2f / 24f;
            float next = (i + 0.8f) * Mathf.PI * 2f / 24f;
            Vector2 a = Vector2.Scale(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), halfSize) * expansion;
            Vector2 b = Vector2.Scale(new Vector2(Mathf.Cos(next), Mathf.Sin(next)), halfSize) * expansion;
            Line(a, b, Mathf.Lerp(0.16f, 0.035f, t), new Color(0.78f, 0.6f, 0.4f, fade * 0.85f));
        }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
    }

    private void Box(Vector2 center, Vector2 size, Color color)
    {
        Vector2 h = size * 0.5f;
        Quad(center + new Vector2(-h.x, -h.y), center + new Vector2(h.x, -h.y),
            center + new Vector2(h.x, h.y), center + new Vector2(-h.x, h.y), color);
    }

    private void Line(Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 side = Vector2.Perpendicular((b - a).normalized) * width * 0.5f;
        Quad(a - side, b - side, b + side, a + side, color);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        int v = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        for (int i = 0; i < 4; i++) colors.Add(color);
        triangles.Add(v); triangles.Add(v + 2); triangles.Add(v + 1);
        triangles.Add(v); triangles.Add(v + 3); triangles.Add(v + 2);
    }

    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
