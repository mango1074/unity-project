using TMPro;
using UnityEngine;
using System.Collections;
using UnityEditor.Build.Content;
using UnityEditor;
using System.Runtime.ConstrainedExecution;

public class Enemy : MonoBehaviour
{
    [SerializeField] private EnemyData enemyData;
    [SerializeField] private Rigidbody2D target;
    [SerializeField] private LayerMask player;

    private float speed;
    private float maxHealth;
    private float detectRange;
    private float health;
    private float damage;
    private float attackRange;

    private Vector2 moveDirection;
    private Vector2 attackDir;
    private Vector2 lastMoveDirection = Vector2.down;
    private Vector3 attackOffset;
    private bool isAttacking=false;
    private Collider2D hit;
    private float getDamage;
    private Coroutine attackCoroutine;
    private EnemyAttackArea enemyAttackArea;

    private Rigidbody2D rb;
    private Collider2D coll; // 캡슐이든 box이든 Collider2D로 조정 가능
    private Animator anim;
    private WaitForFixedUpdate wait; // 죽음 애니메이션 대기
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        coll = GetComponent<Collider2D>();
        anim = GetComponent<Animator>();
        wait = new WaitForFixedUpdate(); // 하나의 물리 프레임
        if (target == null)
            target = Manager.Instance.player.GetComponent<Rigidbody2D>();

        rb.gravityScale = 0f;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.freezeRotation = true;
    }
    public void Init()
    {
        anim.runtimeAnimatorController = enemyData.animCon;
        speed = enemyData.speed;
        damage = enemyData.damage;
        health = enemyData.maxHealth;
        maxHealth = enemyData.maxHealth;
        detectRange = enemyData.detectRange;
        attackRange = enemyData.AttackRange;
        rb.bodyType = RigidbodyType2D.Dynamic;
        isAttacking = false;
        lastMoveDirection = Vector2.down;
    }

    void FixedUpdate()
    {
        if (isAttacking) {
            rb.linearVelocity = Vector2.zero;
            return;
        }
        float distance = Vector2.Distance(transform.position + new Vector3(0,-0.3f,0), target.position);
        if (distance <= attackRange)
        {
            isAttacking = true;
            moveDirection = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;

            attackCoroutine = StartCoroutine(Attack());
        }
        else if (distance <= detectRange)
        {
            moveDirection = (target.position - rb.position).normalized;
            lastMoveDirection = moveDirection;
            Vector2 nextVec = moveDirection * speed * Time.fixedDeltaTime;
            rb.MovePosition(rb.position + nextVec);
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            moveDirection = Vector2.zero;
        }
        UpdateAnimation();
    }
    private void UpdateAnimation()
    {
        anim.SetFloat("MoveX", moveDirection.x);
        anim.SetFloat("MoveY", moveDirection.y);
        anim.SetFloat("LastMoveX", lastMoveDirection.x);
        anim.SetFloat("LastMoveY", lastMoveDirection.y);
        anim.SetBool("IsMoving", moveDirection != Vector2.zero);
    }
    void OnTriggerEnter2D(Collider2D collision) // 공격 받을때
    {
        if (!collision.CompareTag("PlayerAttack") && !collision.CompareTag("Knife"))
            return;

        GetDamage(collision);

        if (health > 0)
        {
            // Hit Animation
        }
        else
        {
            Dead();
        }
    }
    private void GetDamage(Collider2D collision)
    {
        getDamage = collision.CompareTag("PlayerAttack") ? Manager.Instance.knifeDamage : Manager.Instance.knifeThrowDamage;
        // bool isCrit = Random.Range(1,101) <= Manager.Instance.criticalChance; // 이건 크리 확률이 정수일때만 정상 작동!
        bool isCrit = Random.value <= Manager.Instance.criticalChance / 100f; // 소수여도 작동하게 만들려면 이렇게 해야 함!
        float criticalMultiplier = isCrit ? Manager.Instance.criticalMultiplier : 1;
        health -= getDamage * criticalMultiplier;

        Transform damagePopup = Manager.Instance.pool.Get(1).transform;
        Debug.Log("데미지 입음!");
        damagePopup.GetComponent<DamagePopup>().Setup(getDamage * criticalMultiplier, isCrit, transform);
    }
    private void Dead()
    {
        // dead animation (아마 희미해지는(ship of fools처럼)걸로 할듯?)
        Knife[] attachedKnives = GetComponentsInChildren<Knife>();
        foreach (var knife in attachedKnives)
        {
            knife.transform.SetParent(null, true); // 월드 위치 유지하며 분리
            knife.GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic; // 다시 정상 물리 상태로
        }
        DamagePopup[] damagePopups = GetComponentsInChildren<DamagePopup>();
        foreach (var damagePopup in damagePopups)
        {
            damagePopup.transform.SetParent(null, true);
        }
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
        }
        if (enemyAttackArea != null)
        {
            enemyAttackArea.Stop();
        }
        gameObject.SetActive(false);
    }
    private IEnumerator Attack()
    {
        enemyAttackArea = Manager.Instance.pool.Get(2).GetComponent<EnemyAttackArea>();
        attackDir = (target.position - rb.position).normalized;
        float dirX = attackDir.x < 0 ? -1 : 1;
        float dirY = attackDir.y < 0 ? -1 : 1;
        if (Mathf.Abs(attackDir.x) < Mathf.Abs(attackDir.y)) {
            attackOffset = new Vector3(0,dirY-1,0);
            dirX=0;
        } 
        else {
            attackOffset = new Vector3(dirX,-1,0);
            dirY=0;
        }

        lastMoveDirection = new Vector2(dirX,dirY);
        UpdateAnimation();
        enemyAttackArea.Setup(transform.position + attackOffset,1+Mathf.Abs(dirX),1+Mathf.Abs(dirY),1);
        yield return new WaitForSeconds(1f);
        if (attackOffset.x == 0)
            hit = Physics2D.OverlapBox(transform.position + attackOffset, new Vector2(1,2), 0f, player);
        else
            hit = Physics2D.OverlapBox(transform.position + attackOffset, new Vector2(2,1), 0f, player);
        if (hit != null)
        {
            Manager.Instance.health -= damage * (1 - Manager.Instance.defence / 100f);
            Debug.Log($"플레이어 {damage * (1 - Manager.Instance.defence / 100f)}피해 입음");
        }
        hit = null;
        yield return new WaitForSeconds(2f);
        rb.bodyType = RigidbodyType2D.Dynamic;
        isAttacking = false;
    }
}
