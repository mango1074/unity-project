using UnityEngine;
using System.Collections.Generic;

public class Knife : MonoBehaviour
{
    [SerializeField] private float knifeSpeed = 20f;    // 칼 속도
    private float maxFlightTime; // 사거리에 해당하는 비행 시간 (사거리 = 시간 * 칼 속도)
    private bool isCollected = false; // 이미 회수 처리됐는지 확인
    private bool isStuck = false; // 박혔는지 확인
    private float flightTimer = 0f;

    //public float damage;
    private Rigidbody2D rb;
    private LineRenderer lineRenderer;
    public bool IsChainThrow { get; private set; }
    private readonly HashSet<Enemy> chainHits = new HashSet<Enemy>();
    private readonly List<Vector2> chainPoints = new List<Vector2>();
    private float polygonDamage, polygonScale, polygonBonusPerHit;
    private float polygonStunDuration;
    private bool returnKnifeToStock = true;
    private bool chainFinished;
    private Enemy chainTarget;
    private Vector2 chainDirection;
    private int remainingBounces;
    private float chainDamage, chainRange, damageRetention;
    private TrailRenderer chainTrail;
    private SpriteRenderer blade;
    private Color bladeColor;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        lineRenderer = GetComponent<LineRenderer>();
        blade = GetComponentInChildren<SpriteRenderer>();
        if (blade != null) bladeColor = blade.color;

