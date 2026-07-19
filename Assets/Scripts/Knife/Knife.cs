using UnityEngine;

public class Knife : MonoBehaviour
{
    [SerializeField] private float arrowSpeed = 20f;    // 화살 속도

    //public float damage;
    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }
    public void Init(Vector2 direction)
    {
        // this.damage = damage;
        transform.name = "Knife";
        rb.linearVelocity = direction * arrowSpeed;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        { 
            KnifeCollect();
            return;
        }

        rb.linearVelocity = Vector2.zero;
        Manager.Instance.isKnifeStuck = true;
        gameObject.layer = LayerMask.NameToLayer("Default"); // 칼과 플레이어와 겹칠 수 있게 해줌
    }
    public void KnifeCollect()
    {
        gameObject.SetActive(false);
        Manager.Instance.isKnifeStuck = false;
        Manager.Instance.knifeNum++;

        gameObject.layer = LayerMask.NameToLayer("Knife"); // 칼과 플레이어와 겹칠 수 없게 해줌
        return;
    }
}
