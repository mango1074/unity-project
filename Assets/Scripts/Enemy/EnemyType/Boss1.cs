using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// 한 칸 앞 3x3 → 같은 중심의 9x9(중앙 3x3 제외) → 15x15(중앙 9x9 제외) → 추적 재개.
public class Boss1 : Enemy
{
    [Header("Ground Slam")]
    [SerializeField, Min(0f)] private float firstWarningTime = 0.8f;
    [SerializeField, Min(0f)] private float impactDelay = 0.2f;
    [SerializeField, Min(0f)] private float secondWarningTime = 0.8f;
    [SerializeField, Min(0f)] private float thirdWarningTime = 0.8f;
    [SerializeField, Min(0f)] private float recoveryTime = 0.6f;
    [Tooltip("패턴 종료 후 즉시 재공격하지 않고 추적하는 시간")]
    [SerializeField, Min(0f)] private float moveTime = 1.2f;
    [SerializeField] private Material groundMaterial;
    private float nextAttackTime;
    private GameObject effectRoot;
    private Mesh effectMesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    protected override bool CanAttack() => base.CanAttack() && Time.time >= nextAttackTime;

    protected override IEnumerator AttackRoutine()
    {
        Vector2 toward = Target.position - CenterPosition;
        Vector2 direction = toward.sqrMagnitude < 0.001f ? LastMoveDirection
            : Mathf.Abs(toward.x) >= Mathf.Abs(toward.y)
                ? (toward.x < 0f ? Vector2.left : Vector2.right)
                : (toward.y < 0f ? Vector2.down : Vector2.up);
        LastMoveDirection = direction;
        // 한 칸은 항상 월드 1유닛으로 계산한다.
        // 세 타격의 중심을 한 번만 결정한다. 플레이어가 움직여도 안전지대는 이동하지 않는다.
        Vector2 center = CenterPosition + direction;
        Rect[] inner = { new Rect(center - Vector2.one * 1.5f, Vector2.one * 3f) };
        Rect[] ring = RingAreas(center, 9f, 3f);
        Rect[] outerRing = RingAreas(center, 15f, 9f);
        Material material = groundMaterial != null ? groundMaterial : Resources.Load<Material>("EnemySpawn/Dirt");
        if (material == null)
        {
            Debug.LogError("Boss1 Ground Material을 연결하세요. 예고 없는 공격은 취소합니다.", this);
            nextAttackTime = Time.time + 1f;
            yield break;
        }
        ClearGround();
        effectRoot = new GameObject("Boss1 Ground Warning and Cracks");
        effectMesh = new Mesh { name = "Boss1 ground mesh" };
        effectMesh.MarkDynamic();
        effectRoot.AddComponent<MeshFilter>().sharedMesh = effectMesh;
        var renderer = effectRoot.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 5;
        yield return Slam(inner, direction, firstWarningTime);
        yield return Slam(ring, direction, secondWarningTime);
        yield return Slam(outerRing, direction, thirdWarningTime);
        float elapsed = 0f;
        float recovery = Mathf.Max(0.05f, recoveryTime);
        while (elapsed < recovery)
        {
            Draw(outerRing, false, elapsed + 0.25f, 1f - elapsed / recovery);
            yield return null;
            elapsed += Time.deltaTime;
        }
        ClearGround();
        nextAttackTime = Time.time + Mathf.Max(0f, moveTime);
        // 종료하면 Enemy.RunAttack이 물리 상태와 이동을 복구한다.
    }

    private IEnumerator Slam(Rect[] areas, Vector2 direction, float warningTime)
    {
        float warning = Mathf.Max(0f, warningTime);
        float delay = Mathf.Max(0.01f, impactDelay);
        float elapsed = 0f;
        while (elapsed < warning)
        {
            Draw(areas, true, elapsed / (warning + delay), 1f);
            yield return null;
            elapsed += Time.deltaTime;
        }
        PlayAttackAnimation(direction);
        elapsed = 0f;
        while (elapsed < delay)
        {
            Draw(areas, true, (warning + elapsed) / (warning + delay), 1f);
            yield return null;
            elapsed += Time.deltaTime;
        }
        Draw(areas, false, 0f, 1f);
        // 여러 영역/콜라이더에 걸쳐도 한 타격당 피해는 한 번만 준다.
        foreach (Rect area in areas)
            if (DamagePlayerInBox(area.center, area.size)) break;
        elapsed = 0f;
        while (elapsed < 0.25f)
        {
            Draw(areas, false, elapsed, 1f);
            yield return null;
            elapsed += Time.deltaTime;
        }
    }

