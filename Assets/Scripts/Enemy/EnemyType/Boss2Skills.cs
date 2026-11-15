using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Boss2의 특수 스킬 부분. 일반 내려찍기와 같은 경고/균열 메시를 사용한다.
public partial class Boss2
{
    [Header("Alternating Floor Skill")]
    [Tooltip("전투 중심을 기준으로 좌우로 나눌 범위. 1칸 = 월드 1유닛")]
    [SerializeField] private Vector2 skillAreaSize = new Vector2(10f, 6f);
    [SerializeField, Min(0.2f)] private float alternatingWarningTime = 1.6f;
    [SerializeField, Min(1)] private int alternatingWaves = 3;
    [SerializeField, Min(0f)] private float alternatingWaveGap = 0.35f;

    [Header("Charge Skill")]
    [SerializeField, Min(0.2f)] private float chargeWarningTime = 1.2f;
    [SerializeField, Min(0.1f)] private float chargeSpeed = 16f;
    [SerializeField, Min(1f)] private float chargeDistance = 12f;
    [SerializeField, Min(0.5f)] private float chargeWidth = 2f;
    [SerializeField, Min(0.1f)] private float wallStunTime = 2.2f;
    [SerializeField, Min(0.1f)] private float chargeMissRecovery = 0.6f;
    [Tooltip("실제 벽 콜라이더만 검사합니다. 칼 걸이 트리거는 제외합니다.")]
    [SerializeField] private LayerMask chargeWallLayers = 1 << 7;

    private int completedNormalAttacks;
    private bool specialInProgress;
    private Vector2 skillCenter;
    private readonly List<BossKnifeAnchor> skillAnchors = new List<BossKnifeAnchor>();
    private readonly List<RaycastHit2D> wallHits = new List<RaycastHit2D>();
    private const float WallSkin = 0.05f;

    public void SetSkillCenter(Vector2 center) => skillCenter = center;

    private Rect SkillArea => new Rect(skillCenter - new Vector2(
        Mathf.Max(4f, skillAreaSize.x), Mathf.Max(4f, skillAreaSize.y)) * 0.5f,
        new Vector2(Mathf.Max(4f, skillAreaSize.x), Mathf.Max(4f, skillAreaSize.y)));

    private IEnumerator AlternatingFloorRoutine()
    {
        Rect arena = SkillArea;
        // 처음에는 플레이어가 서 있는 쪽부터 경고한다. 이후에는 무조건 좌우 교대한다.
        bool hitLeft = Target == null || Target.position.x < arena.center.x;
        for (int wave = 0; wave < Mathf.Max(1, alternatingWaves); wave++)
        {
            Rect left = new Rect(arena.xMin, arena.yMin, arena.width * 0.5f, arena.height);
            Rect right = new Rect(arena.center.x, arena.yMin, arena.width * 0.5f, arena.height);
            Rect danger = hitLeft ? left : right;
            Rect safe = hitLeft ? right : left;
            Vector2 direction = hitLeft ? Vector2.left : Vector2.right;
            LastMoveDirection = direction;
            float warning = Mathf.Max(0.2f, alternatingWarningTime);
            float delay = Mathf.Max(0.01f, impactDelay);
            float elapsed = 0f;
            bool animated = false;
            while (elapsed < warning + delay)
            {
                if (!animated && elapsed >= warning)
                {
                    PlayAttackAnimation(direction);
                    animated = true;
                }
                DrawAlternating(danger, safe, true, elapsed / (warning + delay), 1f);
                yield return null;
                elapsed += Time.deltaTime;
            }
            // 빨간 예고 영역만 한 번 타격한다. 이동하는 동안에는 피해가 없다.
            DamagePlayerInBox(danger.center, danger.size);
            GroundSlamEffect.Play(danger.center, danger.size);
            elapsed = 0f;
            float linger = 0.25f + Mathf.Max(0f, alternatingWaveGap);
            while (elapsed < linger)
            {
                DrawAlternating(danger, safe, false, elapsed, 1f - elapsed / linger);
                yield return null;
                elapsed += Time.deltaTime;
            }
            hitLeft = !hitLeft;
        }
    }

