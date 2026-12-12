using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public sealed class QuarryStoneclaw : Enemy
{
    private enum Stance { Guard, Windup, Strike, Recovery }
    private const float WindupSeconds = 0.65f;
    private const float StrikeSeconds = 0.13f;
    private const float RecoverySeconds = 1.25f;
    private const float GuardFlashSeconds = 0.16f;

    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private Sprite facingSouth;
    [SerializeField] private Sprite facingNorth;
    [SerializeField] private Sprite facingEast;

    private Stance stance;
    private Vector3 restPosition;
    private Vector3 restScale;
    private Color restColor;
    private float flashUntil;

    protected override void Awake()
    {
        base.Awake();
        restPosition = visual.transform.localPosition;
        restScale = visual.transform.localScale;
        restColor = visual.color;
    }

    protected override void OnInitialized()
    {
        stance = Stance.Guard;
        flashUntil = 0f;
        ResetPose();
        UpdateVisual();
    }

    protected override bool CanDealContactDamage => stance != Stance.Strike;

    protected override IEnumerator AttackRoutine()
    {
        Vector2 direction = CardinalDirection(Target.position - CenterPosition);
        LastMoveDirection = direction;
        var size = direction.x == 0f ? new Vector2(1.55f, 1.75f) : new Vector2(1.75f, 1.55f);
        Vector2 impactCenter = CenterPosition + direction * 0.9f;

        stance = Stance.Windup;
        ShowAttackArea(impactCenter, size, WindupSeconds);
        yield return new WaitForSeconds(WindupSeconds);

        stance = Stance.Strike;
        if (DamagePlayerInBox(impactCenter, size))
            DelayContactDamage(Data.contactDamageInterval);
        yield return new WaitForSeconds(StrikeSeconds);

        stance = Stance.Recovery;
        yield return new WaitForSeconds(RecoverySeconds);
        stance = Stance.Guard;
    }

    protected override void OnTriggerEnter2D(Collider2D hit)
    {
        if (IsDead)
            return;

        bool fromKnife = hit.CompareTag("Knife");
        if (!fromKnife && !hit.CompareTag("PlayerAttack"))
            return;

        bool guarding = stance == Stance.Guard || stance == Stance.Windup;
        if (guarding && Vector2.Dot(CardinalDirection(LastMoveDirection), HitOrigin(hit, fromKnife).normalized) >= 0.72f)
        {
            flashUntil = Time.time + GuardFlashSeconds;
            return;
        }

        base.OnTriggerEnter2D(hit);
    }

    private Vector2 HitOrigin(Collider2D hit, bool fromKnife)
    {
        // The blade may already be stopped by its own collision callback.
        if (fromKnife && hit.attachedRigidbody != null && hit.attachedRigidbody.linearVelocity.sqrMagnitude > 0.01f)
            return -hit.attachedRigidbody.linearVelocity;

        return (Target != null ? Target.position : (Vector2)hit.bounds.center) - CenterPosition;
    }

    private void LateUpdate()
    {
        if (!IsDead && Time.deltaTime > 0f)
            UpdateVisual();
    }

    private void UpdateVisual()
    {
        Vector2 direction = CardinalDirection(LastMoveDirection);
        visual.sprite = direction.y > 0f ? facingNorth : direction.y < 0f ? facingSouth : facingEast;
        visual.flipX = direction.x < 0f;
        visual.color = Time.time < flashUntil ? new Color(1f, 0.83f, 0.52f) : restColor;

        Vector2 offset = Vector2.zero;
        float height = 1f;
        switch (stance)
        {
            case Stance.Windup:
                offset = -direction * 0.12f;
                height = 1.13f;
                break;
            case Stance.Strike:
                offset = direction * 0.24f;
                height = 0.9f;
                break;
            case Stance.Recovery:
                offset = -direction * 0.08f;
                height = 0.82f;
                break;
        }

        visual.transform.localPosition = restPosition + (Vector3)offset;
        visual.transform.localScale = new Vector3(restScale.x, restScale.y * height, restScale.z);
    }

    protected override void OnStunned()
    {
        stance = Stance.Guard;
        ResetPose();
    }

    protected override void OnDeath()
    {
        ResetPose();
        base.OnDeath();
    }

    private void ResetPose()
    {
        visual.color = restColor;
        visual.transform.localPosition = restPosition;
        visual.transform.localScale = restScale;
    }

    private static Vector2 CardinalDirection(Vector2 direction)
    {
        if (direction == Vector2.zero)
            return Vector2.down;

        return Mathf.Abs(direction.x) > Mathf.Abs(direction.y)
            ? new Vector2(Mathf.Sign(direction.x), 0f)
            : new Vector2(0f, Mathf.Sign(direction.y));
    }
}
