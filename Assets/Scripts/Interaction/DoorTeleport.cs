using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class DoorTeleport : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform targetPoint;
    [SerializeField] private Vector2 offset;

    public void Interact()
    {
        if (player == null || targetPoint == null)
        {
            return;
        }

        Rigidbody2D playerRb = player.GetComponent<Rigidbody2D>();

        if (playerRb != null)
        {
            playerRb.position = (Vector2)targetPoint.position + offset;
            return;
        }

        player.position = targetPoint.position;
    }

    private void Reset()
    {
        Collider2D doorCollider = GetComponent<Collider2D>();
        doorCollider.isTrigger = true;
    }
}
