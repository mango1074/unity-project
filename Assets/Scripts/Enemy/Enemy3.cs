using System.Collections;
using UnityEngine;

/// <summary>전방의 폭 3, 길이 4 영역으로 칼날을 날리는 적.</summary>
public class Enemy3 : Enemy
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

    private GameObject flyingBlade;

    protected override IEnumerator AttackRoutine()
    {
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
        ShowAttackArea(origin + direction * length * 0.5f,
            BoxSize(direction, length, width), readyTime + launchDelay);
        yield return new WaitForSeconds(readyTime);

        PlayAttackAnimation(direction);
        // 모션을 먼저 보여 준다. 이 대기 중에는 검기와 피해 판정이 없다.
        if (launchDelay > 0f)
            yield return new WaitForSeconds(launchDelay);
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
        yield return new WaitForSeconds(Mathf.Max(0f, attackEndTime));
    }

    private static Vector2 BoxSize(Vector2 direction, float length, float width)
    {
        return direction.x != 0f ? new Vector2(length, width) : new Vector2(width, length);
    }

    private void CreateBlade(Vector2 direction, float width, float depth)
    {
        ClearBlade();
        if (bladeSprite == null) return;
        flyingBlade = new GameObject("Enemy3 Flying Blade");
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

    protected override void OnInitialized() { base.OnInitialized(); ClearBlade(); }
    protected override void OnDeath() { ClearBlade(); base.OnDeath(); }
    protected override void OnDisable() { ClearBlade(); base.OnDisable(); }

    private void OnDestroy()
    {
        ClearBlade();
    }
}
