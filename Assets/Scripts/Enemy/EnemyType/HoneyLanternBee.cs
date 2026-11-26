using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public sealed class HoneyLanternBee : Enemy
{
    [SerializeField] private SpriteRenderer visual;

    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[8];
    private readonly WaitForFixedUpdate physicsStep = new WaitForFixedUpdate();
    private Vector3 restPosition;
    private bool charging;

    protected override bool CanDealContactDamage => !charging;

    protected override void Awake()
    {
        base.Awake();
        restPosition = visual.transform.localPosition;
    }

    protected override void OnInitialized()
    {
        charging = false;
        visual.transform.localPosition = restPosition;
    }

    protected override IEnumerator AttackRoutine()
    {
        Vector2 delta = Target.position - CenterPosition;
        Vector2 direction = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
            ? new Vector2(Mathf.Sign(delta.x), 0f)
            : new Vector2(0f, Mathf.Sign(delta.y));
        LastMoveDirection = direction;
        Vector2 start = Rigidbody.position;
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(LayerMask.GetMask("Obstacle"));
        float distance = 2.65f;
        int count = Rigidbody.Cast(direction, filter, wallHits, distance + 0.05f);
        for (int i = 0; i < count; i++)
            distance = Mathf.Min(distance, Mathf.Max(0f, wallHits[i].distance - 0.05f));

        Vector2 end = start + direction * distance;
        var area = direction.x == 0f ? new Vector2(1.1f, distance + 1.1f)
            : new Vector2(distance + 1.1f, 1.1f);
        ShowAttackArea((start + end) * 0.5f, area, 0.76f);
        yield return new WaitForSeconds(0.53f);

        charging = true;
        bool hit = false;
        for (float elapsed = Time.fixedDeltaTime; ; elapsed += Time.fixedDeltaTime)
        {
            Rigidbody.MovePosition(Vector2.Lerp(start, end, elapsed / 0.23f));
            yield return physicsStep;
            if (!hit && DamagePlayerInBox(CenterPosition, Vector2.one * 1.1f))
            {
                DelayContactDamage(Data.contactDamageInterval);
                hit = true;
            }
            if (elapsed >= 0.23f)
                break;
        }
        charging = false;
        yield return new WaitForSeconds(0.8f);
    }

    private void LateUpdate()
    {
        if (IsDead || Time.deltaTime <= 0f)
            return;
        visual.transform.localPosition = restPosition + Vector3.up * (Mathf.Sin(Time.time * 13f) * 0.065f);
        if (Mathf.Abs(LastMoveDirection.x) > 0.3f)
            visual.flipX = LastMoveDirection.x < 0f;
    }

    protected override void OnDeath()
    {
        visual.transform.localPosition = restPosition;
        base.OnDeath();
    }
}
