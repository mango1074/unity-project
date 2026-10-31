using UnityEngine;

/// 별도 이미지 없이 사각 섬광, 충격파, 픽셀 파편을 그리는 짧은 폭발 연출.
/// 피해 판정은 ExplodingEnemy가 담당하며, 이 오브젝트에는 콜라이더가 없다.
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class ExplosionBurstEffect : MonoBehaviour
{
    private const float Duration = 0.55f;
    private const int SparkCount = 24;
    private const int QuadCount = 1 + 4 + 5 + SparkCount;
    private readonly Vector3[] vertices = new Vector3[QuadCount * 4];
    private readonly Color[] colors = new Color[QuadCount * 4];
    private Mesh mesh;
    private Vector2 size;
    private float elapsed;

    public static void Play(Vector2 center, Vector2 size, GameObject owner)
    {
        // 기존 흙/보스 균열 연출과 같은 vertex-color 재질을 공유한다.
        Material material = Resources.Load<Material>("EnemySpawn/Dirt");
        if (material == null) return;
        var root = new GameObject("Enemy Explosion");
        root.transform.position = center;
        root.layer = owner.layer;
        var effect = root.AddComponent<ExplosionBurstEffect>();
        var renderer = root.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        SpriteRenderer source = null;
        foreach (var candidate in owner.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!candidate.enabled || candidate.sprite == null) continue;
            int layer = SortingLayer.GetLayerValueFromID(candidate.sortingLayerID);
            int sourceLayer = source == null ? int.MinValue : SortingLayer.GetLayerValueFromID(source.sortingLayerID);
            if (source == null || layer > sourceLayer || (layer == sourceLayer && candidate.sortingOrder > source.sortingOrder))
                source = candidate;
        }
        if (source != null)
        {
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + 2;
        }
        effect.Initialize(size);
    }

    private void Initialize(Vector2 dimensions)
    {
        size = dimensions;
        mesh = new Mesh { name = "Pixel explosion" };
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

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Duration) { Destroy(gameObject); return; }
        Animate(elapsed / Duration);
    }

    private void Animate(float t)
    {
        float fade = 1f - t;
        // 실제 피해 범위인 4x4 전체를 잠깐 밝게 비춘다.
        Quad(0, Vector2.zero, size, new Color(1f, 0.32f, 0.16f, 0.6f * Mathf.Max(0f, 1f - t * 5f)));
        Vector2 wave = size * Mathf.Lerp(0.2f, 1f, Mathf.Min(1f, t * 2.5f));
        float line = Mathf.Lerp(0.12f, 0.025f, t);
        Color rim = new Color(1f, 0.18f, 0.06f, fade);
        Quad(1, new Vector2(0, (wave.y - line) * 0.5f), new Vector2(wave.x, line), rim);
        Quad(2, new Vector2(0, -(wave.y - line) * 0.5f), new Vector2(wave.x, line), rim);
        Quad(3, new Vector2((wave.x - line) * 0.5f, 0), new Vector2(line, wave.y), rim);
        Quad(4, new Vector2(-(wave.x - line) * 0.5f, 0), new Vector2(line, wave.y), rim);
        // 계단 모양의 밝은 중심부가 부풀다가 붉어지며 사라진다.
        float core = Mathf.Sin(Mathf.Clamp01(t * 1.5f) * Mathf.PI) * 0.8f + 0.2f;
        Color fire = Color.Lerp(new Color(1f, 0.52f, 0.35f), new Color(0.9f, 0.06f, 0.025f), t);
        fire.a = fade * fade;
        for (int i = 0; i < 5; i++)
            Quad(5 + i, new Vector2(0, (i - 2) * size.y * core / 8f),
                new Vector2(size.x * core * (0.55f - Mathf.Abs(i - 2) * 0.1f), size.y * core / 8f), fire);
        for (int i = 0; i < SparkCount; i++)
        {
            float angle = i * 2.399963f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float spread = (0.25f + 0.7f * t) * (0.7f + (i % 4) * 0.1f);
            Vector2 position = Vector2.Scale(direction, size * 0.5f) * spread;
            // 작은 네모를 1/32 단위로 배치해서 기존 픽셀 캐릭터와 어울리게 한다.
            position.x = Mathf.Round(position.x * 32f) / 32f;
            position.y = Mathf.Round(position.y * 32f) / 32f;
            float length = (0.08f + (i % 3) * 0.035f) * fade;
            Color spark = Color.Lerp(new Color(1f, 0.48f, 0.26f), new Color(1f, 0.1f, 0.025f), t);
            spark.a = fade;
            Quad(10 + i, position, Vector2.one * length, spark);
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
