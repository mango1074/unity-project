using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// 1페이즈는 3x3 → 9x9, 체력 절반부터 15x15와 강화된 특수 공격을 사용한다.
public partial class Boss2 : Enemy
{
    private Boss2Data SkillData => Data as Boss2Data;

    [Header("Ground Slam")]
    [SerializeField, Min(0f)] private float firstWarningTime = 0.8f;
    [SerializeField, Min(0f)] private float impactDelay = 0.2f;
    [SerializeField, Min(0f)] private float secondWarningTime = 0.8f;
    [SerializeField, Min(0f)] private float thirdWarningTime = 0.8f;
    [SerializeField] private Material groundMaterial;
    [Header("Phase Two (HP 50%)")]
    [Tooltip("2페이즈의 연속 내려찍기 예고/타격 후 간격 배율. 첫 예고와 모션-피해 지연은 유지합니다.")]
    [SerializeField, Range(0.2f, 1f)] private float phaseTwoSlamIntervalMultiplier = 0.55f;
    [Tooltip("2페이즈 불꽃과 불티의 높이 보정값입니다. 음수일수록 아래로 내려갑니다.")]
    [SerializeField] private float phaseFlameYOffset = -0.65f;
    private bool phaseTwo;
    private bool attackPhaseTwo;
    public bool IsPhaseTwo => phaseTwo;
    [Header("Boss Health HUD")]
    [Tooltip("비워두면 씬의 기존 보스 체력 바를 찾아 플레이어 감지 시 표시합니다.")]
    [SerializeField] private BossHealthHUD bossHealthHUD;
    private bool healthHUDShown;
    private float materialRetryTime; // 경고용 재질이 없을 때만 재시도 간격을 둡니다.
    private GameObject effectRoot;
    private Mesh effectMesh;
    private readonly List<Vector3> vertices = new List<Vector3>();
    private readonly List<Color> colors = new List<Color>();
    private readonly List<int> triangles = new List<int>();

    protected override bool CanAttack() => base.CanAttack() && Time.time >= materialRetryTime;
    protected override bool AlwaysChasesPlayer => true;
    protected override bool WantsPriorityAttack => completedNormalAttacks >= 2;
    protected override bool CanDealContactDamage => !specialInProgress && !IsEntering;

    protected override void FixedUpdate()
    {
        if (IsEntering) { Rigidbody.linearVelocity = Vector2.zero; return; }
        UpdatePhase();
        base.FixedUpdate();
        if (healthHUDShown || IsDead || Target == null || bossHealthHUD == null) return;
        if (specialInProgress || Vector2.Distance(CenterPosition, Target.position) <= Mathf.Max(DetectionRange, AttackRange))
        {
            bossHealthHUD.Show(this);
            healthHUDShown = true;
        }
    }

    private void UpdatePhase()
    {
        // 한 번 전환되면 회복하더라도 유지한다. 재소환 Init에서만 초기화한다.
        if (!phaseTwo && !IsDead && MaxHealth > 0f && Health > 0f && Health <= MaxHealth * 0.5f)
        {
            phaseTwo = true;
        }
        if (phaseTwo && !IsDead && phaseFlames == null) phaseFlames = BossFlameAura.Create(this);
    }

    private void HideHealthHUD()
    {
        if (bossHealthHUD != null) bossHealthHUD.Hide(this);
        healthHUDShown = false;
    }

    protected override IEnumerator AttackRoutine()
    {
        UpdatePhase();
        // 이미 예고한 패턴 도중에는 횟수/속도를 바꾸지 않고 다음 공격부터 강화한다.
        attackPhaseTwo = phaseTwo;
        if (!BeginGroundEffect()) yield break;
        specialInProgress = false;
        if (completedNormalAttacks < 2)
        {
            yield return GroundSlamRoutine();
            completedNormalAttacks++;
        }
        if (completedNormalAttacks >= 2 && !IsDead && Target != null)
        {
            // 같은 공격 코루틴 안에서 이어가므로 이동/추적 상태로 돌아가지 않습니다.
            UpdatePhase();
            attackPhaseTwo = phaseTwo;
            specialInProgress = true;
            effectMesh.Clear();
            int pattern = SelectSpecialPattern();
            if (pattern == 2) yield return PolygonRoutine();
            else if (pattern == 0) yield return MeteorRoutine();
            else yield return ChargeRoutine();
            completedNormalAttacks = 0;
        }
        ClearSkillObjects();
        ClearGround();
        specialInProgress = false;
        DelayContactDamage(0.2f);
    }

