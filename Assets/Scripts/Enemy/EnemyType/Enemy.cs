using System.Collections;
using UnityEngine;

/// 모든 적이 공유하는 이동, 피격, 체력, 사망 처리를 담당한다.
/// 적마다 달라지는 공격은 AttackRoutine을 오버라이드해서 구현한다.
public class Enemy : MonoBehaviour
{
    private static bool enemyCollisionConfigured;
    private static readonly int IdleStateHash = Animator.StringToHash("Base Layer.Idle");

    [Header("Enemy Settings")]
    [SerializeField] private EnemyData enemyData;
    [SerializeField] private Rigidbody2D target;
    [UnityEngine.Serialization.FormerlySerializedAs("player")]
    [Tooltip("피격 판정용 InteractionArea의 PlayerInteract 레이어")]
    [SerializeField] private LayerMask playerInteractLayer;
    [SerializeField] private SPUMEnemyVisual spumVisual;
    private bool initialized;
    private bool alwaysChaseFromSpawn;

    [Header("Spawn")]
    [SerializeField, Min(0f)] private float spawnActionDelay = 0.5f;
    private float spawnReadyAt;
    private bool waitingAfterSpawn;
    private float nextContactDamageAt;
    private int playerBodyLayer;
    private Collider2D[] playerBodyColliders;

    [Header("Death Effect")]
    [SerializeField, Min(0f)] private float deathFadeDuration = 1f;

    private float speed;
    private float maxHealth;
    private float followDetectRange;
    private float health;
    private float damage;
    private float attackDetectRange;

    // anim
    private Vector2 moveDirection;
    private Vector2 lastMoveDirection = Vector2.down;

    // attack
    private bool isAttacking;
    private float attackReady;
    private float attackDur;
    private float attackEnd;
    private WaitForSeconds attackEndWait;
    private Coroutine attackCoroutine;
    private EnemyAttackArea enemyAttackArea;

    // death
    private bool isDying;
    private Coroutine deathCoroutine;
    private SpriteRenderer[] spriteRenderers;
    private Color[] originalSpriteColors;
    private Collider2D[] colliders;
    private bool[] originalColliderStates;

    private Rigidbody2D rb;
    private Animator anim;
    private float stunnedUntil;
    private bool stunActive;
    private EnemyStunStars stunStars;
    public bool IsStunned => stunActive && !isDying;

    /// 도형 공격의 기절: 진행 중인 공격을 취소하고, 해제 후 새 경고부터 시작한다.
    public void ApplyStun(float duration)
    {
        if (duration <= 0f || !CanReceivePlayerAttack) return;
        stunnedUntil = Mathf.Max(stunnedUntil, Time.time + duration);
        if (stunActive) return;
        stunActive = true;
        StopCurrentAttack();
        OnStunned();
        moveDirection = Vector2.zero;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        if (spumVisual != null) spumVisual.FreezeIdle();
        else { UpdateAnimation(); anim.speed = 0f; }
        stunStars = EnemyStunStars.Create(this);
    }

    // 별도 패턴의 경고/포즈가 남지 않도록 자식 클래스가 정리한다.
    protected virtual void OnStunned() { }

    private void ClearStun()
    {
        if (stunStars != null) { stunStars.gameObject.SetActive(false); Destroy(stunStars.gameObject); }
        stunStars = null;
        stunnedUntil = 0f;
        if (!stunActive) return;
        stunActive = false;
        if (spumVisual != null) spumVisual.ResetVisual();
        if (anim != null) anim.speed = 1f;
        if (rb != null) rb.bodyType = waitingAfterSpawn ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
    }

    protected Rigidbody2D Rigidbody => rb;
    // 모든 적이 공유하는 감지/공격 기준점. 데이터 수정도 즉시 반영한다.
    protected Vector2 CenterPosition => rb.position + enemyData.centerOffset;
    protected Rigidbody2D Target => target;
    protected Animator Animator => anim;
    protected Vector2 HorizontalFacingDirection => spumVisual != null
        ? spumVisual.HorizontalFacingDirection
        : (lastMoveDirection.x > 0f ? Vector2.right : Vector2.left);
    protected LayerMask PlayerInteractLayer => playerInteractLayer.value | (playerBodyLayer < 0 ? 0 : 1 << playerBodyLayer);
    protected float AttackDamage => damage;
    protected float AttackRange => attackDetectRange;
    protected float DetectionRange => followDetectRange;
    protected virtual bool AlwaysChasesPlayer => enemyData != null && enemyData.kind == EnemyKind.Boss;
    public bool HasUnlimitedAggro => alwaysChaseFromSpawn || AlwaysChasesPlayer;

