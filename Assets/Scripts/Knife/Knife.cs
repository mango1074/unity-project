using UnityEngine;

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

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        lineRenderer = GetComponent<LineRenderer>();

        maxFlightTime = Manager.Instance.knifeDistance / knifeSpeed;
    }
    public void Init(Vector2 direction)
    {
        isStuck = false;
        isCollected = false;

        transform.name = "Knife";
        rb.linearVelocity = direction * knifeSpeed;
        flightTimer = 0f;
        lineRenderer.enabled = true;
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

        flightTimer += Time.fixedDeltaTime;
        if (flightTimer >= maxFlightTime)
        {
            // Debug.Log("사거리 초과, 자동 회수");
            KnifeCollect(); // 사거리를 넘으면 자동으로 회수 처리
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isCollected) return;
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

        // Debug.Log("벽에 부딪힘");
        isStuck = true; // 벽에 박혔으니 더 이상 사거리 체크 안 함
        rb.linearVelocity = Vector2.zero;
        if (Manager.Instance.knifeStuck != null && Manager.Instance.knifeStuck != gameObject){
            Manager.Instance.knifeStuck.GetComponent<Knife>().KnifeCollect();
            // Debug.Log("원래 있던 Knife 회수");
        }
        Manager.Instance.isKnifeStuck = true;
        Manager.Instance.knifeStuck = gameObject;
        if (collision.CompareTag("Enemy"))
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            transform.SetParent(collision.transform, true);
        }
        // Debug.Log("매니저에 오브젝트 넣음");
        gameObject.layer = LayerMask.NameToLayer("Default"); // 칼과 플레이어와 겹칠 수 있게 해줌
        Manager.Instance.player.GetComponent<PlayerController>().StuckTimerReset();
    }
    public void KnifeCollect()
    {
        if (isCollected) return;
        lineRenderer.enabled = false;
        gameObject.SetActive(false);
        isCollected = true;
        if (Manager.Instance.knifeStuck == gameObject)
        {
            Manager.Instance.knifeStuck = null;
            Manager.Instance.isKnifeStuck = false;
        }
        Manager.Instance.knifeNum = Mathf.Min(Manager.Instance.knifeNum + 1, Manager.Instance.MaxKnifeCount);
        // Debug.Log("KnifeCollect!");

        gameObject.layer = LayerMask.NameToLayer("Knife"); // 칼과 플레이어와 겹칠 수 없게 해줌
        return;
    }
}