    // 위/아래 전체 폭 + 좌/우 중앙 높이로 나눠 중앙과 모서리 중복을 제외한다.
    private static Rect[] RingAreas(Vector2 center, float outerSize, float innerSize)
    {
        float outerHalf = outerSize * 0.5f;
        float innerHalf = innerSize * 0.5f;
        float thickness = outerHalf - innerHalf;
        return new[] {
            new Rect(center + new Vector2(-outerHalf, innerHalf), new Vector2(outerHalf * 2f, thickness)),
            new Rect(center + new Vector2(-outerHalf, -outerHalf), new Vector2(outerHalf * 2f, thickness)),
            new Rect(center + new Vector2(-outerHalf, -innerHalf), new Vector2(thickness, innerHalf * 2f)),
            new Rect(center + new Vector2(innerHalf, -innerHalf), new Vector2(thickness, innerHalf * 2f))
        };
    }

    // 기존 흙 이펙트의 vertex-color 재질로 예고와 균열을 같은 영역에 그린다.
    private void Draw(Rect[] areas, bool warning, float time, float alpha)
    {
        vertices.Clear(); colors.Clear(); triangles.Clear();
        foreach (Rect area in areas)
        {
            Box(area, warning ? new Color(1f, 0.12f, 0.05f, Mathf.Lerp(0.15f, 0.65f, time))
                : new Color(0.36f, 0.22f, 0.09f, 0.16f * alpha));
            if (warning) continue;
            int columns = Mathf.RoundToInt(area.width), rows = Mathf.RoundToInt(area.height);
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < columns; x++)
            {
                Vector2 p = area.min + new Vector2(x + 0.5f, y + 0.5f);
                float flip = (x + y) % 2 == 0 ? 1f : -1f;
                Vector2 a = p + new Vector2(-0.45f, -0.25f * flip);
                Vector2 b = p + new Vector2(-0.1f, 0.1f * flip);
                Vector2 c = p + new Vector2(0.15f, -0.12f * flip);
                Vector2 d = p + new Vector2(0.45f, 0.35f * flip);
                Color dark = new Color(0.12f, 0.065f, 0.025f, alpha);
                Line(a, b, 0.1f, dark); Line(b, c, 0.1f, dark); Line(c, d, 0.1f, dark);
                Line(b, p + new Vector2(-0.2f, 0.43f), 0.06f, dark);
                Color glow = new Color(1f, 0.63f, 0.18f, Mathf.Clamp01(1f - time * 3f) * alpha);
                Line(a, b, 0.025f, glow); Line(b, c, 0.025f, glow); Line(c, d, 0.025f, glow);
                float hop = Mathf.Sin(Mathf.Clamp01(time / 0.3f) * Mathf.PI) * 0.13f;
                Box(new Rect(p + new Vector2(0.25f, -0.3f + hop), Vector2.one * 0.12f),
                    new Color(0.55f, 0.36f, 0.17f, alpha));
            }
        }
        effectMesh.Clear(); effectMesh.SetVertices(vertices); effectMesh.SetColors(colors);
        effectMesh.SetTriangles(triangles, 0); effectMesh.RecalculateBounds();
    }
    private void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
    {
        int i = vertices.Count;
        vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
        for (int j = 0; j < 4; j++) colors.Add(color);
        triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 1);
        triangles.Add(i); triangles.Add(i + 3); triangles.Add(i + 2);
    }
    private void Box(Rect r, Color color) => Quad(new Vector2(r.xMin, r.yMin),
        new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), color);
    private void Line(Vector2 a, Vector2 b, float width, Color color)
    {
        Vector2 normal = Vector2.Perpendicular((b - a).normalized) * width * 0.5f;
        Quad(a - normal, b - normal, b + normal, a + normal, color);
    }
    private void ClearGround()
    {
        if (effectRoot != null) { effectRoot.SetActive(false); Destroy(effectRoot); }
        if (effectMesh != null) Destroy(effectMesh);
        effectRoot = null; effectMesh = null;
    }
    protected override void OnInitialized() { base.OnInitialized(); ClearGround(); nextAttackTime = 0f; }
    protected override void OnDeath() { ClearGround(); base.OnDeath(); }
    protected override void OnDisable() { base.OnDisable(); ClearGround(); }
    private void OnDestroy() => ClearGround();
}