    private IEnumerator GroundSlamRoutine()
    {
        // 위아래에 있는 플레이어를 향해 꺾지 않고 현재 외형의 좌우 방향을 사용한다.
        Vector2 direction = HorizontalFacingDirection;
        LastMoveDirection = direction;
        // 한 칸은 항상 월드 1유닛으로 계산한다.
        // 타격 중심은 한 번만 결정한다. 플레이어가 움직여도 안전지대는 이동하지 않는다.
        Vector2 center = CenterPosition + direction * 3f;
        Rect[] inner = { new Rect(center - Vector2.one * 1.5f, Vector2.one * 3f) };
        Rect[] ring = RingAreas(center, 9f, 3f);
        Rect[] outerRing = RingAreas(center, 15f, 9f);
        float interval = attackPhaseTwo ? Mathf.Clamp(phaseTwoSlamIntervalMultiplier, 0.2f, 1f) : 1f;
        float hold = 0.25f * interval;
        yield return Slam(inner, direction, firstWarningTime, hold);
        yield return Slam(ring, direction, secondWarningTime * interval, hold);
        if (attackPhaseTwo)
            yield return Slam(outerRing, direction, thirdWarningTime * interval, hold);
        // 타격 표시가 끝나면 추가 회복 대기 없이 다음 공격/특수 패턴으로 이어집니다.
    }

    private bool BeginGroundEffect()
    {
        Material material = groundMaterial != null ? groundMaterial : Resources.Load<Material>("EnemySpawn/Dirt");
        if (material == null)
        {
            Debug.LogError("Boss2 Ground Material을 연결하세요. 예고 없는 공격은 취소합니다.", this);
            materialRetryTime = Time.time + 1f;
            return false;
        }
        ClearGround();
        effectRoot = new GameObject("Boss2 Ground Warning and Cracks");
        effectMesh = new Mesh { name = "Boss2 ground mesh" };
        effectMesh.MarkDynamic();
        effectRoot.AddComponent<MeshFilter>().sharedMesh = effectMesh;
        var renderer = effectRoot.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 5;
        return true;
    }

    private IEnumerator Slam(Rect[] areas, Vector2 direction, float warningTime, float holdTime)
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
            if (DamagePlayerInBox(area.center, area.size, SkillData?.slamDamageMultiplier ?? 1f)) break;
        elapsed = 0f;
        while (elapsed < holdTime)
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
        UploadGroundMesh();
    }
    private void UploadGroundMesh()
    {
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
    protected override void OnInitialized()
    {
        CancelEntrance();
        ClearPhaseFlames();
        base.OnInitialized(); ClearGround(); ClearSkillObjects();
        HideHealthHUD();
        if (bossHealthHUD == null) bossHealthHUD = FindFirstObjectByType<BossHealthHUD>();
        completedNormalAttacks = 0; specialInProgress = false; materialRetryTime = 0f;
        lastSpecialPattern = -1;
        phaseTwo = false; attackPhaseTwo = false;
        skillCenter = CenterPosition;
    }
    protected override void OnStunned()
    {
        ClearSkillObjects(); ClearGround(); specialInProgress = false;
    }
    protected override void OnDeath() { CancelEntrance(); ClearPhaseFlames(); HideHealthHUD(); ClearSkillObjects(); ClearGround(); base.OnDeath(); }
    protected override void OnDisable()
    {
        CancelEntrance(); base.OnDisable(); ClearPhaseFlames(); HideHealthHUD(); ClearSkillObjects(); ClearGround();
        completedNormalAttacks = 0; specialInProgress = false;
    }
    private void OnDestroy() { ClearPhaseFlames(); ClearSkillObjects(); ClearGround(); }

    private BossFlameAura phaseFlames;
    private void ClearPhaseFlames()
    {
        if (phaseFlames != null) { phaseFlames.gameObject.SetActive(false); Destroy(phaseFlames.gameObject); }
        phaseFlames = null;
    }
}
