using UnityEngine;

/// 두 타원 사이를 채운 띠. 일정한 선 두께와 달리 이웃한 타원과 전체 경계를 맞출 수 있다.
public sealed class CombatChargeRing : MonoBehaviour
{
    private const int Segments = 64;
    private Mesh mesh;
    private MeshRenderer meshRenderer;
    private readonly Vector3[] vertices = new Vector3[(Segments + 1) * 2];
    private readonly Color[] colors = new Color[(Segments + 1) * 2];
    public bool IsVisible => meshRenderer != null && meshRenderer.enabled;

    public void Initialize(SpriteRenderer body)
    {
        mesh = new Mesh { name = "Charge ring band" };
        mesh.MarkDynamic();
        var triangles = new int[Segments * 6];
        for (int i = 0; i < Segments; i++)
        {
            int v = i * 2, t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v + 1; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = CombatSkillVfx.Material;
        meshRenderer.sortingLayerID = body != null ? body.sortingLayerID : 0;
        meshRenderer.sortingOrder = (body != null ? body.sortingOrder : 0) - 1;
        meshRenderer.enabled = false;
    }

    public void Draw(Vector3 feet, Vector2 innerRadius, Vector2 outerRadius, Color color, bool available, float progress)
    {
        progress = Mathf.Clamp01(progress);
        meshRenderer.enabled = available && progress < 1f;
        if (!meshRenderer.enabled) return;
        transform.position = feet;
        transform.rotation = Quaternion.identity;
        color.a = 0.85f;
        // 12시부터 시계 방향으로 사라진 호만 만든다. 시작과 끝을 가로질러 채우지 않는다.
        for (int i = 0; i <= Segments; i++)
        {
            float turn = Mathf.Lerp(progress, 1f, (float)i / Segments);
            float angle = Mathf.PI * 0.5f - turn * Mathf.PI * 2f;
            Vector2 radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            vertices[i * 2] = Vector2.Scale(radial, innerRadius);
            vertices[i * 2 + 1] = Vector2.Scale(radial, outerRadius);
            colors[i * 2] = colors[i * 2 + 1] = color;
        }
        mesh.vertices = vertices;
        mesh.colors = colors;
        mesh.RecalculateBounds();
    }

    public void Hide() { if (meshRenderer != null) meshRenderer.enabled = false; }
    private void OnDisable() => Hide();
    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
