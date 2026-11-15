using UnityEngine;

/// 보스 스킬 동안 제공하는 칼 걸이. 몸은 통과하고 칼만 걸 수 있는 Obstacle 트리거.
public class BossKnifeAnchor : MonoBehaviour
{
    private Mesh mesh;
    private Knife attachedKnife;

    public static BossKnifeAnchor Create(Vector2 position)
    {
        var root = new GameObject("Boss2 Knife Anchor");
        root.transform.position = position;
        root.layer = LayerMask.NameToLayer("Obstacle");
        var anchor = root.AddComponent<BossKnifeAnchor>();
        var collider = root.AddComponent<BoxCollider2D>();
        collider.isTrigger = true;
        collider.size = new Vector2(0.65f, 0.8f);
        anchor.mesh = new Mesh { name = "Boss knife anchor" };
        anchor.mesh.vertices = new[] {
            new Vector3(-0.22f,-0.4f), new Vector3(0.22f,-0.4f), new Vector3(0.16f,0.55f), new Vector3(-0.16f,0.55f),
            new Vector3(-0.31f,-0.4f), new Vector3(0.31f,-0.4f), new Vector3(0.31f,-0.26f), new Vector3(-0.31f,-0.26f),
            new Vector3(0f,0.72f), new Vector3(0.17f,0.54f), new Vector3(0f,0.36f), new Vector3(-0.17f,0.54f)
        };
        Color stone = new Color(0.32f,0.4f,0.48f);
        Color baseColor = new Color(0.18f,0.24f,0.3f);
        Color rune = new Color(0.2f,1f,0.88f);
        anchor.mesh.colors = new[] { stone,stone,stone,stone,baseColor,baseColor,baseColor,baseColor,rune,rune,rune,rune };
        anchor.mesh.triangles = new[] { 0,2,1,0,3,2,4,6,5,4,7,6,8,10,9,8,11,10 };
        anchor.mesh.RecalculateBounds();
        root.AddComponent<MeshFilter>().sharedMesh = anchor.mesh;
        var renderer = root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("EnemySpawn/Dirt");
        renderer.sortingOrder = 6;
        return anchor;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Knife")) attachedKnife = other.GetComponent<Knife>();
    }

    private void OnDisable()
    {
        // 칼을 건 기둥이 사라지면 함께 회수해, 사라진 지점으로 계속 끌려가지 않게 한다.
        if (attachedKnife != null && Manager.Instance != null
            && Manager.Instance.knifeStuck == attachedKnife.gameObject
            && Vector2.Distance(attachedKnife.transform.position, transform.position) < 1f)
            attachedKnife.KnifeCollect();
    }

    private void OnDestroy() { if (mesh != null) Destroy(mesh); }
}
