using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class TriggerTeleport : MonoBehaviour
{
    [SerializeField] private Transform targetPoint;
    [SerializeField] private string playerTag = "Player";

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag(playerTag))
        {
            return;
        }

        if (targetPoint == null)
        {
            Debug.LogWarning("TriggerTeleport에 Target Point가 설정되지 않았습니다.");
            return;
        }

        Rigidbody2D playerRb = other.attachedRigidbody;

        if (playerRb != null)
        {
            playerRb.position = (Vector2)targetPoint.position;
            return;
        }

        other.transform.position = targetPoint.position;
    }

    private void Reset()
    {
        Collider2D triggerCollider = GetComponent<Collider2D>();
        triggerCollider.isTrigger = true;
    }
}
