using System.Collections;
using UnityEngine;
using BossEffect = BossAttackVfx.Effect;

[RequireComponent(typeof(Rigidbody2D), typeof(Animator))]
public sealed class DungeonBoss : Enemy
{
    private enum BossStyle { Mooncap, Stoneclaw, HoneyQueen }

    private readonly struct StrikeZone
    {
        public readonly Vector2 Center;
        public readonly Vector2 Size;

        public StrikeZone(Vector2 center, Vector2 size)
        {
            Center = center;
            Size = size;
        }
    }

    [SerializeField] private BossStyle style;
    [SerializeField] private SpriteRenderer visual;
    [SerializeField] private EnemyAttackArea warningPrefab;
    [SerializeField] private Vector2 arenaSize = new Vector2(16f, 12f);
    [SerializeField] private Vector2 arenaOffset;

    private readonly EnemyAttackArea[] warnings = new EnemyAttackArea[3];
    private readonly RaycastHit2D[] wallHits = new RaycastHit2D[8];
    private readonly WaitForFixedUpdate physicsStep = new WaitForFixedUpdate();
    private BossHealthHUD healthHud;
    private BossAttackVfx attackVfx;
    private Rect arena;
    private Vector2 home;
    private Vector3 idlePosition;
    private Vector3 idleScale;
    private Color idleColor;
    private bool engaged;
    private bool windingUp;
    private float airHeight;
    private int attackIndex;

    private bool IsEnraged => Health <= MaxHealth * 0.5f;
    private float Windup => IsEnraged ? 0.64f : 0.92f;

    protected override void Awake()
    {
        base.Awake();
        attackVfx = GetComponent<BossAttackVfx>();
        home = Rigidbody.position;
        arena = new Rect(home + arenaOffset - arenaSize * 0.5f, arenaSize);
        idlePosition = visual.transform.localPosition;
        idleScale = visual.transform.localScale;
        idleColor = visual.color;
        for (int i = 0; i < warnings.Length; i++)
        {
            warnings[i] = Instantiate(warningPrefab, transform);
            warnings[i].gameObject.SetActive(false);
        }
    }

    protected override void OnInitialized()
    {
        engaged = false;
        attackIndex = 0;
        ResetPose();
    }

    protected override void FixedUpdate()
    {
        if (IsDead || Target == null)
            return;

        bool playerIsAlive = Manager.Instance != null
            && (Manager.Instance.Vitality == null || !Manager.Instance.Vitality.IsDead);
        if (!playerIsAlive || !arena.Contains(Target.position))
        {
            if (engaged)
                ResetEncounter();
            return;
        }

        if (!engaged)
        {
            engaged = true;
            if (healthHud == null)
                healthHud = FindFirstObjectByType<BossHealthHUD>();
            if (healthHud != null)
                healthHud.Show(this);
            GameSaveManager.Instance?.Discoveries.Discover(Data);
        }

        base.FixedUpdate();
    }

    protected override void OnTriggerEnter2D(Collider2D hit)
    {
        if (engaged)
            base.OnTriggerEnter2D(hit);
    }

    protected override IEnumerator AttackRoutine()
    {
        int pattern = attackIndex++ % 3;
        LastMoveDirection = AimDirection();

        if (style == BossStyle.Mooncap)
        {
            switch (pattern)
            {
                case 0: yield return SporeBurst(); break;
                case 1: yield return MyceliumCross(); break;
                default: yield return FallingCap(); break;
            }
        }
        else if (style == BossStyle.HoneyQueen)
        {
            switch (pattern)
            {
                case 0: yield return HoneySplatter(); break;
                case 1: yield return WingGust(); break;
                default: yield return ShellCharge(); break;
            }
        }
        else
        {
            switch (pattern)
            {
                case 0: yield return PincerSweep(); break;
                case 1: yield return Rockfall(); break;
                default: yield return ShellCharge(); break;
            }
        }

        yield return new WaitForSeconds(IsEnraged ? 0.72f : 1.12f);
    }

    private IEnumerator SporeBurst()
    {
        var aim = AimDirection();
        var side = Vector2.Perpendicular(aim) * 2.25f;
        var target = Target.position;
        var size = Vector2.one * 2.05f;
        yield return TelegraphAndStrike(Windup, BossEffect.Burst, Vector2.zero,
            new StrikeZone(InsideArena(target), size),
            new StrikeZone(InsideArena(target + side), size),
            new StrikeZone(InsideArena(target - side), size));
    }

    private IEnumerator MyceliumCross()
    {
        var root = CenterPosition;
        float span = IsEnraged ? 12f : 10f;
        yield return TelegraphAndStrike(Windup + 0.12f, BossEffect.Line, Vector2.zero,
            new StrikeZone(root, new Vector2(span, 1.7f)),
            new StrikeZone(root, new Vector2(1.7f, span)));
    }

