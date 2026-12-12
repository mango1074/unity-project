using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public sealed class NightcapCaveCreature : Enemy
{
    [SerializeField] private Transform visual;
    [SerializeField] private bool springSlime;

    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[8];
    private readonly WaitForFixedUpdate physicsFrame = new WaitForFixedUpdate();
    private Vector3 visualRest, visualScale;
    private Vector2 previousPosition;
    private bool windingUp, movingAttack;
    private float airHeight, stepTime;

    protected override bool CanDealContactDamage => !movingAttack;

    protected override void Awake()
    {
        base.Awake();
        visualRest = visual.localPosition;
        visualScale = visual.localScale;
    }

    protected override void OnInitialized()
    {
        previousPosition = Rigidbody.position;
        windingUp = movingAttack = false;
        airHeight = stepTime = 0f;
        visual.localPosition = visualRest;
        visual.localScale = visualScale;
    }

    protected override IEnumerator AttackRoutine()
    {
        Vector2 start = Rigidbody.position;
        Vector2 heading = (Target.position - start).normalized;
        if (heading == Vector2.zero) heading = LastMoveDirection;
        if (!springSlime)
            heading = Mathf.Abs(heading.x) > Mathf.Abs(heading.y)
                ? new Vector2(Mathf.Sign(heading.x), 0f) : new Vector2(0f, Mathf.Sign(heading.y));
        LastMoveDirection = heading;

        float requested = springSlime ? Mathf.Min(3.1f, Vector2.Distance(start, Target.position)) : 2.5f;
        float distance = ClearTravelDistance(heading, requested);
        Vector2 end = start + heading * distance;
        Vector2 hitOffset = CenterPosition - start;
        Vector2 attackSize = springSlime ? new Vector2(1.75f, 1.75f)
            : new Vector2(0.95f + Mathf.Abs(heading.x) * distance, 0.95f + Mathf.Abs(heading.y) * distance);
        Vector2 warningCenter = springSlime ? end + hitOffset : (start + end) * 0.5f + hitOffset;

        float warningTime = springSlime ? 0.72f : 0.58f;
        windingUp = true;
        ShowAttackArea(warningCenter, attackSize, warningTime + 0.32f);
        yield return new WaitForSeconds(warningTime);
        windingUp = false;
        movingAttack = true;
        float duration = springSlime ? 0.3f : 0.23f;
        float elapsed = 0f;
        bool hit = false;
        do
        {
            elapsed += Time.fixedDeltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            airHeight = springSlime ? Mathf.Sin(Mathf.PI * progress) * 0.5f : 0f;
            Rigidbody.MovePosition(Vector2.Lerp(start, end, progress));
            yield return physicsFrame;
            if (!springSlime && !hit && DamagePlayerInBox(CenterPosition, Vector2.one * 0.95f))
            {
                hit = true;
                DelayContactDamage(Data.contactDamageInterval);
            }
        } while (elapsed < duration);

        if (springSlime && DamagePlayerInBox(CenterPosition, attackSize))
            DelayContactDamage(Data.contactDamageInterval);
        movingAttack = false;
        airHeight = 0f;
        yield return new WaitForSeconds(springSlime ? 0.82f : 0.96f);
    }

    private float ClearTravelDistance(Vector2 heading, float requested)
    {
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(LayerMask.GetMask("Obstacle"));
        int hitCount = Rigidbody.Cast(heading, filter, wallHits, requested + 0.04f);
        for (int i = 0; i < hitCount; i++)
            requested = Mathf.Min(requested, Mathf.Max(0f, wallHits[i].distance - 0.04f));
        return requested;
    }

    private void LateUpdate()
    {
        if (IsDead || Time.deltaTime <= 0f) return;
        Vector2 position = Rigidbody.position;
        bool stepping = (position - previousPosition).sqrMagnitude > 0.00002f;
        previousPosition = position;
        stepTime = stepping && !movingAttack ? stepTime + Time.deltaTime * 11f : 0f;
        float scaleY = windingUp ? 0.76f : 1f;
        float bob = Mathf.Abs(Mathf.Sin(stepTime)) * 0.09f;
        visual.localPosition = visualRest + Vector3.up * (airHeight + bob - (windingUp ? 0.07f : 0f));
        visual.localScale = new Vector3(visualScale.x * (windingUp ? 1.13f : 1f), visualScale.y * scaleY, visualScale.z);
    }

    protected override void OnStunned() => OnInitialized();

    protected override void OnDeath()
    {
        visual.localPosition = visualRest;
        visual.localScale = visualScale;
        base.OnDeath();
    }
}
