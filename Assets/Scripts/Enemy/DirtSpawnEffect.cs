using UnityEngine;

/// 작은 흙 덩어리들을 겹쳐 그리는 픽셀풍 등장 예고 이펙트.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class DirtSpawnEffect : MonoBehaviour
{
    [SerializeField] private Vector2 size = new Vector2(1.5f, 0.7f);
    [SerializeField] private Color darkSoil = new Color(0.24f, 0.15f, 0.1f);
    [SerializeField] private Color lightSoil = new Color(0.53f, 0.36f, 0.23f);
    private const int ChunkCount = 36;
    private const int QuadCount = ChunkCount * 2 + 5;
    private Mesh mesh;
    private readonly Vector3[] vertices = new Vector3[QuadCount * 4];
    private readonly Color[] colors = new Color[QuadCount * 4];
    private int lastFrame = -1;
    private void Awake()
    {
        mesh = new Mesh { name = "Animated dirt chunks" };
        mesh.MarkDynamic();
        GetComponent<MeshFilter>().sharedMesh = mesh;
        var triangles = new int[QuadCount * 6];
        for (int i = 0; i < QuadCount; i++)
        {
            int v = i * 4, t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
            triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        Animate(0f);
    }
    public void Animate(float elapsed)
    {
        if (mesh == null) return;
        int frame = Mathf.FloorToInt(elapsed * 12f);
        if (frame == lastFrame) return;
        lastFrame = frame;
        // 계단형 구멍 위에 작은 흙 덩어리와 밝은 면을 겹쳐 그린다.
        for (int i = 0; i < 5; i++)
        {
            float y = (i - 2) * size.y / 5f;
            float width = size.x * (1f - Mathf.Abs(i - 2) * 0.16f);
            Quad(i, new Vector2(0, y), new Vector2(width, size.y / 5f),
                new Color(darkSoil.r * 0.75f, darkSoil.g * 0.75f, darkSoil.b * 0.75f));
        }
        for (int i = 0; i < ChunkCount; i++)
        {
            float angle = i * 2.399963f;
            float radius = Mathf.Sqrt((i + 0.5f) / ChunkCount);
            float hop = Mathf.Max(0f, Mathf.Sin(frame * 1.1f + i * 1.7f));
            Vector2 p = new Vector2(Mathf.Cos(angle) * radius * size.x * 0.43f,
                Mathf.Sin(angle) * radius * size.y * 0.4f + hop * 0.085f);
            p.x += Mathf.Sin(frame * 1.4f + i) * 0.018f;
            Vector2 chunkSize = new Vector2(0.16f + (i % 3) * 0.035f, 0.1f + (i % 2) * 0.03f);
            Quad(5 + i * 2, p, chunkSize, darkSoil);
            Quad(6 + i * 2, p + new Vector2(-0.015f, 0.025f), chunkSize * 0.65f,
                Color.Lerp(darkSoil, lightSoil, 0.4f + (i % 4) * 0.2f));
        }
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }
    private void Quad(int index, Vector2 center, Vector2 dimensions, Color color)
    {
        int v = index * 4;
        Vector2 h = dimensions * 0.5f;
        vertices[v] = center + new Vector2(-h.x, -h.y);
        vertices[v + 1] = center + new Vector2(h.x, -h.y);
        vertices[v + 2] = center + new Vector2(h.x, h.y);
        vertices[v + 3] = center + new Vector2(-h.x, h.y);
        for (int i = 0; i < 4; i++) colors[v + i] = color;
    }
    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