    private IEnumerator FallingCap()
    {
        const float duration = 0.44f;
        var landing = ClearDestination(InsideArena(Target.position, 1.65f), 6f);
        var zone = new StrikeZone(landing, Vector2.one * 3.2f);
        windingUp = true;
        ShowWarning(0, zone, Windup + duration);
        yield return new WaitForSeconds(Windup);
        windingUp = false;
        yield return MoveDuringAttack(landing, duration, 0.9f, false);
        ClearWarnings();
        attackVfx?.Play(BossEffect.Impact, zone.Center, zone.Size, Vector2.zero);
        StrikePlayer(zone.Center, zone.Size);
    }

    private IEnumerator HoneySplatter()
    {
        Vector2 target = Target.position;
        Vector2 aim = AimDirection();
        Vector2 side = Vector2.Perpendicular(aim) * 2.45f;
        Vector2 size = Vector2.one * (IsEnraged ? 2.6f : 2.25f);
        yield return TelegraphAndStrike(Windup, BossEffect.Burst, Vector2.zero,
            new StrikeZone(InsideArena(target), size),
            new StrikeZone(InsideArena(target + aim * 1.8f + side), size),
            new StrikeZone(InsideArena(target + aim * 1.8f - side), size));
    }

    private IEnumerator WingGust()
    {
        Vector2 origin = CenterPosition;
        Vector2 aim = AimDirection();
        Vector2 side = Vector2.Perpendicular(aim);
        Vector2 size = aim.x == 0f ? new Vector2(2.3f, 8.5f) : new Vector2(8.5f, 2.3f);
        Vector2 front = origin + aim * 2.15f;
        yield return TelegraphAndStrike(Windup + 0.08f, BossEffect.Line, aim,
            new StrikeZone(front + side * 2.55f, size),
            new StrikeZone(front - side * 2.55f, size));
    }

    private IEnumerator PincerSweep()
    {
        var aim = AimDirection();
        var side = new Vector2(-aim.y, aim.x);
        var width = aim.x == 0f ? new Vector2(3.6f, 2.6f) : new Vector2(2.6f, 3.6f);
        Vector2 front = CenterPosition + aim * 1.7f;
        yield return TelegraphAndStrike(Windup, BossEffect.Line, aim,
            new StrikeZone(front + side * 1.0f, width));
        yield return new WaitForSeconds(0.18f);
        yield return TelegraphAndStrike(Windup * 0.79f, BossEffect.Line, aim,
            new StrikeZone(front - side * 1.0f, width));
    }

    private IEnumerator Rockfall()
    {
        var target = Target.position;
        var aim = AimDirection();
        var side = Vector2.Perpendicular(aim);
        var size = Vector2.one * 2.35f;
        yield return TelegraphAndStrike(Windup + 0.18f, BossEffect.Burst, Vector2.zero,
            new StrikeZone(InsideArena(target), size),
            new StrikeZone(InsideArena(target + side * 2.4f + aim), size),
            new StrikeZone(InsideArena(target - side * 2.4f - aim), size));
    }

    private IEnumerator ShellCharge()
    {
        var aim = AimDirection();
        var start = CenterPosition;
        var edge = InsideArena(start + aim * 7.1f, 1.25f);
        var destination = ClearDestination(aim.x == 0f ? new Vector2(start.x, edge.y) : new Vector2(edge.x, start.y), 7.1f);
        float distance = Vector2.Distance(start, destination) + 2.15f;
        var size = aim.x == 0f ? new Vector2(2.15f, distance) : new Vector2(distance, 2.15f);
        const float duration = 0.34f;
        windingUp = true;
        ShowWarning(0, new StrikeZone((start + destination) * 0.5f, size), Windup + duration);
        yield return new WaitForSeconds(Windup);
        windingUp = false;
        yield return MoveDuringAttack(destination, duration, 0f, true);
        ClearWarnings();
    }

    private IEnumerator TelegraphAndStrike(float delay, BossEffect effect, Vector2 direction, params StrikeZone[] zones)
    {
        windingUp = true;
        for (int i = 0; i < zones.Length; i++)
            ShowWarning(i, zones[i], delay);
        yield return new WaitForSeconds(delay);
        windingUp = false;
        ClearWarnings();
        foreach (var zone in zones)
        {
            Vector2 orientation = direction == Vector2.zero && effect == BossEffect.Line
                ? (zone.Size.y > zone.Size.x ? Vector2.up : Vector2.right)
                : direction;
            attackVfx?.Play(effect, zone.Center, zone.Size, orientation);
        }
        foreach (var zone in zones)
            if (StrikePlayer(zone.Center, zone.Size))
                break;
    }

    private bool StrikePlayer(Vector2 center, Vector2 size)
    {
        if (!DamagePlayerInBox(center, size))
            return false;

        DelayContactDamage(Data.contactDamageInterval);
        return true;
    }

