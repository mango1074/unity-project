using UnityEngine;

public class Knife : MonoBehaviour
{
    [SerializeField] private float knifeSpeed = 20f;    // 화살 속도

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
        rb.linearVelocity = direction * knifeSpeed;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player")||collision.CompareTag("Knife"))
            return;
        else if (collision.CompareTag("PlayerInteraction"))
        { 
            KnifeCollect();
            return;
        }

        rb.linearVelocity = Vector2.zero;
        if (Manager.Instance.knifeStuck != null)
            Manager.Instance.knifeStuck.GetComponent<Knife>().KnifeCollect();
        Manager.Instance.isKnifeStuck = true;
        Manager.Instance.knifeStuck = gameObject;
        gameObject.layer = LayerMask.NameToLayer("Default"); // 칼과 플레이어와 겹칠 수 있게 해줌
        Manager.Instance.player.GetComponent<PlayerController>().StuckTimerReset();
    }
    public void KnifeCollect()
    {
        gameObject.SetActive(false);
        Manager.Instance.knifeStuck = null;
        Manager.Instance.isKnifeStuck = false;
        Manager.Instance.knifeNum++;
        Debug.Log("KnifeCollect!");

        gameObject.layer = LayerMask.NameToLayer("Knife"); // 칼과 플레이어와 겹칠 수 없게 해줌
        return;
    }
}