    private void DrawAlternating(Rect danger, Rect safe, bool warning, float time, float alpha)
    {
        Draw(new[] { danger }, warning, time, alpha);
        Box(safe, new Color(0.12f, 0.9f, 0.8f, 0.1f));
        Line(safe.min, new Vector2(safe.xMax, safe.yMin), 0.04f, Color.cyan);
        Line(new Vector2(safe.xMax, safe.yMin), safe.max, 0.04f, Color.cyan);
        Line(safe.max, new Vector2(safe.xMin, safe.yMax), 0.04f, Color.cyan);
        Line(new Vector2(safe.xMin, safe.yMax), safe.min, 0.04f, Color.cyan);
        UploadGroundMesh();
    }

    private IEnumerator ChargeRoutine()
    {
        Vector2 origin = CenterPosition;
        Vector2 toward = Target != null ? Target.position - origin : HorizontalFacingDirection;
        Vector2 direction = toward.sqrMagnitude > 0.001f ? toward.normalized : HorizontalFacingDirection;
        LastMoveDirection = direction;
        Collider2D[] bodies = GetComponentsInChildren<Collider2D>();
        float depth = 1f;
        float width = Mathf.Max(0.5f, chargeWidth);
        Vector2 side = Vector2.Perpendicular(direction);
        foreach (Collider2D body in bodies)
        {
            if (!IsChargeBody(body)) continue;
            Vector2 size = body.bounds.size;
            depth = Mathf.Max(depth, Mathf.Abs(direction.x) * size.x + Mathf.Abs(direction.y) * size.y);
            width = Mathf.Max(width, Mathf.Abs(side.x) * size.x + Mathf.Abs(side.y) * size.y);
        }
        // 경고 시작 시 방향과 최대 도착점을 고정한다. 벽이 사라져도 예고 밖까지 달리지 않는다.
        float planned = AvailableChargeDistance(bodies, direction, Mathf.Max(1f, chargeDistance), out bool plannedWall);
        float warning = Mathf.Max(0.2f, chargeWarningTime);
        float delay = Mathf.Max(0.01f, impactDelay);
        float elapsed = 0f;
        bool animated = false;
        while (elapsed < warning + delay)
        {
            if (!animated && elapsed >= warning) { PlayAttackAnimation(direction); animated = true; }
            DrawChargeWarning(origin, direction, planned, depth, width, elapsed / (warning + delay));
            yield return null;
            elapsed += Time.deltaTime;
        }
        bool hitPlayer = false;
        bool hitWall = false;
        float traveled = 0f;
        var fixedFrame = new WaitForFixedUpdate();
        do
        {
            yield return fixedFrame;
            float remaining = Mathf.Max(0f, planned - traveled);
            // 마지막 이동도 조금 더 검사해 실제 벽 접촉 여부를 확인한다.
            float step = Mathf.Min(Mathf.Max(0.1f, chargeSpeed) * Time.fixedDeltaTime, remaining);
            float allowed = AvailableChargeDistance(bodies, direction, step + WallSkin * 2f, out bool wallAhead);
            hitWall = wallAhead && allowed <= step + 0.001f;
            step = Mathf.Min(step, allowed);
            Vector2 start = CenterPosition;
            Vector2 next = Rigidbody.position + direction * step;
            Rigidbody.position = next;
            transform.position = new Vector3(next.x, next.y, transform.position.z);
            Physics2D.SyncTransforms();
            // 이동 전후를 연결한 박스로 검사해 빠른 돌진에도 플레이어를 건너뛰지 않는다.
            if (!hitPlayer)
            {
                float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                Collider2D hit = Physics2D.OverlapBox(start + direction * (step * 0.5f),
                    new Vector2(step + depth, width), angle, PlayerInteractLayer);
                if (hit != null) { DealDamageToPlayer(AttackDamage); hitPlayer = true; }
            }
            traveled += step;
            if (hitWall || remaining <= 0.001f || step <= 0f) break;
        } while (traveled < planned - 0.001f);

        Rigidbody.linearVelocity = Vector2.zero;
        // 계획된 벽이 그대로 있는지도 확인한다. 빈 공간에서 멈추면 기절하지 않는다.
        if (!hitWall && plannedWall)
            hitWall = AvailableChargeDistance(bodies, direction, WallSkin * 2f, out bool stillWall) <= WallSkin && stillWall;
        effectMesh.Clear();
        if (hitWall)
        {
            GroundSlamEffect.Play(CenterPosition, Vector2.one * 3f);
            elapsed = 0f;
            while (elapsed < Mathf.Max(0.1f, wallStunTime))
            {
                DrawStunStars(elapsed);
                yield return null;
                elapsed += Time.deltaTime;
            }
        }
        else yield return new WaitForSeconds(Mathf.Max(0.1f, chargeMissRecovery));
    }

