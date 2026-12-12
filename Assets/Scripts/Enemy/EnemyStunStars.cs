using UnityEngine;

/// Boss2의 벽 충돌 기절과 같은 노란 십자 별 세 개가 머리 위를 돈다.
public sealed class EnemyStunStars : MonoBehaviour
{
    private Enemy owner;
    private Mesh mesh;
    private float height;
    private readonly Vector3[] vertices = new Vector3[24];

    public static EnemyStunStars Create(Enemy enemy)
    {
        var root = new GameObject("Stun stars");
        var effect = root.AddComponent<EnemyStunStars>();
        effect.owner = enemy;
        effect.height = 1f;
        SpriteRenderer front = null;
        foreach (var body in enemy.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!body.enabled) continue;
            effect.height = Mathf.Max(effect.height, body.bounds.max.y - enemy.transform.position.y + 0.2f);
            if (front == null || SortingLayer.GetLayerValueFromID(body.sortingLayerID) > SortingLayer.GetLayerValueFromID(front.sortingLayerID)
                || body.sortingLayerID == front.sortingLayerID && body.sortingOrder > front.sortingOrder) front = body;
        }
        effect.mesh = new Mesh { name = "Three orbiting stun stars" };
        effect.mesh.MarkDynamic();
        root.AddComponent<MeshFilter>().sharedMesh = effect.mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = CombatSkillVfx.Material;
        renderer.sortingLayerID = front != null ? front.sortingLayerID : 0;
        renderer.sortingOrder = (front != null ? front.sortingOrder : 0) + 3;
        var triangles = new int[36];
        var colors = new Color[24];
        for (int i = 0; i < 6; i++)
        {
            int v = i * 4, t = i * 6;
            triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
            triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
        }
        for (int i = 0; i < colors.Length; i++) colors[i] = new Color(1f, 0.88f, 0.05f);
        effect.mesh.vertices = effect.vertices;
        effect.mesh.triangles = triangles;
        effect.mesh.colors = colors;
        effect.LateUpdate();
        return effect;
    }

    private void LateUpdate()
    {
        if (owner == null || !owner.IsStunned) { gameObject.SetActive(false); Destroy(gameObject); return; }
        transform.position = owner.transform.position + Vector3.up * height;
        for (int i = 0; i < 3; i++)
        {
            float angle = Time.time * 4f + i * Mathf.PI * 2f / 3f;
            Vector3 center = new Vector3(Mathf.Cos(angle) * 0.48f, Mathf.Sin(angle) * 0.16f);
            Quad(i * 8, center, 0.035f, 0.13f);
            Quad(i * 8 + 4, center, 0.13f, 0.035f);
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }

    private void Quad(int i, Vector3 center, float x, float y)
    {
        vertices[i] = center + new Vector3(-x, -y);
        vertices[i + 1] = center + new Vector3(x, -y);
        vertices[i + 2] = center + new Vector3(x, y);
        vertices[i + 3] = center + new Vector3(-x, y);
    }

    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