        maxFlightTime = Manager.Instance.knifeDistance / knifeSpeed;
    }
    public void Init(Vector2 direction)
    {
        Vector2 spawnPosition = transform.position;
        float spawnRotation = transform.eulerAngles.z;
        IsChainThrow = false;
        returnKnifeToStock = true;
        chainTarget = null;
        chainHits.Clear();
        chainPoints.Clear();
        chainFinished = false;
        if (chainTrail != null) { chainTrail.emitting = false; chainTrail.Clear(); }
        if (blade != null) blade.color = bladeColor;
        isStuck = false;
        isCollected = false;

        transform.name = "Knife";
        rb.bodyType = RigidbodyType2D.Dynamic;
        // 풀에서 Transform만 옮기면 첫 FixedUpdate의 물리 좌표가 이전 위치에 남는다.
        // 특히 이전 위치가 벽 안이면 연쇄 칼이 발사 직후 회수되므로 즉시 함께 갱신한다.
        rb.position = spawnPosition;
        rb.rotation = spawnRotation;
        rb.angularVelocity = 0f;
        gameObject.layer = LayerMask.NameToLayer("Knife");
        maxFlightTime = Manager.Instance.knifeDistance / knifeSpeed;
        rb.linearVelocity = direction * knifeSpeed;
        flightTimer = 0f;
        lineRenderer.enabled = true;
    }

    public void InitChain(Vector2 direction, PlayerCombatSkills skills, bool returnKnifeToStock = true)
    {
        Init(direction);
        this.returnKnifeToStock = returnKnifeToStock;
        IsChainThrow = true;
        chainDirection = direction == Vector2.zero ? Vector2.down : direction.normalized;
        remainingBounces = skills.extraBounces;
        // 발사 시점의 공격력을 저장한다. 튕길 때의 감소는 직접 타격에만 적용한다.
        chainDamage = skills.CurrentChainDamage;
        chainRange = skills.bounceRange;
        damageRetention = skills.bounceDamageRetention;
        polygonDamage = Mathf.Max(0f, skills.chainPolygonDamage) + chainDamage;
        polygonBonusPerHit = skills.chainPolygonBonusPerHit;
        polygonScale = skills.chainPolygonScale;
        polygonStunDuration = skills.chainPolygonStunDuration;
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        lineRenderer.enabled = false; // 이동용 칼의 연결선과 구분한다.
        if (blade != null) blade.color = new Color(1f, 0.68f, 0.2f);
        if (chainTrail == null)
        {
            chainTrail = gameObject.AddComponent<TrailRenderer>();
            chainTrail.sharedMaterial = CombatSkillVfx.Material;
            chainTrail.time = 0.18f;
            chainTrail.startWidth = 0.22f;
            chainTrail.endWidth = 0f;
            chainTrail.startColor = new Color(1f, 0.7f, 0.2f, 0.85f);
            chainTrail.endColor = new Color(1f, 0.3f, 0.05f, 0f);
            chainTrail.sortingOrder = 25;
            chainTrail.minVertexDistance = 0.06f;
        }
        chainTrail.Clear();
        chainTrail.emitting = true;
    }
    private void LateUpdate()
    {
        Transform playerTransform = Manager.Instance.player.transform;
        if (lineRenderer.enabled)
        {
            lineRenderer.SetPosition(0, playerTransform.position);
            lineRenderer.SetPosition(1, transform.position);
        }
    }
    private void FixedUpdate()
    {
        if (isCollected || isStuck) return; // 이미 박혔거나 회수됐으면 체크 불필요

        if (IsChainThrow) { TickChain(); return; }

        flightTimer += Time.fixedDeltaTime;
        if (flightTimer >= maxFlightTime)
        {
            // Debug.Log("사거리 초과, 자동 회수");
            KnifeCollect(); // 사거리를 넘으면 자동으로 회수 처리
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isCollected || IsChainThrow) return;
        if (collision.CompareTag("Player")
        ||collision.CompareTag("Knife")
        ||collision.CompareTag("PlayerAttack")
        ||collision.gameObject.layer == LayerMask.NameToLayer("EnemySpawnTrigger"))
            return;
        else if (collision.CompareTag("PlayerInteraction"))
        { 
            // Debug.Log("부딪힌 Knife 회수");
            KnifeCollect();
            return;
        }

        // 박힌 뒤에는 플레이어의 회수만 허용하고, 지나가는 적에게 다시 붙지 않는다.
        if (isStuck) return;
        isStuck = true; // 벽에 박혔으니 더 이상 사거리 체크 안 함
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.bodyType = RigidbodyType2D.Kinematic;
        if (Manager.Instance.knifeStuck != null && Manager.Instance.knifeStuck != gameObject){
            Manager.Instance.knifeStuck.GetComponent<Knife>().KnifeCollect();
            // Debug.Log("원래 있던 Knife 회수");
        }
        Manager.Instance.isKnifeStuck = true;
        Manager.Instance.knifeStuck = gameObject;
        if (collision.CompareTag("Enemy"))
        {
            transform.SetParent(collision.transform, true);
        }
        // Debug.Log("매니저에 오브젝트 넣음");
        gameObject.layer = LayerMask.NameToLayer("Default"); // 칼과 플레이어와 겹칠 수 있게 해줌
        Manager.Instance.player.GetComponent<PlayerController>().StuckTimerReset();
    }
    public void KnifeCollect()
    {
        if (isCollected) return;
        isCollected = true;
        rb.linearVelocity = Vector2.zero;
        if (chainTrail != null) { chainTrail.emitting = false; chainTrail.Clear(); }
        lineRenderer.enabled = false;
        gameObject.SetActive(false);
        transform.SetParent(Manager.Instance.pool.transform, true);
        if (Manager.Instance.knifeStuck == gameObject)
        {
            Manager.Instance.knifeStuck = null;
            Manager.Instance.isKnifeStuck = false;
        }
        if (returnKnifeToStock)
            Manager.Instance.knifeNum = Mathf.Min(Manager.Instance.knifeNum + 1, Manager.Instance.MaxKnifeCount);
        // Debug.Log("KnifeCollect!");

        gameObject.layer = LayerMask.NameToLayer("Knife"); // 칼과 플레이어와 겹칠 수 없게 해줌
        return;
    }

    private void TickChain()
    {
        if (Manager.Instance == null || Manager.Instance.Vitality != null && Manager.Instance.Vitality.IsDead)
        { KnifeCollect(); return; }
        flightTimer += Time.fixedDeltaTime;
        if (flightTimer >= (chainHits.Count == 0 ? maxFlightTime : 4f)) { FinishChain(); return; }
        Vector2 start = rb.position;
        if (chainTarget != null)
        {
            if (!chainTarget.CanReceivePlayerAttack) chainTarget = FindChainTarget(start);
            if (chainTarget == null) { FinishChain(); return; }
            chainDirection = (chainTarget.PlayerAttackPoint - start).normalized;
        }
        float step = knifeSpeed * Time.fixedDeltaTime;
        var hits = Physics2D.CircleCastAll(start, 0.12f, chainDirection, step);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (PlayerSkillHit.IsWall(hit.collider)) { FinishChain(); return; }
            var enemy = hit.collider != null ? hit.collider.GetComponentInParent<Enemy>() : null;
            if (enemy == null || !enemy.CanReceivePlayerAttack || chainHits.Contains(enemy)) continue;
            rb.position = start + chainDirection * hit.distance;
            transform.position = rb.position;
            HitChainEnemy(enemy);
            return;
        }
        rb.position = start + chainDirection * step;
        transform.rotation = Quaternion.FromToRotation(Vector3.down, chainDirection);
    }

    private void HitChainEnemy(Enemy enemy)
    {
        Vector2 hitPoint = enemy.PlayerAttackPoint;
        if (!chainHits.Add(enemy) || !enemy.ReceivePlayerStrike(chainDamage)) return;
        chainPoints.Add(hitPoint); // 사망/이동 이후에도 타격 당시 위치를 유지한다.
        if (remainingBounces <= 0) { FinishChain(); return; }
        remainingBounces--;
        chainDamage *= damageRetention;
        chainTarget = FindChainTarget(rb.position);
        if (chainTarget == null) { FinishChain(); return; }
        chainDirection = (chainTarget.PlayerAttackPoint - rb.position).normalized;
        transform.rotation = Quaternion.FromToRotation(Vector3.down, chainDirection);
    }

    private void FinishChain()
    {
        if (isCollected || chainFinished) return;
        chainFinished = true;
        // 서로 다른 적 세 마리 이상을 맞혔을 때. 외부 회수/사망 취소는 발동하지 않는다.
        float damage = polygonDamage * PlayerCombatSkills.PolygonMultiplier(chainPoints.Count, polygonBonusPerHit);
        if (damage > 0f)
            ChainPolygonBurst.Play(chainPoints, damage, polygonScale, polygonStunDuration);
        KnifeCollect();
    }

    private Enemy FindChainTarget(Vector2 origin)
    {
        Enemy nearest = null;
        float best = chainRange * chainRange;
        foreach (var collider in Physics2D.OverlapCircleAll(origin, chainRange))
        {
            var enemy = collider.GetComponentInParent<Enemy>();
            if (enemy == null || !enemy.CanReceivePlayerAttack || chainHits.Contains(enemy)) continue;
            float distance = (enemy.PlayerAttackPoint - origin).sqrMagnitude;
            if (distance > best || !PlayerSkillHit.ClearPath(origin, enemy.PlayerAttackPoint)) continue;
            best = distance;
            nearest = enemy;
        }
        return nearest;
    }
}
