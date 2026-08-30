using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class CLickTeleport : MonoBehaviour, IInteractable
{
    [SerializeField] private Transform player;
    [SerializeField] private Transform targetPoint;
    [SerializeField] private Vector2 offset;

    public void Interact()
    {
        if (!IsPlayerCloseEnough())
        {
            return;
        }

        if (Manager.Instance != null && Manager.Instance.isInteracting)
        {
            return;
        }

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

        player.position = (Vector2)targetPoint.position + offset;
    }
    private bool IsPlayerCloseEnough()
    {
        float interactDistance = Manager.Instance != null ? Manager.Instance.interactDistance : 2f;
        return Vector2.Distance(transform.position, player.transform.position) <= interactDistance;
    }

    private void Reset()
    {
        Collider2D doorCollider = GetComponent<Collider2D>();
        doorCollider.isTrigger = true;
    }
}
