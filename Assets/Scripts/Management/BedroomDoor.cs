using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class BedroomDoor : MonoBehaviour
{
    [SerializeField] private SpriteRenderer panel;
    private BoxCollider2D passageBlocker;

    private void Awake() => passageBlocker = GetComponent<BoxCollider2D>();

    private void Update()
    {
        var player = Manager.Instance?.player;
        if (player == null) return;

        // Open before the player's body touches the door and keep it open until they clear the doorway.
        Vector3 offset = transform.InverseTransformPoint(player.transform.position);
        bool closed = Mathf.Abs(offset.x) > 1.15f || Mathf.Abs(offset.y - 0.26f) > 1.42f;
        if (passageBlocker.enabled == closed) return;

        passageBlocker.enabled = closed;
        panel.enabled = closed;
    }
}
