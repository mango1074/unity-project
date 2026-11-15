using UnityEngine;

internal sealed class TableAreaMarker
{
    private const float LineWidth = 0.07f;
    private static Sprite pixel;
    private readonly Transform root;
    private readonly SpriteRenderer[] edges = new SpriteRenderer[4];
    private readonly SpriteRenderer seat;

    internal TableAreaMarker(Transform owner, string name, bool showSeat = false)
    {
        root = new GameObject(name).transform;
        root.SetParent(owner, false);
        for (int i = 0; i < edges.Length; i++) edges[i] = CreatePart("Edge" + i);
        if (showSeat) seat = CreatePart("Seat");
        Hide();
    }

    internal void Show(Bounds bounds, Color color, Vector2? seatPosition = null)
    {
        root.gameObject.SetActive(true);
        Place(edges[0], new Vector2(bounds.center.x, bounds.min.y), bounds.size.x, LineWidth, color);
        Place(edges[1], new Vector2(bounds.center.x, bounds.max.y), bounds.size.x, LineWidth, color);
        Place(edges[2], new Vector2(bounds.min.x, bounds.center.y), LineWidth, bounds.size.y, color);
        Place(edges[3], new Vector2(bounds.max.x, bounds.center.y), LineWidth, bounds.size.y, color);
        if (seat != null)
        {
            seat.enabled = seatPosition.HasValue;
            if (seatPosition.HasValue) Place(seat, seatPosition.Value, 0.25f, 0.25f, color);
        }
    }

    internal void Hide() => root.gameObject.SetActive(false);

    private SpriteRenderer CreatePart(string name)
    {
        if (pixel == null)
            pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
        var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.transform.SetParent(root, false);
        renderer.sprite = pixel;
        renderer.sortingOrder = 120;
        return renderer;
    }

    private static void Place(SpriteRenderer renderer, Vector2 position, float width, float height, Color color)
    {
        renderer.transform.position = new Vector3(position.x, position.y, renderer.transform.parent.position.z);
        var scale = renderer.transform.parent.lossyScale;
        renderer.transform.localScale = new Vector3(width / Mathf.Max(0.01f, Mathf.Abs(scale.x)),
            height / Mathf.Max(0.01f, Mathf.Abs(scale.y)), 1);
        renderer.color = color;
    }
}
