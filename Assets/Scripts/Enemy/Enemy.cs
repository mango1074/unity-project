using UnityEngine;

public class Enemy : MonoBehaviour
{
    [SerializeField] private float speed;
    [SerializeField] private float health;
    [SerializeField] private float maxHealth;
    [SerializeField] private float detectRange = 5f;
    [SerializeField] private Rigidbody2D target;

    private Vector2 moveDirection;
    private Vector2 lastMoveDirection = Vector2.down;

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

    void FixedUpdate()
    {
        float distance = Vector2.Distance(transform.position, target.position);
        if (distance <= detectRange)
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
    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("PlayerAttack"))
            return;

        health -= collision.GetComponentInParent<PlayerAttack>().damage;
        if (health > 0)
        {
            // Hit Animation
        }
        else
        {
            Dead();
        }
    }
    private void Dead()
    {
        gameObject.SetActive(false);
    }
}
