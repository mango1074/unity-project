using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

internal sealed class StorePlacementGrid : IDisposable
{
    private const int PixelsPerCell = 32;
    private const int Padding = 2;
    private static readonly Color32 CellLine = new Color32(255, 237, 201, 100);
    private static readonly Color32 CellShadow = new Color32(31, 21, 15, 106);
    private static readonly Color32 BorderLine = new Color32(255, 208, 109, 255);
    private static readonly Color32 BorderShadow = new Color32(53, 31, 20, 230);

    private readonly Texture2D texture;
    private readonly Sprite sprite;
    private readonly GameObject root;

    internal StorePlacementGrid(Transform owner, Tilemap floor, StoreExpansionManager store)
    {
        var bounds = floor.cellBounds;
        var cells = new HashSet<Vector3Int>();
        foreach (var cell in bounds.allPositionsWithin)
            if (store.CanEditInteriorCell(cell)) cells.Add(cell);
        if (cells.Count == 0) return;

        int width = bounds.size.x * PixelsPerCell + Padding * 2 + 1;
        int height = bounds.size.y * PixelsPerCell + Padding * 2 + 1;
        var pixels = new Color32[width * height];
        foreach (var cell in cells)
        {
            int x = (cell.x - bounds.xMin) * PixelsPerCell + Padding;
            int y = (cell.y - bounds.yMin) * PixelsPerCell + Padding;
            if (cells.Contains(cell + Vector3Int.right)) DrawEdge(x + PixelsPerCell, y, true, false);
            if (cells.Contains(cell + Vector3Int.up)) DrawEdge(x, y + PixelsPerCell, false, false);
        }
        foreach (var cell in cells)
        {
            int x = (cell.x - bounds.xMin) * PixelsPerCell + Padding;
            int y = (cell.y - bounds.yMin) * PixelsPerCell + Padding;
            if (!cells.Contains(cell + Vector3Int.left)) DrawEdge(x, y, true, true);
            if (!cells.Contains(cell + Vector3Int.right)) DrawEdge(x + PixelsPerCell, y, true, true);
            if (!cells.Contains(cell + Vector3Int.down)) DrawEdge(x, y, false, true);
            if (!cells.Contains(cell + Vector3Int.up)) DrawEdge(x, y + PixelsPerCell, false, true);
        }

        texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f),
            PixelsPerCell, 0, SpriteMeshType.FullRect);

        root = new GameObject("StorePlacementGrid", typeof(SpriteRenderer));
        var renderer = root.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 110;
        var map = root.transform;
        var bottomLeft = floor.CellToWorld(new Vector3Int(bounds.xMin, bounds.yMin, 0));
        var topRight = floor.CellToWorld(new Vector3Int(bounds.xMax, bounds.yMax, 0));
        map.position = (bottomLeft + topRight) * 0.5f;
        var span = topRight - bottomLeft;
        map.localScale = new Vector3(span.x / bounds.size.x, span.y / bounds.size.y, 1);
        map.SetParent(owner, true);

        void DrawEdge(int x, int y, bool vertical, bool border)
        {
            int pixel = y * width + x;
            int along = vertical ? width : 1;
            int across = vertical ? 1 : width;
            for (int i = 0; i <= PixelsPerCell; i++, pixel += along)
            {
                pixels[pixel + across] = border ? BorderShadow : CellShadow;
                pixels[pixel] = border ? BorderLine : CellLine;
                if (border) pixels[pixel - across] = BorderShadow;
            }
        }
    }

    internal static Bounds GetPlacementBounds(Tilemap floor, Vector3Int cell, Vector2 footprintSize)
    {
        var step = floor.CellToWorld(cell + new Vector3Int(1, 1, 0)) - floor.CellToWorld(cell);
        int columns = Mathf.Max(1, Mathf.CeilToInt(footprintSize.x / Mathf.Abs(step.x) - 0.001f));
        int rows = Mathf.Max(1, Mathf.CeilToInt(footprintSize.y / Mathf.Abs(step.y) - 0.001f));

        // For even-sized furniture, the pointer picks the lower or left middle cell.
        var first = cell - new Vector3Int((columns - 1) / 2, (rows - 1) / 2, 0);
        var min = floor.CellToWorld(first);
        var max = floor.CellToWorld(first + new Vector3Int(columns, rows, 0));
        return new Bounds((min + max) * 0.5f, max - min);
    }

    public void Dispose()
    {
        if (root == null) return;
        root.SetActive(false);
        UnityEngine.Object.Destroy(root);
        UnityEngine.Object.Destroy(sprite);
        UnityEngine.Object.Destroy(texture);
    }
}
