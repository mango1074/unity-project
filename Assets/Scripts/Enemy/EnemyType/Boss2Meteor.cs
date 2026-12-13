using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class Boss2
{
    [Header("Meteor Skill")]
    [Tooltip("비워두면 보스가 위치한 BossMeteorArena를 자동으로 찾습니다.")]
    [SerializeField] private BossMeteorArena meteorArena;
    [SerializeField, Min(1)] private int meteorCount = 6;
    [Tooltip("2페이즈는 매 차례 무작위 위치 + 플레이어 위치에 2개씩 낙하합니다.")]
    [SerializeField, Min(1)] private int phaseTwoMeteorWaves = 4;
    [SerializeField, Min(0.1f)] private float meteorWarningTime = 0.75f;
    [SerializeField, Min(0.1f)] private float meteorFallTime = 0.45f;
    [SerializeField, Min(0f)] private float meteorGap = 0.15f;
    [SerializeField, Min(1f)] private float meteorHeight = 8f;
    [SerializeField, Min(0.1f)] private float vanishRiseTime = 0.45f;
    [SerializeField, Min(0f)] private float landingHeight = 2.5f;
    [SerializeField, Min(0.1f)] private float landingWarningTime = 1f;
    [SerializeField, Min(0.05f)] private float landingDropTime = 0.25f;
    [SerializeField, Min(0f)] private float landingRecoveryTime = 0.5f;

    private static readonly Vector2 MeteorSize = new Vector2(5f, 5f);
    private static readonly Vector2 LandingSize = new Vector2(4f, 4f);
    private readonly List<Vector2> meteorCenters = new List<Vector2>();
    private BossAirborneState airborne;

    private IEnumerator MeteorRoutine()
    {
        BossMeteorArena arena = ResolveMeteorArena();
        if (arena != null) arena.CollectCenters(MeteorSize, meteorCenters);
        else meteorCenters.Clear();
        // 다른 방/허공에 임의로 떨어뜨리지 않는다. 전투장이 없으면 기존 돌진을 사용한다.
        if (meteorCenters.Count == 0)
        {
            Debug.LogWarning("Boss2: 5x5 메테오가 들어갈 BossMeteorArena 바닥을 지정하세요. 돌진으로 대체합니다.", this);
            yield return ChargeRoutine();
            yield break;
        }

        airborne = new BossAirborneState(this, Rigidbody);
        Vector2 origin = Rigidbody.position;
        float elapsed = 0f;
        float rise = Mathf.Max(0.1f, vanishRiseTime);
        while (elapsed < rise)
        {
            yield return null;
            elapsed = Mathf.Min(rise, elapsed + Time.deltaTime);
            float t = elapsed / rise;
            airborne.SetPosition(origin + Vector2.up * landingHeight * (1f - (1f - t) * (1f - t)));
            airborne.SetOpacity(1f - Mathf.SmoothStep(0f, 1f, t));
        }
        airborne.Hide();

        Vector2 previous = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        int waves = Mathf.Max(1, attackPhaseTwo ? phaseTwoMeteorWaves : meteorCount);
        for (int i = 0; i < waves; i++)
        {
            // 매 차례 경고 시작 순간의 플레이어 위치를 저장한다. 경고 후에는 추적하지 않는다.
            Vector2 aimed = Target != null ? Target.position : skillCenter;
            if (attackPhaseTwo && !arena.CanFit(aimed, MeteorSize)) aimed = NearestMeteorCenter(aimed);
            // 같은 곳이 연속 선택되는 것을 피하되, 모든 후보는 방 안의 유효한 5x5 바닥이다.
            int index = Random.Range(0, meteorCenters.Count);
            if (attackPhaseTwo)
            {
                Rect aimedArea = new Rect(aimed - MeteorSize * 0.5f, MeteorSize);
                // 방이 충분히 넓으면 두 예고가 겹치지 않게 골라 두 개의 위협을 구분한다.
                for (int offset = 0; offset < meteorCenters.Count; offset++)
                {
                    int candidate = (index + offset) % meteorCenters.Count;
                    Rect randomArea = new Rect(meteorCenters[candidate] - MeteorSize * 0.5f, MeteorSize);
                    if (meteorCenters[candidate] != previous && !randomArea.Overlaps(aimedArea))
                    { index = candidate; break; }
                }
            }
            else if (meteorCenters.Count > 1 && meteorCenters[index] == previous)
                index = (index + 1) % meteorCenters.Count;
            Vector2 center = meteorCenters[index];
            previous = center;
            Vector2[] centers = attackPhaseTwo ? new[] { center, aimed } : new[] { center };
            Rect[] area = new Rect[centers.Length];
            for (int j = 0; j < centers.Length; j++)
                area[j] = new Rect(centers[j] - MeteorSize * 0.5f, MeteorSize);
            float warning = Mathf.Max(0.1f, meteorWarningTime);
            float fall = Mathf.Max(0.1f, meteorFallTime);
            elapsed = 0f;
            while (elapsed < warning)
            {
                Draw(area, true, elapsed / (warning + fall), 1f);
                yield return null;
                elapsed += Time.deltaTime;
            }
            elapsed = 0f;
            while (elapsed < fall)
            {
                Draw(area, true, (warning + elapsed) / (warning + fall), 1f);
                foreach (Vector2 impactCenter in centers) DrawMeteor(impactCenter, Mathf.Clamp01(elapsed / fall));
                yield return null;
                elapsed += Time.deltaTime;
            }
            // 메테오 외형에는 콜라이더를 두지 않고, 예고한 5x5 박스에서 충돌 순간 한 번만 타격한다.
            bool hitPlayer = false;
            foreach (Vector2 impactCenter in centers)
            {
                // 두 범위가 겹치는 작은 방에서도 동시 낙하 한 차례에 중복 피해를 주지 않는다.
                if (!hitPlayer) hitPlayer = DamagePlayerInBox(impactCenter, MeteorSize, SkillData?.meteorDamageMultiplier ?? 1f);
                GroundSlamEffect.Play(impactCenter, MeteorSize);
            }
            elapsed = 0f;
            float impact = 0.25f + Mathf.Max(0f, meteorGap);
            while (elapsed < impact)
            {
                Draw(area, false, elapsed, 1f - elapsed / impact);
                foreach (Vector2 impactCenter in centers) DrawMeteorBurst(impactCenter, Mathf.Clamp01(elapsed / impact));
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

        yield return MeteorLandingRoutine(arena);
    }

    private BossMeteorArena ResolveMeteorArena()
    {
        if (meteorArena != null && meteorArena.isActiveAndEnabled) return meteorArena;
        foreach (BossMeteorArena arena in FindObjectsByType<BossMeteorArena>(FindObjectsSortMode.None))
            if (arena.isActiveAndEnabled && arena.Area.Contains(CenterPosition)) return arena;
        return null;
    }

    private Vector2 NearestMeteorCenter(Vector2 position)
    {
        float nearest = float.PositiveInfinity;
        Vector2 result = position;
        foreach (Vector2 candidate in meteorCenters)
        {
            float distance = (candidate - position).sqrMagnitude;
            if (distance < nearest) { nearest = distance; result = candidate; }
        }
        return result;
    }

    private IEnumerator MeteorLandingRoutine(BossMeteorArena arena)
    {
        // 이 시점의 플레이어 좌표를 고정한다. 착지 경고가 플레이어를 쫓아가지 않는다.
        Vector2 center = Target != null ? Target.position : skillCenter;
        // 벽에 너무 붙은 플레이어를 향해 착지할 때 보스 몸체가 벽에 끼지 않도록 보정한다.
        if (!arena.CanFit(center, LandingSize))
            center = NearestMeteorCenter(center);
        Vector2 position = center - (CenterPosition - Rigidbody.position);
        Rect[] area = { new Rect(center - LandingSize * 0.5f, LandingSize) };
        float warning = Mathf.Max(0.1f, landingWarningTime);
        float drop = Mathf.Max(0.05f, landingDropTime);
        float elapsed = 0f;
        while (elapsed < warning)
        {
            Draw(area, true, elapsed / (warning + drop), 1f);
            yield return null;
            elapsed += Time.deltaTime;
        }
        airborne.SetPosition(position + Vector2.up * landingHeight);
        airborne.Show();
        LastMoveDirection = Vector2.down;
        PlayAttackAnimation(LastMoveDirection);
        elapsed = 0f;
        while (elapsed < drop)
        {
            Draw(area, true, (warning + elapsed) / (warning + drop), 1f);
            yield return null;
            elapsed = Mathf.Min(drop, elapsed + Time.deltaTime);
            airborne.SetPosition(position + Vector2.up * landingHeight * (1f - Mathf.Pow(elapsed / drop, 2f)));
        }
        RestoreAirborne(position);
        DamagePlayerInBox(center, LandingSize, SkillData?.landingDamageMultiplier ?? 1f);
        GroundSlamEffect.Play(center, LandingSize);
        Draw(area, false, 0f, 1f);
        DelayContactDamage(Mathf.Max(0.1f, landingRecoveryTime));
        yield return new WaitForSeconds(Mathf.Max(0f, landingRecoveryTime));
    }

    private void LateUpdate()
    {
        airborne?.ApplyOpacity();
        if (phaseFlames == null) return;
        // 물리 틱 사이에도 화면에 보이는 보스 위치를 따라간다.
        Vector2 center = (Vector2)transform.position + Data.centerOffset;
        phaseFlames.Render(center + Vector2.up * phaseFlameYOffset, airborne?.Opacity ?? 1f);
    }

    protected override void OnTriggerEnter2D(Collider2D collision)
    {
        if (airborne == null) base.OnTriggerEnter2D(collision);
    }

    private void RestoreAirborne(Vector2? position = null)
    {
        airborne?.Restore(position);
        airborne = null;
    }

    // 기존 vertex-color 재질로 불꽃 꼬리와 각진 운석을 그린다. 추가 이미지 에셋은 필요 없다.
    private void DrawMeteor(Vector2 target, float progress)
    {
        Vector2 p = target + Vector2.up * Mathf.Max(1f, meteorHeight) * (1f - progress * progress);
        float flicker = 0.9f + Mathf.Sin(progress * 45f) * 0.1f;
        Line(p, p + new Vector2(-0.3f, 3f), 1.1f * flicker, new Color(0.9f, 0.13f, 0.02f, 0.7f));
        Line(p, p + new Vector2(0.15f, 2.3f), 0.65f, new Color(1f, 0.38f, 0.04f, 0.9f));
        MeteorDisc(p, 1.1f, new Color(1f, 0.24f, 0.025f));
        MeteorDisc(p, 0.86f, new Color(0.23f, 0.105f, 0.07f));
        MeteorDisc(p + new Vector2(-0.17f, 0.2f), 0.56f, new Color(0.43f, 0.22f, 0.12f));
        Line(p + new Vector2(-0.65f, 0.35f), p + new Vector2(0.2f, -0.1f), 0.12f, new Color(1f, 0.45f, 0.08f));
        Line(p + new Vector2(0.2f, -0.1f), p + new Vector2(-0.1f, -0.7f), 0.09f, new Color(1f, 0.24f, 0.03f));
        UploadGroundMesh();
    }

    private void DrawMeteorBurst(Vector2 center, float progress)
    {
        float fade = 1f - progress;
        MeteorDisc(center, Mathf.Lerp(0.5f, 2.4f, progress), new Color(1f, 0.2f, 0.02f, fade * 0.5f));
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI * 2f / 12f;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 p = center + direction * Mathf.Lerp(0.4f, 2.2f, progress);
            Line(p - direction * 0.2f, p, 0.13f * fade, new Color(1f, 0.45f, 0.06f, fade));
        }
        UploadGroundMesh();
    }

    private void MeteorDisc(Vector2 center, float radius, Color color)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            float b = (i + 1) * Mathf.PI * 0.25f;
            int first = vertices.Count;
            vertices.Add(center);
            vertices.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            vertices.Add(center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius);
            colors.Add(color); colors.Add(color); colors.Add(color);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
        }
    }
}
