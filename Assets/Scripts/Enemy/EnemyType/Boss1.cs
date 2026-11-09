using System.Collections;
using UnityEngine;

/// <summary>전방 검기 공격과 사라진 상태의 가로/세로 검기 패턴을 사용하는 보스.</summary>
public class Boss1 : Enemy
{
    [Header("Forward Blade Attack")]
    [SerializeField, Min(0.01f)] private float attackWidth = 3f;
    [SerializeField, Min(0.01f)] private float attackLength = 4f;
    [SerializeField, Min(0f)] private float attackReadyTime = 0.8f;
    [SerializeField, Min(0f)] private float attackEndTime = 2f;
    [Tooltip("공격 모션 시작 후 검기가 발사되기까지의 시간")]
    [SerializeField, Min(0f)] private float bladeLaunchDelay = 0.2f;
    [SerializeField, Min(0.01f)] private float bladeFlightTime = 0.5f;
    [SerializeField] private Sprite bladeSprite;
    [Tooltip("검기의 진행 방향 두께. 외형을 바꿔도 기존 타격 판정을 유지한다.")]
    [SerializeField, Min(0.01f)] private float bladeDepth = 1.2f;

    [Header("Vanish Cross Skill")]
    [Tooltip("피격 판정을 끈 뒤 위로 떠올라 사라지는 데 걸리는 시간")]
    [SerializeField, Min(0.05f)] private float vanishRiseTime = 0.35f;
    [Tooltip("소환 후 첫 스킬까지, 이후 스킬 종료부터 다음 스킬까지의 대기 시간(초)")]
    [SerializeField, Min(0.1f)] private float skillInterval = 10f;
    [SerializeField, Min(0.1f)] private float skillWarningTime = 1f;
    [SerializeField, Min(0.1f)] private float skillBladeFlightTime = 0.8f;
    [SerializeField, Min(0f)] private float skillBetweenWaves = 0.3f;
    [Tooltip("다시 나타난 후 움직이거나 일반 공격하기 전의 대기 시간")]
    [SerializeField, Min(0f)] private float skillRecoveryTime = 0.5f;

    [Header("Landing Attack")]
    [Tooltip("플레이어 위치에 경고를 고정한 뒤, 공중에서 등장하기까지의 시간")]
    [SerializeField, Min(0.1f)] private float landingWarningTime = 1f;
    [Tooltip("공격 모션을 시작하고 바닥에 닿기까지의 시간. 착지 순간 피해가 발생합니다.")]
    [SerializeField, Min(0.05f)] private float landingDropTime = 0.25f;
    [Tooltip("사라질 때 올라가는 높이와 착지할 때 내려오는 높이")]
    [SerializeField, Min(0f)] private float landingHeight = 2.5f;

    private const float SkillLength = 9f;
    private const float SkillWidth = 3f;
    private static readonly Vector2 LandingSize = new Vector2(4f, 4f);
    private float nextSkillAt;
    private bool encounterActive;
    private Vector2 skillCenter;
    private Vector2 vanishedPosition;
    private bool isVanished;
    private Renderer[] hiddenRenderers;
    private bool[] previousRenderingOff;
    private Collider2D[] hiddenColliders;
    private bool[] previousColliderEnabled;

    private GameObject flyingBlade;

    public void SetSkillCenter(Vector2 center) => skillCenter = center;

    // 씬에 남겨둔 프리팹 견본이 시간만 지나 원격 스킬을 실행하지 않도록
    // 실제 보스 소환을 완료한 전투 관리자가 명시적으로 활성화한다.
    public void ActivateEncounter(Vector2 center)
    {
        SetSkillCenter(center);
        if (encounterActive) return;
        encounterActive = true;
        nextSkillAt = Time.time + Mathf.Max(0.1f, skillInterval);
    }

    protected override bool WantsPriorityAttack => encounterActive && Time.time >= nextSkillAt;
    protected override bool CanDealContactDamage => !isVanished;

