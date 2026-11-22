using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Boss2의 특수 스킬 부분. 일반 내려찍기와 같은 경고/균열 메시를 사용한다.
public partial class Boss2
{
    [Header("Charge Skill")]
    [SerializeField, Min(0.2f)] private float chargeWarningTime = 1.2f;
    [SerializeField, Min(0.1f)] private float chargeSpeed = 16f;
    [SerializeField, Min(0.5f)] private float chargeWidth = 2f;
    [SerializeField, Min(0.1f)] private float wallStunTime = 3.5f;
    [SerializeField, Min(0.1f)] private float chargeMissRecovery = 0.6f;
    [Tooltip("2페이즈 첫 충돌 후 두 번째 돌진 경고를 시작하기까지의 짧은 정지 시간")]
    [SerializeField, Min(0f)] private float phaseTwoChargePause = 0.35f;
    [Tooltip("실제 벽 콜라이더만 검사합니다. 트리거는 제외합니다.")]
    [SerializeField] private LayerMask chargeWallLayers = 1 << 7;

    private int completedNormalAttacks;
    private bool specialInProgress;
    private Vector2 skillCenter;
    private readonly List<RaycastHit2D> wallHits = new List<RaycastHit2D>();
    private const float WallSkin = 0.05f;

    public void SetSkillCenter(Vector2 center) => skillCenter = center;

    private IEnumerator ChargeRoutine()
    {
        int count = attackPhaseTwo ? 2 : 1;
        for (int i = 0; i < count; i++)
            yield return ChargeOnce(i == count - 1);
    }

    private IEnumerator ChargeOnce(bool stunOnImpact)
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
        // 거리 제한 없이 실제 벽까지 예고한다. 방향은 경고 시작 시 고정한다.
        float planned = AvailableChargeDistance(bodies, direction, Mathf.Infinity, out bool plannedWall);
        // 벽이 전혀 없는 잘못된 전투장에서는 무한히 맵 밖으로 달리지 않는다.
        if (!plannedWall)
        {
            yield return new WaitForSeconds(Mathf.Max(0.1f, chargeMissRecovery));
            yield break;
        }
        float warning = Mathf.Max(0.2f, chargeWarningTime);
        float delay = Mathf.Max(0.01f, impactDelay);
        float elapsed = 0f;
        while (elapsed < warning)
        {
            DrawChargeWarning(origin, direction, planned, depth, width, elapsed / (warning + delay));
            yield return null;
            elapsed += Time.deltaTime;
        }
        PlayAttackAnimation(direction);
        elapsed = 0f;
        while (elapsed < delay)
        {
            DrawChargeWarning(origin, direction, planned, depth, width, (warning + elapsed) / (warning + delay));
            yield return null;
            elapsed += Time.deltaTime;
        }
        bool hitPlayer = false;
        bool hitWall = false;
        var fixedFrame = new WaitForFixedUpdate();
        while (!hitWall)
        {
            yield return fixedFrame;
            // 경고 후 벽이 이동/사라져도 옛 도착점에서 멈추지 않고 현재 벽을 찾는다.
            float wallDistance = AvailableChargeDistance(bodies, direction, Mathf.Infinity, out bool hasWall);
            if (!hasWall) break;
            DrawChargeWarning(origin, direction, Vector2.Distance(origin, CenterPosition) + wallDistance,
                depth, width, 1f);
            // 마지막 이동도 조금 더 검사해 실제 벽 접촉 여부를 확인한다.
            float step = Mathf.Max(0.1f, chargeSpeed) * Time.fixedDeltaTime;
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
        }

        Rigidbody.linearVelocity = Vector2.zero;
        effectMesh.Clear();
        if (hitWall)
        {
            GroundSlamEffect.Play(CenterPosition, Vector2.one * 3f);
            if (!stunOnImpact)
            {
                yield return new WaitForSeconds(Mathf.Max(0f, phaseTwoChargePause));
                yield break;
            }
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

    private void ClearSkillObjects() => RestoreAirborne();
}
