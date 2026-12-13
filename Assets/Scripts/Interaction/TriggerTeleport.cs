using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class TriggerTeleport : MonoBehaviour
{
    [SerializeField] private Transform targetPoint;
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private Vector2 offset;
    private static TriggerTeleport storeExit;

    internal static Vector2? StoreExitEntrance => storeExit != null ? (Vector2)storeExit.transform.position : null;

    private void Awake()
    {
        if (CompareTag("Door")) storeExit = this;
    }

    private void Start() => CLickTeleport.ShowPrompt(transform, targetPoint, "걸어서 이동");

    private void OnDestroy()
    {
        if (storeExit == this) storeExit = null;
    }

    private void OnTriggerEnter2D(Collider2D other) => TryTravel(other);

    private void OnTriggerStay2D(Collider2D other)
    {
        // 가게 출구 안에서 이동 제한이 풀리면 밖으로 나갔다 들어올 필요 없이 이동한다.
        if (this == storeExit) TryTravel(other);
    }

    private void TryTravel(Collider2D other)
    {
        if (!isActiveAndEnabled || other.isTrigger) return;
        var body = other.attachedRigidbody;
        var traveler = body != null ? body.transform : other.transform;
        bool exitingStore = this == storeExit;
        if (!traveler.CompareTag(playerTag) || !CLickTeleport.CanTravel(allowKnifePull: exitingStore)) return;

        if (targetPoint == null)
        {
            Debug.LogWarning("TriggerTeleport에 Target Point가 설정되지 않았습니다.", this);
            return;
        }

        // 실내에 박힌 칼이 바깥으로 나온 플레이어를 다시 끌어당기지 않도록 회수한다.
        var manager = Manager.Instance;
        if (exitingStore && manager != null && manager.isKnifeStuck && manager.knifeStuck != null)
            manager.knifeStuck.GetComponent<Knife>()?.KnifeCollect();

        CLickTeleport.MoveTraveler(traveler, (Vector2)targetPoint.position + offset);
    }

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;
}