    private bool IsChargeBody(Collider2D body) => body != null && body.enabled && !body.isTrigger
        && body.attachedRigidbody == Rigidbody && body.gameObject.activeInHierarchy;

    private float AvailableChargeDistance(Collider2D[] bodies, Vector2 direction, float distance, out bool hitWall)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(chargeWallLayers);
        float available = distance;
        hitWall = false;
        foreach (Collider2D body in bodies)
        {
            if (!IsChargeBody(body)) continue;
            wallHits.Clear();
            body.Cast(direction, filter, wallHits, distance + WallSkin);
            foreach (RaycastHit2D hit in wallHits)
            {
                if (hit.collider == null || hit.collider.isTrigger || hit.rigidbody == Rigidbody) continue;
                float safeDistance = Mathf.Max(0f, hit.distance - WallSkin);
                if (safeDistance <= available) { available = safeDistance; hitWall = true; }
            }
        }
        return available;
    }

    private void DrawChargeWarning(Vector2 origin, Vector2 direction, float distance, float depth, float width, float progress)
    {
        vertices.Clear(); colors.Clear(); triangles.Clear();
        Vector2 side = Vector2.Perpendicular(direction) * width * 0.5f;
        Vector2 start = origin - direction * depth * 0.5f;
        Vector2 end = origin + direction * (distance + depth * 0.5f);
        Quad(start - side, end - side, end + side, start + side,
            new Color(1f, 0.12f, 0.05f, Mathf.Lerp(0.15f, 0.65f, progress)));
        Line(start, end, 0.06f, new Color(1f, 0.7f, 0.2f, 0.9f));
        Line(end, end - direction * 0.7f + side * 0.5f, 0.08f, Color.yellow);
        Line(end, end - direction * 0.7f - side * 0.5f, 0.08f, Color.yellow);
        UploadGroundMesh();
    }

    private void DrawStunStars(float time)
    {
        vertices.Clear(); colors.Clear(); triangles.Clear();
        for (int i = 0; i < 3; i++)
        {
            float angle = time * 4f + i * Mathf.PI * 2f / 3f;
            Vector2 p = CenterPosition + Vector2.up * 1.8f + new Vector2(Mathf.Cos(angle) * 0.7f, Mathf.Sin(angle) * 0.22f);
            Line(p - Vector2.up * 0.15f, p + Vector2.up * 0.15f, 0.07f, Color.yellow);
            Line(p - Vector2.right * 0.15f, p + Vector2.right * 0.15f, 0.07f, Color.yellow);
        }
        UploadGroundMesh();
    }

    private void CreateSkillAnchors()
    {
        ClearSkillObjects();
        Rect area = SkillArea;
        foreach (float x in new[] { -0.32f, 0.32f })
        foreach (float y in new[] { -0.25f, 0.25f })
        {
            Vector2 position = area.center + new Vector2(area.width * x, area.height * y);
            // 벽 내부에는 칼 걸이를 생성하지 않는다. 기존 플레이어 설치 기둥도 계속 사용할 수 있다.
            var filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(chargeWallLayers);
            var overlaps = new List<Collider2D>();
            if (Physics2D.OverlapBox(position, new Vector2(0.7f, 0.9f), 0f, filter, overlaps) > 0) continue;
            skillAnchors.Add(BossKnifeAnchor.Create(position));
        }
    }

    private void ClearSkillObjects()
    {
        foreach (BossKnifeAnchor anchor in skillAnchors)
            if (anchor != null) { anchor.gameObject.SetActive(false); Destroy(anchor.gameObject); }
        skillAnchors.Clear();
    }
}