    private IEnumerator MoveDuringAttack(Vector2 destination, float duration, float height, bool dealContact)
    {
        DelayContactDamage(duration + Time.fixedDeltaTime);
        var start = Rigidbody.position;
        var contactSize = Vector2.one * 2.15f;
        float elapsed = 0f;
        float nextDustAt = 0f;
        bool hit = false;
        do
        {
            elapsed += Time.fixedDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            airHeight = Mathf.Sin(Mathf.PI * t) * height;
            Rigidbody.MovePosition(Vector2.Lerp(start, destination, t));
            yield return physicsStep;
            if (dealContact)
            {
                if (elapsed >= nextDustAt)
                {
                    attackVfx?.Play(BossEffect.Impact, CenterPosition, contactSize, LastMoveDirection);
                    nextDustAt += 0.085f;
                }
                if (!hit)
                    hit = StrikePlayer(CenterPosition, contactSize);
            }
        }
        while (elapsed < duration);
        airHeight = 0f;
    }

    private Vector2 ClearDestination(Vector2 point, float limit)
    {
        var delta = point - Rigidbody.position;
        float length = Mathf.Min(delta.magnitude, limit);
        if (length < 0.01f)
            return Rigidbody.position;

        var direction = delta.normalized;
        var filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(LayerMask.GetMask("Obstacle"));
        int contacts = Rigidbody.Cast(direction, filter, wallHits, length + 0.09f);
        for (int i = 0; i < contacts; i++)
            length = Mathf.Min(length, Mathf.Max(0f, wallHits[i].distance - 0.09f));
        return Rigidbody.position + direction * length;
    }

    private Vector2 AimDirection()
    {
        var delta = Target.position - CenterPosition;
        return Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
            ? new Vector2(Mathf.Sign(delta.x), 0f)
            : new Vector2(0f, Mathf.Sign(delta.y));
    }

    private Vector2 InsideArena(Vector2 point, float margin = 0.85f)
        => new Vector2(Mathf.Clamp(point.x, arena.xMin + margin, arena.xMax - margin),
            Mathf.Clamp(point.y, arena.yMin + margin, arena.yMax - margin));

    private void ShowWarning(int index, StrikeZone zone, float duration)
    {
        var warning = warnings[index];
        warning.gameObject.SetActive(true);
        warning.GetComponent<SpriteRenderer>().color = style == BossStyle.Mooncap
            ? new Color(1f, 0.46f, 0.74f)
            : new Color(1f, 0.49f, 0.27f);
        warning.Setup(zone.Center, zone.Size.x, zone.Size.y, duration);
    }

    private void LateUpdate()
    {
        if (IsDead || Time.deltaTime <= 0f)
            return;

        float breath = engaged ? Mathf.Sin(Time.time * 5f) * 0.035f : 0f;
        float squash = windingUp ? 0.87f : 1f;
        visual.transform.localScale = new Vector3(idleScale.x * (windingUp ? 1.07f : 1f),
            idleScale.y * (squash + breath), idleScale.z);
        visual.transform.localPosition = idlePosition + Vector3.up * airHeight;
        if (Mathf.Abs(LastMoveDirection.x) > 0.5f)
            visual.flipX = LastMoveDirection.x < 0f;
        visual.color = IsEnraged ? new Color(1f, 0.79f, 0.75f, idleColor.a) : idleColor;
    }

    private void ResetEncounter()
    {
        if (healthHud != null)
            healthHud.Hide(this);

        // Release only knives attached to this boss before returning it home.
        foreach (var knife in GetComponentsInChildren<Knife>())
            knife.KnifeCollect();

        Rigidbody.position = home;
        transform.position = new Vector3(home.x, home.y, transform.position.z);
        Init();
    }

    protected override void OnStunned() => ResetPose();

    protected override void OnDeath()
    {
        if (healthHud != null)
            healthHud.Hide(this);
        ResetPose();
        var save = GameSaveManager.Instance;
        if (TavernUiTheme.IsMainScene(gameObject.scene.path) && save?.Discoveries.DefeatRegionalBoss(Data) == true)
            save.SetNotice(Data.EnemyId switch
            {
                104 => "달갓 대왕 첫 격파 · 달빛 포자 2개",
                105 => "채석장 집게왕 첫 격파 · 왕집게 갑각 2개",
                _ => "호박등 여왕벌 첫 격파 · 여왕의 로열젤리 2개"
            });
        base.OnDeath();
    }

    protected override void OnDisable()
    {
        if (healthHud != null)
            healthHud.Hide(this);
        ClearWarnings();
        attackVfx?.Clear();
        base.OnDisable();
    }

    private void ResetPose()
    {
        windingUp = false;
        airHeight = 0f;
        visual.transform.localPosition = idlePosition;
        visual.transform.localScale = idleScale;
        visual.color = idleColor;
        visual.flipX = false;
        ClearWarnings();
        attackVfx?.Clear();
    }

    private void ClearWarnings()
    {
        foreach (var warning in warnings)
            if (warning != null && warning.gameObject.activeSelf)
                warning.Stop();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.7f, 0.33f, 0.8f);
        Gizmos.DrawWireCube(transform.position + (Vector3)arenaOffset, arenaSize);
    }
}