    /// Init 후 소환한 쪽에서 호출한다. 일반 풀 재사용 시에는 다시 기본 인지 범위를 사용한다.
    public void SetAlwaysChasePlayer(bool enabled) => alwaysChaseFromSpawn = enabled;
    protected bool CanDetectTarget(float distance) => HasUnlimitedAggro || distance <= followDetectRange;
    protected float AttackImpactDelay => Mathf.Max(0f, attackDur);
    protected float Health => health;
    // 사망 페이드가 끝나기 전에도 전투 관리자가 처치 여부를 확인할 수 있다.
    public bool IsDead => isDying;
    public EnemyData Data => enemyData;
    public Vector2 PlayerAttackPoint => CenterPosition;
    public bool CanReceivePlayerAttack
    {
        get
        {
            if (!initialized || isDying || !isActiveAndEnabled || rb == null || !rb.simulated) return false;
            foreach (var collider in colliders)
                if (collider != null && collider.enabled && collider.gameObject.activeInHierarchy) return true;
            return false;
        }
    }
    public float CurrentHealth => health;
    public float MaximumHealth => maxHealth;
    protected float MaxHealth => maxHealth;
    protected Vector2 LastMoveDirection
    {
        get => lastMoveDirection;
        set => lastMoveDirection = value;
    }

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        if (spumVisual == null) spumVisual = GetComponentInChildren<SPUMEnemyVisual>(true);
        if (spumVisual != null)
        {
            spumVisual.Initialize();
            anim = spumVisual.AnimationController;
        }

        spriteRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        originalSpriteColors = new Color[spriteRenderers.Length];
        for (int i = 0; i < spriteRenderers.Length; i++)
            originalSpriteColors[i] = spriteRenderers[i].color;

        colliders = GetComponentsInChildren<Collider2D>(true);
        originalColliderStates = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
            originalColliderStates[i] = colliders[i].enabled;

        if (target == null && Manager.Instance != null && Manager.Instance.player != null)
            target = Manager.Instance.player.GetComponent<Rigidbody2D>();

