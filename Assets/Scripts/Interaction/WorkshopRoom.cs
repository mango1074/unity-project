using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorkshopRoom : MonoBehaviour
{
    [SerializeField] private Transform entrance;
    [SerializeField] private Transform exit;
    [SerializeField] private Transform outdoorArrival;
    [SerializeField] private Collider2D exteriorWall;
    [SerializeField] private Vector2 size = new Vector2(10f, 10f);
    [SerializeField] private Renderer counterRenderer;
    [SerializeField] private Collider2D counterFootprint;

    private int counterForegroundOrder;

    internal Transform Entrance => entrance;
    internal Transform Exit => exit;

    private void Awake()
    {
        if (counterRenderer != null) counterForegroundOrder = counterRenderer.sortingOrder;
    }

    private void LateUpdate()
    {
        if (counterRenderer == null || counterFootprint == null) return;

        int order = counterForegroundOrder;
        var player = Manager.Instance?.player;
        if (player != null && Contains(player.transform.position) &&
            player.TryGetComponent<PlayerController>(out var controller) &&
            controller.FootPosition.y < counterFootprint.bounds.min.y &&
            player.TryGetComponent<SpriteRenderer>(out var playerRenderer))
        {
            order = Mathf.Min(order, playerRenderer.sortingOrder - 1);
        }

        if (counterRenderer.sortingOrder != order) counterRenderer.sortingOrder = order;
    }

    internal static WorkshopRoom FindAt(Vector2 position)
    {
        foreach (var room in FindObjectsByType<WorkshopRoom>(FindObjectsSortMode.None))
            if (room.Contains(position)) return room;
        return null;
    }

    private bool Contains(Vector2 position)
    {
        Vector2 offset = transform.InverseTransformPoint(position);
        return Mathf.Abs(offset.x) <= size.x * .5f && Mathf.Abs(offset.y) <= size.y * .5f;
    }

    internal static Transform RecoveryForExterior(Collider2D collider)
    {
        foreach (var room in FindObjectsByType<WorkshopRoom>(FindObjectsSortMode.None))
            if (room.exteriorWall == collider) return room.outdoorArrival;
        return null;
    }
}
