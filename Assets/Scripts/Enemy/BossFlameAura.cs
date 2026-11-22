using System.Collections.Generic;
using UnityEngine;

/// Boss2의 2페이즈 표시용 불꽃. 시각효과만 있고 충돌/피해 판정은 없다.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class BossFlameAura : MonoBehaviour
{
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();
    private Mesh mesh;
    private MeshRenderer flameRenderer;
    private readonly Vector2[] outline = new Vector2[7];

    public static BossFlameAura Create(Enemy owner)
    {
        Material material = Resources.Load<Material>("EnemySpawn/Dirt");
        if (material == null) return null;
        // 외형의 좌우 반전 스케일에 영향을 받지 않도록 독립 오브젝트로 만들고 보스가 위치를 갱신한다.
        var root = new GameObject("Boss2 Phase Two Flames");
        var aura = root.AddComponent<BossFlameAura>();
        aura.mesh = new Mesh { name = "Boss rage flames" };
        aura.mesh.MarkDynamic();
        root.GetComponent<MeshFilter>().sharedMesh = aura.mesh;
        aura.flameRenderer = root.GetComponent<MeshRenderer>();
        aura.flameRenderer.sharedMaterial = material;
        SpriteRenderer front = null;
        foreach (SpriteRenderer candidate in owner.GetComponentsInChildren<SpriteRenderer>(true))
        {
            int layer = SortingLayer.GetLayerValueFromID(candidate.sortingLayerID);
            int previous = front != null ? SortingLayer.GetLayerValueFromID(front.sortingLayerID) : int.MinValue;
            if (front == null || layer > previous || (layer == previous && candidate.sortingOrder > front.sortingOrder))
                front = candidate;
        }
        if (front != null)
        {
            aura.flameRenderer.sortingLayerID = front.sortingLayerID;
            aura.flameRenderer.sortingOrder = front.sortingOrder + 1;
        }
        return aura;
    }

    public void Render(Vector2 center, float opacity)
    {
        transform.position = new Vector3(center.x, center.y, 0f);
        flameRenderer.enabled = opacity > 0.001f;
        if (!flameRenderer.enabled) return;
        vertices.Clear(); colors.Clear(); triangles.Clear();
        float time = Time.time;

        // 몸 중앙은 비워 두고 발 주변에서 솟는 불꽃과 불티로 분노 상태를 표시한다.
        for (int i = 0; i < 10; i++)
        {
            float angle = i * Mathf.PI * 2f / 10f;
            Vector2 foot = new Vector2(Mathf.Cos(angle) * 1.05f, -0.7f + Mathf.Sin(angle) * 0.3f);
            float pulse = 0.5f + 0.5f * Mathf.Sin(time * 9f + i * 2.4f);
            float height = Mathf.Lerp(0.65f, 1.3f, pulse);
            float sway = Mathf.Sin(time * 6f + i * 1.7f) * 0.18f;
            Flame(foot, 0.48f, height, sway, new Color(0.95f, 0.12f, 0.015f, 0.72f * opacity));
            Flame(foot, 0.3f, height * 0.7f, sway * 0.6f, new Color(1f, 0.38f, 0.025f, 0.9f * opacity));
            Flame(foot, 0.13f, height * 0.38f, sway * 0.25f, new Color(1f, 0.72f, 0.24f, opacity));
        }
        for (int i = 0; i < 12; i++)
        {
            float life = Mathf.Repeat(time * (0.4f + i * 0.015f) + i * 0.31f, 1f);
            float x = Mathf.Sin(i * 2.4f) * 1.2f + Mathf.Sin(time * 3f + i) * 0.12f;
            Vector2 p = new Vector2(x, Mathf.Lerp(-0.5f, 2.1f, life));
            float radius = Mathf.Lerp(0.075f, 0.025f, life);
            Quad(p + Vector2.left * radius, p + Vector2.up * radius * 1.8f,
                p + Vector2.right * radius, p + Vector2.down * radius,
                new Color(1f, 0.45f, 0.08f, (1f - life) * opacity));
        }
        mesh.Clear(); mesh.SetVertices(vertices); mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
    }

    private void Flame(Vector2 foot, float width, float height, float sway, Color color)
    {
        outline[0] = foot + new Vector2(-width * 0.35f, 0f);
        outline[1] = foot + new Vector2(-width * 0.55f, height * 0.3f);
        outline[2] = foot + new Vector2(-width * 0.22f, height * 0.64f);
        outline[3] = foot + new Vector2(sway, height);
        outline[4] = foot + new Vector2(width * 0.12f + sway * 0.2f, height * 0.52f);
        outline[5] = foot + new Vector2(width * 0.55f, height * 0.28f);
        outline[6] = foot + new Vector2(width * 0.35f, 0f);
        Vector2 middle = foot + Vector2.up * height * 0.25f;
        for (int i = 0; i < outline.Length; i++)
            Triangle(middle, outline[i], outline[(i + 1) % outline.Length], color);
    }

    private void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        int start = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c);
        colors.Add(color); colors.Add(color); colors.Add(color);
        triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
    }

    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        Triangle(a, b, c, color); Triangle(a, c, d, color);
    }

    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