        rb.gravityScale = 0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.freezeRotation = true;
        playerBodyLayer = LayerMask.NameToLayer("Player");
    }

    /// <summary>풀에서 꺼낸 적의 공통 상태를 초기화한다.</summary>
    public virtual void Init()
    {
        ClearStun();
        alwaysChaseFromSpawn = false;
        StopCurrentAttack();
        if (deathCoroutine != null) StopCoroutine(deathCoroutine);
        isDying = false;
        deathCoroutine = null;
        RestoreAfterDeath();

        if (spumVisual == null) anim.runtimeAnimatorController = enemyData.animCon;
        else spumVisual.ResetVisual();
        anim.speed = 1f;
        speed = enemyData.speed;
        damage = enemyData.damage;
        health = enemyData.maxHealth;
        maxHealth = enemyData.maxHealth;
        followDetectRange = enemyData.detectRange;
        attackDetectRange = enemyData.AttackRange;
        attackReady = enemyData.attackReady;
        attackDur = enemyData.attackDur;
        attackEnd = enemyData.attackEnd;
        attackEndWait = new WaitForSeconds(enemyData.attackEnd);

        // 풀에서 다시 등장할 때마다 대기 시간을 새로 시작한다.
        spawnReadyAt = Time.time + Mathf.Max(0f, spawnActionDelay);
        nextContactDamageAt = spawnReadyAt;
        waitingAfterSpawn = spawnActionDelay > 0f;
        rb.bodyType = waitingAfterSpawn ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
        isAttacking = false;
        moveDirection = Vector2.zero;
        lastMoveDirection = Vector2.down;

        initialized = true;
        if (target == null && Manager.Instance != null && Manager.Instance.player != null)
            target = Manager.Instance.player.GetComponent<Rigidbody2D>();
        playerBodyColliders = target != null ? target.GetComponentsInChildren<Collider2D>(true) : null;
        UpdateAnimation();

        OnInitialized();
    }

    /// 자식 클래스에서 적 전용 초기화가 필요할 때 사용하기
    protected virtual void OnInitialized() { }

    // 씬에 직접 배치한 적도 초기화한다. 풀에서 이미 Init한 적은 중복 초기화하지 않는다.
    protected virtual void Start()
    {
        if (!initialized) Init();
    }

    protected virtual void FixedUpdate()
    {
        if (!initialized || isDying)
            return;

        if (stunActive)
        {
            rb.linearVelocity = Vector2.zero;
            if (Time.time < stunnedUntil) return;
            ClearStun();
        }

        // 이동/공격만 잠시 보류한다. 피격과 사망 처리는 계속 가능하다.
        if (waitingAfterSpawn)
        {
            rb.linearVelocity = Vector2.zero;
            if (Time.time < spawnReadyAt) return;
            waitingAfterSpawn = false;
            rb.bodyType = RigidbodyType2D.Dynamic;
        }

        if (target == null) return;

        TryDealContactDamage();

        if (isAttacking)
        {
            if (CanMoveWhileAttacking)
            {
                MoveTowardsTarget();
                UpdateAnimation();
            }
            else rb.linearVelocity = Vector2.zero;
            return;
        }

        float distance = Vector2.Distance(CenterPosition, target.position);
        if (distance <= Mathf.Max(followDetectRange, attackDetectRange))
            GameSaveManager.Instance?.Discoveries.Discover(enemyData);
        if ((WantsPriorityAttack || distance <= attackDetectRange) && CanAttack())
        {
            StartAttack();
        }
        else if (ShouldChaseTarget(distance))
        {
            MoveTowardsTarget();
        }
        else
        {
            moveDirection = Vector2.zero;
        }

        UpdateAnimation();
    }

    /// 상태 이상이나 보스 패턴 전환 등으로 공격 시작을 막을 때 오버라이드하기
    protected virtual bool CanAttack() => true;

    // 궁수는 공격 대기 중에도 사거리 안에서는 제자리에 선다.
    protected virtual bool ShouldChaseTarget(float distance) => CanDetectTarget(distance);

    // 보스의 시간제 패턴은 일반 공격 사거리 밖에서도 시작할 수 있다.
    // 진행 중인 공격과 소환 직후 대기는 FixedUpdate의 기존 검사로 보호된다.
    protected virtual bool WantsPriorityAttack => false;

    // 자폭형처럼 별도 접촉 피해를 사용하지 않는 적의 확장 지점.
    protected virtual bool CanDealContactDamage => true;

    // 자폭 준비처럼 공격 중에도 플레이어를 추적하는 적만 활성화한다.
    protected virtual bool CanMoveWhileAttacking => false;

    // 착지 등 별도 타격 직후 접촉 피해까지 겹쳐 들어오는 것을 방지한다.
    protected void DelayContactDamage(float duration)
    {
        nextContactDamageAt = Mathf.Max(nextContactDamageAt, Time.time + Mathf.Max(0f, duration));
    }

    private void TryDealContactDamage()
    {
        if (!initialized || isDying || !isActiveAndEnabled || !CanDealContactDamage || Time.time < spawnReadyAt
            || enemyData.contactDamage <= 0f || Time.time < nextContactDamageAt
            || playerBodyColliders == null || Manager.Instance == null
            || (Manager.Instance.Vitality != null && Manager.Instance.Vitality.IsDead)) return;

        if (!IsTouchingPlayerBody()) return;

        // 여러 콜라이더에 닿아도 한 번만 적용. 떨어졌다 재접촉해도 간격을 지킨다.
        nextContactDamageAt = Time.time + Mathf.Max(0.05f, enemyData.contactDamageInterval);
        DealDamageToPlayer(enemyData.contactDamage);
    }

    /// 물리 충돌을 꺼도 몸체가 실제로 닿았는지 확인한다. 자폭의 접촉 기폭에도 사용한다.
    protected bool IsTouchingPlayerBody()
    {
        if (colliders == null || playerBodyColliders == null || target == null) return false;

        // Player-Enemy 물리 충돌은 꺼져 있으므로 OnCollision/OnTrigger 대신
        // 콜라이더 모양의 실제 겹침을 검사한다. InteractionArea/공격 트리거는 제외한다.
        foreach (Collider2D body in colliders)
        {
            if (body == null || !body.enabled || body.isTrigger || !body.gameObject.activeInHierarchy
                || body.attachedRigidbody != rb) continue;
            foreach (Collider2D playerBody in playerBodyColliders)
            {
                if (playerBody == null || !playerBody.enabled || playerBody.isTrigger
                    || !playerBody.gameObject.activeInHierarchy || playerBody.gameObject.layer != playerBodyLayer
                    || playerBody.attachedRigidbody != target) continue;
                ColliderDistance2D separation = body.Distance(playerBody);
                if (!separation.isValid || separation.distance > 0f) continue;

                return true;
            }
        }
        return false;
    }

    private void MoveTowardsTarget()
    {
        Vector2 toTarget = target.position - CenterPosition;
        moveDirection = toTarget.normalized;
        lastMoveDirection = moveDirection;
        // 목표에 도착하면 멈춘다. 가까운 거리에서 앞뒤로 넘어가는 떨림을 방지한다.
        float step = Mathf.Min(speed * Time.fixedDeltaTime, toTarget.magnitude);
        Vector2 nextPosition = rb.position + moveDirection * step;
        rb.MovePosition(nextPosition);
        rb.linearVelocity = Vector2.zero;
    }

    private void StartAttack()
    {
        isAttacking = true;
        moveDirection = Vector2.zero;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = CanMoveWhileAttacking ? RigidbodyType2D.Dynamic : RigidbodyType2D.Kinematic;
        // 경고가 표시되는 동안에는 공격하지 않고 정지 자세로 기다린다.
        if (spumVisual != null) spumVisual.SetLocomotion(Vector2.zero);
        attackCoroutine = StartCoroutine(RunAttack());
    }

    private IEnumerator RunAttack()
    {
        yield return AttackRoutine();

        attackCoroutine = null;
        if (!gameObject.activeInHierarchy || isDying)
            yield break;

        rb.bodyType = RigidbodyType2D.Dynamic;
        isAttacking = false;
        UpdateAnimation();
    }

    /// 적마다 다른 공격 패턴을 구현하는 핵심 확장 지점이다.
    /// 기본적으로 공격 중에는 정지한다. CanMoveWhileAttacking으로 추적을 허용할 수 있다.
    protected virtual IEnumerator AttackRoutine()
    {
        Vector2 origin = CenterPosition;
        Vector2 attackDirection = (target.position - origin).normalized;
        float dirX = attackDirection.x < 0f ? -1f : 1f;
        float dirY = attackDirection.y < 0f ? -1f : 1f;
        Vector3 attackOffset;
        Vector2 attackSize;

        if (Mathf.Abs(attackDirection.x) < Mathf.Abs(attackDirection.y))
        {
            attackOffset = new Vector3(0f, dirY, 0f);
            attackSize = new Vector2(1f, 2f);
            dirX = 0f;
        }
        else
        {
            attackOffset = new Vector3(dirX, 0f, 0f);
            attackSize = new Vector2(2f, 1f);
            dirY = 0f;
        }

        lastMoveDirection = new Vector2(dirX, dirY);
        UpdateAnimation();
        // 경고 시작 시 중심을 고정하여 경고와 실제 피해 영역이 일치하게 한다.
        Vector2 attackCenter = origin + (Vector2)attackOffset;
        yield return PrepareAttack(attackCenter, attackSize, lastMoveDirection,
            attackReady, AttackImpactDelay);
        DamagePlayerInBox(attackCenter, attackSize);
        yield return attackEndWait;
    }

    /// 경고 → 모션의 준비 동작 → 타격을 모든 공격에서 같은 순서로 처리한다.
    /// 실제 피해/발사는 이 코루틴이 끝난 뒤에 실행한다. 사망 시 부모 코루틴과 함께 취소된다.
    protected IEnumerator PrepareAttack(Vector2 center, Vector2 size, Vector2 direction,
        float readyTime, float impactDelay)
    {
        readyTime = Mathf.Max(0f, readyTime);
        impactDelay = Mathf.Max(0f, impactDelay);
        ShowAttackArea(center, size, Mathf.Max(0.01f, readyTime + impactDelay));
        if (readyTime > 0f) yield return new WaitForSeconds(readyTime);
        PlayAttackAnimation(direction);
        // float를 yield하면 초 단위 대기가 되지 않는다. 반드시 대기 객체를 사용한다.
        if (impactDelay > 0f) yield return new WaitForSeconds(impactDelay);
        else yield return null; // Animator가 모션을 평가할 기회는 보장한다.
    }

    /// 경고 대기가 끝난 시점에 호출한다. 자식의 공격 패턴에서도 사용할 수 있다.
    protected void PlayAttackAnimation(Vector2 direction)
    {
        if (spumVisual != null) spumVisual.PlayAttack(direction);
    }

    /// 자식 공격에서 공통 경고 영역을 표시한다
    protected void ShowAttackArea(Vector2 position, Vector2 size, float duration, bool followOwner = false)
    {
        enemyAttackArea = Manager.Instance.pool.Get(2).GetComponent<EnemyAttackArea>();
        enemyAttackArea.Setup(position, size.x, size.y, duration);
        if (followOwner) enemyAttackArea.Follow(rb, position - rb.position);
    }

    /// <summary>박스 안의 플레이어에게 기본 공격력에 배율을 곱한 피해를 준다.</summary>
    protected bool DamagePlayerInBox(Vector2 center, Vector2 size, float damageMultiplier = 1f, float angle = 0f)
    {
        Collider2D hit = Physics2D.OverlapBox(center, size, angle, PlayerInteractLayer);
        if (hit == null)
            return false;

        DealAttackDamageToPlayer(damageMultiplier);
        return true;
    }

    // 공격 배율은 방어력 계산 전에 적용한다. 접촉 피해는 별도의 고정값을 사용한다.
    protected void DealAttackDamageToPlayer(float multiplier)
        => DealDamageToPlayer(AttackDamage * Mathf.Max(0f, multiplier));

    /// <summary>원거리/광역 공격 등에서 플레이어에게 피해를 줄 때 사용한다.</summary>
    protected void DealDamageToPlayer(float rawDamage)
    {
        if (Manager.Instance == null) return;
        float finalDamage;
        if (Manager.Instance.Vitality != null)
            finalDamage = Manager.Instance.Vitality.TakeDamage(rawDamage);
        else
        {
            finalDamage = Mathf.Max(0, rawDamage) * (1f - Mathf.Clamp(Manager.Instance.defence, 0, 80) / 100f);
            Manager.Instance.health = Mathf.Max(0, Manager.Instance.health - finalDamage);
        }
        Debug.Log($"플레이어 {finalDamage}피해 입음");
    }

    protected void UpdateAnimation()
    {
        if (spumVisual != null)
        {
            if (!isDying && (!isAttacking || CanMoveWhileAttacking))
                spumVisual.SetLocomotion(moveDirection);
            return;
        }
        anim.SetFloat("MoveX", moveDirection.x);
        anim.SetFloat("MoveY", moveDirection.y);
        anim.SetFloat("LastMoveX", lastMoveDirection.x);
        anim.SetFloat("LastMoveY", lastMoveDirection.y);
        anim.SetBool("IsMoving", moveDirection != Vector2.zero);
    }

    protected virtual void OnTriggerEnter2D(Collider2D collision)
    {
        if (isDying)
            return;

        if (!collision.CompareTag("PlayerAttack") && !collision.CompareTag("Knife"))
            return;

        TakeDamage(collision);
    }

    private void TakeDamage(Collider2D collision)
    {
        // 연쇄 칼은 자체 스윕 판정으로 처리한다. 물리 콜백의 순서와 무관하게 중복 피해를 막는다.
        var knife = collision.GetComponentInParent<Knife>();
        if (knife != null && knife.IsChainThrow) return;
        ReceivePlayerAttack(collision.CompareTag("Knife"), 1f);
    }

    public bool ReceivePlayerAttack(bool thrown, float multiplier = 1f)
    {
        if (Manager.Instance == null || multiplier <= 0f) return false;
        // 이동용 칼은 공격력과 치명타에 관계없이 1만큼 피해를 준다.
        if (thrown) return ReceivePlayerFixedDamage(1f);
        var stats = Manager.Instance.Stats;
        return ReceivePlayerStrike((stats != null ? stats.Current.meleeDamage : Manager.Instance.knifeDamage) * multiplier);
    }

    // 일반 근접 공격과 충전 공격은 대상마다 한 번씩 치명타를 판정한다.
    internal bool ReceivePlayerStrike(float damage)
    {
        if (!CanReceivePlayerAttack || damage <= 0f || Manager.Instance == null ||
            (Manager.Instance.Vitality != null && Manager.Instance.Vitality.IsDead)) return false;
        bool isCritical;
        float finalDamage;
        if (Manager.Instance.Stats != null)
            finalDamage = Manager.Instance.Stats.RollCriticalDamage(damage, out isCritical);
        else
        {
            isCritical = Random.value < Mathf.Clamp(Manager.Instance.criticalChance, 0, 100) / 100f;
            finalDamage = damage * (isCritical ? Manager.Instance.criticalMultiplier : 1f);
        }

        return ApplyPlayerDamage(finalDamage, isCritical);
    }

    // 연쇄 영역 피해처럼 공격력/치명타와 무관한 고정 피해도 같은 피격·사망 처리를 거친다.
    public bool ReceivePlayerFixedDamage(float damage)
    {
        if (!CanReceivePlayerAttack || damage <= 0f || Manager.Instance == null ||
            (Manager.Instance.Vitality != null && Manager.Instance.Vitality.IsDead)) return false;
        return ApplyPlayerDamage(damage, false);
    }

    private bool ApplyPlayerDamage(float finalDamage, bool isCritical)
    {
        health -= finalDamage;
        Transform damagePopup = Manager.Instance.pool.Get(1).transform;
        damagePopup.GetComponent<DamagePopup>().Setup(finalDamage, isCritical, transform);

        // 사망 시에는 기존 Idle 고정/페이드 연출을 우선한다.
        if (health > 0f && spumVisual != null) spumVisual.PlayDamaged();
        if (health > 0f) Sfx.Play(isCritical ? SfxId.EnemyCritical : SfxId.EnemyHit);
        OnDamaged(finalDamage, isCritical);

        if (health <= 0f)
            Die();
        return true;
    }

    /// <summary>피격 애니메이션이나 보스 페이즈 판정을 추가할 때 오버라이드한다.</summary>
    protected virtual void OnDamaged(float receivedDamage, bool isCritical) { }

    /// 자폭도 일반 사망 처리를 사용하되, 아이템 드롭 여부는 호출할 때 정한다.
    protected void SelfDestruct(bool dropItems = true)
    {
        if (isDying) return;
        health = 0f;
        Die(dropItems);
    }

    private void Die(bool dropItems = true)
    {
        if (isDying)
            return;

        ClearStun();
        isDying = true;
        PlayerCombatSkills.Current?.Unlock(enemyData.combatSkillReward);
        Sfx.Play(SfxId.EnemyDie);
        GameSaveManager.Instance?.Discoveries.Discover(enemyData);
        if (Manager.Instance != null && Manager.Instance.player != null)
            Manager.Instance.player.GetComponent<PlayerProgression>()?.OnEnemyDefeated();
        StopCurrentAttack();
        rb.bodyType = RigidbodyType2D.Kinematic;
        SetDeathIdlePose();

        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = false;

        Knife[] attachedKnives = GetComponentsInChildren<Knife>();
        foreach (Knife knife in attachedKnives)
        {
            knife.transform.SetParent(null, true);
            knife.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic;
        }

        if (dropItems) DropItemsOnDeath();
        OnDeath();
        deathCoroutine = StartCoroutine(DeathFadeRoutine());
    }

    private void DropItemsOnDeath()
    {
        if (enemyData == null || enemyData.deathDrops == null || enemyData.deathDrops.Length == 0)
            return;

        // 기존 인벤토리 드롭과 동일한 아이콘/상호작용을 사용하되 소지품은 차감하지 않는다.
        InventoryManager inventory = FindAnyObjectByType<InventoryManager>();
        if (inventory == null)
        {
            Debug.LogWarning("아이템 드롭에 필요한 InventoryManager가 씬에 없습니다.", this);
            return;
        }

        int enemyId = enemyData.EnemyId;
        var save = GameSaveManager.Instance;
        bool guide = enemyId == 1 && GameplayTestSettings.UsesRestaurantProgression &&
            save != null && !save.FirstDayGuideFinished && FindAnyObjectByType<FirstDayTutorial>()?.IsRunning == true;
        int bonus = save?.Discoveries.BeginLoot(enemyId, guide) ?? 0;
        foreach (EnemyItemDrop drop in enemyData.deathDrops)
        {
            if (drop == null || drop.item == null || drop.chancePercent <= 0f) continue;
            bool guaranteed = bonus > 0 &&
                ((enemyId == 1 && (drop.item.itemId == 3000 || (bonus <= 2 && drop.item.itemId == 3103))) ||
                 (enemyId == 2 && drop.item.itemId == 3004));
            if (guide && FirstDayTutorial.NeedsDrop(drop.item.itemId)) guaranteed = true;
            if (guaranteed || drop.chancePercent >= 100f || Random.value < drop.chancePercent / 100f)
            {
                int quantity = Mathf.Clamp(drop.quantity, 1, ItemStackTransfer.MaxStackCount);
                if (enemyId == 3 && bonus > 0 && drop.item.itemId == 3012)
                {
                    quantity = 3;
                    save.SetNotice("첫 보스 격파! 개인 방에서 심홍 등심 연구 · 심홍 요리 3접시 판매가 +15%");
                }
                bool fixedReward = drop.item.itemId is >= 3042 and <= 3044;
                if (fixedReward) quantity = save?.Discoveries.IsFirstRegionalClear(enemyId) == true ? 2 : 1;
                if (drop.item.itemId == 3023 && bonus == 0)
                {
                    if (enemyId == 3) quantity = Random.Range(2, 4);
                    if (enemyId == 5) quantity = 4;
                }
                fixedReward |= drop.item.itemId == 3023 && (enemyId == 3 || enemyId == 5);
                bool ingredient = drop.item.itemType == ItemType.Ingredient || drop.item.itemType == ItemType.PreparedIngredient;
                if (ingredient && !fixedReward && Random.value < EquipmentManager.CurrentUtility.monsterYieldChance)
                    quantity = Mathf.Min(quantity + 1, ItemStackTransfer.MaxStackCount);
                var pickup = inventory.SpawnDroppedItemAt(drop.item, transform.position);
                if (pickup != null) pickup.Initialize(inventory, drop.item, DishGrade.None, 0, quantity);
            }
        }
    }

    private void SetDeathIdlePose()
    {
        moveDirection = Vector2.zero;
        if (spumVisual != null)
        {
            spumVisual.FreezeIdle();
            return;
        }
        anim.SetFloat("MoveX", 0f);
        anim.SetFloat("MoveY", 0f);
        anim.SetBool("IsMoving", false);
        anim.ResetTrigger("DoAttack");

        // 전환 설정과 관계없이 바라보던 방향의 Idle 상태로 즉시 이동한다.
        if (anim.HasState(0, IdleStateHash))
            anim.Play(IdleStateHash, 0, 0f);

        // 같은 프레임에 Idle 스프라이트를 반영한 뒤 페이드 동안 고정한다.
        anim.Update(0f);
        anim.speed = 0f;
    }

    private IEnumerator DeathFadeRoutine()
    {
        float elapsedTime = 0f;

        while (elapsedTime < deathFadeDuration)
        {
            elapsedTime += Time.deltaTime;
            float alphaRatio = deathFadeDuration <= 0f
                ? 0f
                : 1f - Mathf.Clamp01(elapsedTime / deathFadeDuration);

            for (int i = 0; i < spriteRenderers.Length; i++)
            {
                Color color = originalSpriteColors[i];
                color.a *= alphaRatio;
                spriteRenderers[i].color = color;
            }

            yield return null;
        }

        deathCoroutine = null;
        gameObject.SetActive(false);
    }

    private void RestoreAfterDeath()
    {
        for (int i = 0; i < spriteRenderers.Length; i++)
            spriteRenderers[i].color = originalSpriteColors[i];

        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = originalColliderStates[i];
    }

    /// 드롭 아이템이나 보스 연출 등 적 전용 사망 처리를 추가할 때 오버라이드하기
    protected virtual void OnDeath() { }

    protected virtual void OnDisable()
    {
        ClearStun();
        StopCurrentAttack();
        deathCoroutine = null;
    }

    private void StopCurrentAttack()
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }

        if (enemyAttackArea != null)
        {
            enemyAttackArea.Stop();
            enemyAttackArea = null;
        }

        isAttacking = false;
        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }
}