    protected override IEnumerator AttackRoutine()
    {
        if (WantsPriorityAttack)
        {
            yield return VanishCrossRoutine();
            yield break;
        }

        Vector2 origin = CenterPosition;
        Vector2 toward = Target.position - origin;
        Vector2 direction = Mathf.Abs(toward.x) >= Mathf.Abs(toward.y)
            ? (toward.x < 0f ? Vector2.left : Vector2.right)
            : (toward.y < 0f ? Vector2.down : Vector2.up);
        float width = Mathf.Max(0.01f, attackWidth);
        float length = Mathf.Max(0.01f, attackLength);
        float duration = Mathf.Max(0.01f, bladeFlightTime);
        float readyTime = Mathf.Max(0f, attackReadyTime);
        float launchDelay = Mathf.Max(0f, bladeLaunchDelay);
        LastMoveDirection = direction;
        yield return PrepareAttack(origin + direction * length * 0.5f,
            BoxSize(direction, length, width), direction, readyTime, launchDelay);
        yield return FlyBlade(origin, direction, length, width, duration);
        yield return new WaitForSeconds(Mathf.Max(0f, attackEndTime));
    }

    private IEnumerator VanishCrossRoutine()
    {
        // 추적 중인 보스/플레이어 위치가 아닌 고정된 전투 구역 중심을 사용한다.
        Vector2 center = skillCenter;
        yield return RiseAndVanishRoutine();
        yield return SkillWave(center, Vector2.right); // 9 x 3, 왼쪽 → 오른쪽
        if (skillBetweenWaves > 0f) yield return new WaitForSeconds(skillBetweenWaves);
        yield return SkillWave(center, Vector2.down);  // 3 x 9, 위 → 아래
        yield return LandingRoutine();
        if (skillRecoveryTime > 0f) yield return new WaitForSeconds(skillRecoveryTime);
        nextSkillAt = Time.time + Mathf.Max(0.1f, skillInterval);
    }

    private IEnumerator RiseAndVanishRoutine()
    {
        // 원래 위치/표시 상태를 저장하고, 상승 시작부터 피격과 접촉 피해를 막는다.
        Vanish();
        RestoreRenderers();
        Rigidbody.linearVelocity = Vector2.zero;
        float duration = Mathf.Max(0.05f, vanishRiseTime);
        float height = Mathf.Max(0f, landingHeight);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
            float t = elapsed / duration;
            // 착지의 역방향처럼 처음에는 빠르게 올라가고 위에서 감속한다.
            SetBodyPosition(vanishedPosition + Vector2.up * (height * (1f - (1f - t) * (1f - t))));
        }

