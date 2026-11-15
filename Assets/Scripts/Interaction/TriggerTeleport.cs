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

    private void OnTriggerEnter2D(Collider2D other)
    {
        var body = other.attachedRigidbody;
        var traveler = body != null ? body.transform : other.transform;
        if (other.isTrigger || !traveler.CompareTag(playerTag) || !CLickTeleport.CanTravel()) return;

        if (targetPoint == null)
        {
            Debug.LogWarning("TriggerTeleport에 Target Point가 설정되지 않았습니다.", this);
            return;
        }

        CLickTeleport.MoveTraveler(traveler, (Vector2)targetPoint.position + offset);
    }

    private void Reset() => GetComponent<Collider2D>().isTrigger = true;
}