        for (int i = 0; i < hiddenRenderers.Length; i++)
            if (hiddenRenderers[i] != null) hiddenRenderers[i].forceRenderingOff = true;
        // 공중 좌표가 다음 패턴이나 풀 재사용의 기준 위치로 남지 않게 한다.
        SetBodyPosition(vanishedPosition);
    }

    private IEnumerator LandingRoutine()
    {
        // 이 시점에 한 번만 저장한다. 경고 중 플레이어가 이동해도 추적하지 않는다.
        Vector2 landingCenter = Target != null ? Target.position : skillCenter;
        Vector2 centerOffset = CenterPosition - Rigidbody.position;
        Vector2 landingPosition = landingCenter - centerOffset;
        float warningTime = Mathf.Max(0.1f, landingWarningTime);
        float dropTime = Mathf.Max(0.05f, landingDropTime);
        ShowAttackArea(landingCenter, LandingSize, warningTime + dropTime);
        yield return new WaitForSeconds(warningTime);

        // 외형만 먼저 드러낸다. 착지 전까지 콜라이더/피격은 계속 비활성화한다.
        SetBodyPosition(landingPosition + Vector2.up * landingHeight);
        RestoreRenderers();
        LastMoveDirection = Vector2.down;
        PlayAttackAnimation(LastMoveDirection);
        float elapsed = 0f;
        while (elapsed < dropTime)
        {
            yield return null;
            elapsed = Mathf.Min(dropTime, elapsed + Time.deltaTime);
            float t = elapsed / dropTime;
            // 아래로 가속하며 떨어져 착지하는 느낌을 낸다.
            SetBodyPosition(landingPosition + Vector2.up * (landingHeight * (1f - t * t)));
        }

        // 중심 오프셋을 보정하여 경고 중앙과 실제 공격 중심을 일치시킨다.
        DelayContactDamage(Mathf.Max(0.1f, skillRecoveryTime));
        Reappear(landingPosition);
        GroundSlamEffect.Play(landingCenter, LandingSize);
        DamagePlayerInBox(landingCenter, LandingSize);
    }

    private IEnumerator SkillWave(Vector2 center, Vector2 direction)
    {
        float warningTime = Mathf.Max(0.1f, skillWarningTime);
        ShowAttackArea(center, BoxSize(direction, SkillLength, SkillWidth), warningTime);
        yield return new WaitForSeconds(warningTime);
        // 시작점을 경고 영역의 가장자리로 설정한다. 경고 자체에는 피해가 없다.
        yield return FlyBlade(center - direction * (SkillLength * 0.5f), direction,
            SkillLength, SkillWidth, Mathf.Max(0.1f, skillBladeFlightTime));
    }

    private IEnumerator FlyBlade(Vector2 origin, Vector2 direction, float length, float width, float duration)
    {
        float depth = Mathf.Min(length, Mathf.Max(0.01f, bladeDepth));
        CreateBlade(direction, width, depth);
        float elapsed = 0f;
        float previousFront = 0f;
        bool hasHit = false;

        while (elapsed < duration)
        {
            elapsed = Mathf.Min(duration, elapsed + Time.deltaTime);
            float center = Mathf.Lerp(depth * 0.5f, length - depth * 0.5f, elapsed / duration);
            float front = Mathf.Min(length, center + depth * 0.5f);
            float back = Mathf.Max(0f, Mathf.Min(previousFront, center - depth * 0.5f));
            if (flyingBlade != null)
                flyingBlade.transform.position = origin + direction * center;

            // 이전 프레임부터 지나온 구간도 검사해서 빠르게 날아가도 관통하지 않는다.
            // 한 발에 한 번만 피해를 주며, 판정은 경고 범위 밖으로 나가지 않는다.
            if (!hasHit)
                hasHit = DamagePlayerInBox(origin + direction * ((back + front) * 0.5f),
                    BoxSize(direction, front - back, width));
            previousFront = front;
            yield return null;
        }

        ClearBlade();
    }

    private void Vanish()
    {
        vanishedPosition = Rigidbody.position;
        isVanished = true;
        // GameObject를 비활성화하면 패턴 코루틴과 보스 HUD까지 멈추므로 외형/판정만 끈다.
        // forceRenderingOff는 SPUM 애니메이션의 enabled/색상 키에 덮어써지지 않는다.
        hiddenRenderers = GetComponentsInChildren<Renderer>(true);
        previousRenderingOff = new bool[hiddenRenderers.Length];
        for (int i = 0; i < hiddenRenderers.Length; i++)
        {
            previousRenderingOff[i] = hiddenRenderers[i].forceRenderingOff;
            hiddenRenderers[i].forceRenderingOff = true;
        }
        hiddenColliders = GetComponentsInChildren<Collider2D>(true);
        previousColliderEnabled = new bool[hiddenColliders.Length];
        for (int i = 0; i < hiddenColliders.Length; i++)
        {
            previousColliderEnabled[i] = hiddenColliders[i].enabled;
            hiddenColliders[i].enabled = false;
        }
    }

    private void SetBodyPosition(Vector2 position)
    {
        Rigidbody.position = position;
        // 순간 이동/낙하 시 보간된 이전 위치가 한 프레임 보이지 않게 함께 갱신한다.
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }

    private void RestoreRenderers()
    {
        if (hiddenRenderers == null) return;
        for (int i = 0; i < hiddenRenderers.Length; i++)
            if (hiddenRenderers[i] != null) hiddenRenderers[i].forceRenderingOff = previousRenderingOff[i];
    }

    private void Reappear(Vector2? position = null)
    {
        if (!isVanished) return;
        // 정상 완료는 착지 위치, 중도 취소는 사라지기 전 위치로 복구한다.
        SetBodyPosition(position ?? vanishedPosition);
        Rigidbody.linearVelocity = Vector2.zero;
        RestoreRenderers();
        for (int i = 0; i < hiddenColliders.Length; i++)
            if (hiddenColliders[i] != null)
                hiddenColliders[i].enabled = !IsDead && previousColliderEnabled[i];
        isVanished = false;
        hiddenRenderers = null;
        hiddenColliders = null;
    }

    protected override void OnTriggerEnter2D(Collider2D collision)
    {
        // 같은 물리 프레임에 이미 예약된 피격 콜백까지 차단한다.
        if (!isVanished) base.OnTriggerEnter2D(collision);
    }

    private static Vector2 BoxSize(Vector2 direction, float length, float width)
    {
        return direction.x != 0f ? new Vector2(length, width) : new Vector2(width, length);
    }

    private void CreateBlade(Vector2 direction, float width, float depth)
    {
        ClearBlade();
        if (bladeSprite == null) return;
        flyingBlade = new GameObject("Boss1 Flying Blade");
        SpriteRenderer renderer = flyingBlade.AddComponent<SpriteRenderer>();
        renderer.sprite = bladeSprite;
        SpriteRenderer source = null;
        foreach (SpriteRenderer candidate in GetComponentsInChildren<SpriteRenderer>())
        {
            // 첫 렌더러는 그림자일 수 있으므로 가장 앞쪽의 몸체 렌더러를 기준으로 한다.
            int layer = SortingLayer.GetLayerValueFromID(candidate.sortingLayerID);
            int sourceLayer = source == null ? int.MinValue
                : SortingLayer.GetLayerValueFromID(source.sortingLayerID);
            if (source == null || layer > sourceLayer
                || (layer == sourceLayer && candidate.sortingOrder > source.sortingOrder))
                source = candidate;
        }
        if (source != null)
        {
            renderer.sharedMaterial = source.sharedMaterial;
            renderer.sortingLayerID = source.sortingLayerID;
            renderer.sortingOrder = source.sortingOrder + 10;
        }
        // 원본 검기는 아래로 볼록한 모양이다. 볼록한 날이 진행 방향을 향하게 한다.
        flyingBlade.transform.rotation = Quaternion.Euler(0f, 0f,
            Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f);
        flyingBlade.transform.localScale = new Vector3(width / bladeSprite.bounds.size.x,
            depth / bladeSprite.bounds.size.y, 1f);
    }

    private void ClearBlade()
    {
        if (flyingBlade != null) Destroy(flyingBlade);
        flyingBlade = null;
    }

    protected override void OnInitialized()
    {
        base.OnInitialized();
        ClearBlade();
        Reappear();
        // 스포너를 통하지 않은 직접 배치에서는 초기 위치를 중심으로 쓴다.
        skillCenter = CenterPosition;
        encounterActive = false;
        nextSkillAt = Time.time + Mathf.Max(0.1f, skillInterval);
    }
    protected override void OnDeath() { ClearBlade(); Reappear(); base.OnDeath(); }
    protected override void OnDisable()
    {
        encounterActive = false;
        base.OnDisable();
        ClearBlade();
        Reappear();
    }

    private void OnDestroy()
    {
        ClearBlade();
    }
}
