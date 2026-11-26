using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum StorePartition { None, Wall, Door }

[Serializable]
public struct SavedStoreTile
{
    public int stage;
    public Vector3Int cell;
    public bool kitchenFloor;
    public bool hallFloor;
    public string floorMaterial;
    public string partitionMaterial;
    public StorePartition partition;
}

[Serializable]
public struct SavedCookingToolPlacement
{
    public int stage;
    public int index;
    public Vector3 localPosition;
}

public partial class StoreExpansionManager
{
    private readonly List<SavedStoreTile> storeTileEdits = new List<SavedStoreTile>();
    private readonly List<SavedCookingToolPlacement> toolPlacements = new List<SavedCookingToolPlacement>();
    private Vector3[] toolDefaultPositions;
    private StoreInteriorTiles interiorTiles;

    private void CaptureCookingToolDefaults()
    {
        toolDefaultPositions = new Vector3[CookingToolCount];
        for (int i = 0; i < CookingToolCount; i++)
        {
            var root = GetCookingTool(i)?.ToolRoot;
            if (root != null) toolDefaultPositions[i] = root.transform.localPosition;
        }
    }

    internal void RecordCookingToolPlacement(int index, Vector3 position)
    {
        int existing = toolPlacements.FindIndex(x => x.stage == currentStage && x.index == index);
        var placement = new SavedCookingToolPlacement { stage = currentStage, index = index, localPosition = position };
        if (existing >= 0) toolPlacements[existing] = placement;
        else toolPlacements.Add(placement);
    }

    internal bool CanEditInteriorCell(Vector3Int cell) =>
        Bedroom?.ReservesCell(cell) != true && IsEditableCell(activeLayout, cell);

    private static bool IsEditableCell(StoreStageLayout layout, Vector3Int cell)
    {
        var floor = layout != null ? layout.PlacementFloor : null;
        if (floor == null || cell.z != 0 || !floor.HasTile(cell)) return false;
        var collision = layout.CollisionTilemap;
        return collision == null || !collision.HasTile(collision.WorldToCell(floor.GetCellCenterWorld(cell)));
    }

    internal SavedStoreTile GetInteriorCell(Vector3Int cell)
    {
        int index = storeTileEdits.FindIndex(x => x.stage == currentStage && x.cell == cell);
        return index >= 0 ? storeTileEdits[index] : new SavedStoreTile { stage = currentStage, cell = cell };
    }

    internal void DrawInteriorCell(SavedStoreTile tile)
    {
        if (interiorTiles == null || interiorTiles.Layout != activeLayout)
            interiorTiles = new StoreInteriorTiles(activeLayout);
        interiorTiles.Draw(tile);
    }

    internal void RecordInteriorCell(SavedStoreTile tile)
    {
        int index = storeTileEdits.FindIndex(x => x.stage == currentStage && x.cell == tile.cell);
        if (!tile.kitchenFloor && !tile.hallFloor && string.IsNullOrEmpty(tile.floorMaterial) &&
            tile.partition == StorePartition.None)
        {
            if (index >= 0) storeTileEdits.RemoveAt(index);
        }
        else if (index >= 0) storeTileEdits[index] = tile;
        else storeTileEdits.Add(tile);
    }

    internal Dictionary<StoreDesignMaterials.Entry, int> GetInteriorMaterialCounts(StoreMaterialCategory category)
    {
        var counts = new Dictionary<StoreDesignMaterials.Entry, int>();
        foreach (var tile in storeTileEdits)
        {
            if (tile.stage != currentStage) continue;
            var material = StoreDesignMaterials.Resolve(tile, category);
            if (material?.Sprite == null) continue;
            counts.TryGetValue(material, out int count);
            counts[material] = count + 1;
        }
        return counts;
    }

    internal List<SavedStoreTile> CaptureInteriorTiles() => new List<SavedStoreTile>(storeTileEdits);

    internal List<SavedCookingToolPlacement> CaptureCookingToolPlacements() =>
        new List<SavedCookingToolPlacement>(toolPlacements);

    internal bool CanRestoreStoreDesign(List<SavedStoreTile> tiles, List<SavedCookingToolPlacement> tools)
    {
        var cells = new HashSet<(int, Vector3Int)>();
        if (tiles != null)
        {
            foreach (var tile in tiles)
            {
                var stage = GetDesignStage(tile.stage);
                var floor = stage != null ? stage.PlacementFloor : null;
                if (floor == null || tile.cell.z != 0 || !floor.HasTile(tile.cell) || !cells.Add((tile.stage, tile.cell)) ||
                    (tile.kitchenFloor && tile.hallFloor) || (tile.floorMaterial?.Length ?? 0) > 80 ||
                    (tile.partitionMaterial?.Length ?? 0) > 80 ||
                    tile.partition < StorePartition.None || tile.partition > StorePartition.Door)
                    return false;
            }
        }

        var indexes = new HashSet<(int, int)>();
        if (tools != null)
        {
            foreach (var tool in tools)
            {
                var stage = GetDesignStage(tool.stage);
                var root = GetCookingTool(tool.index)?.ToolRoot;
                var position = tool.localPosition;
                if (stage == null || root == null || !indexes.Add((tool.stage, tool.index)) ||
                    !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z))
                    return false;
            }
        }
        return true;
    }

    private StoreStageLayout GetDesignStage(int stage)
    {
        if (activeLayout != null && activeLayout.StageNumber == stage) return activeLayout;
        if (initialStageLayout != null && initialStageLayout.StageNumber == stage) return initialStageLayout;
        return stagePrefabs != null && stage >= 1 && stage <= stagePrefabs.Length ? stagePrefabs[stage - 1] : null;
    }

    internal void RestoreStoreDesign(List<SavedStoreTile> tiles, List<SavedCookingToolPlacement> tools)
    {
        storeTileEdits.Clear();
        if (tiles != null) storeTileEdits.AddRange(tiles);
        toolPlacements.Clear();
        if (tools != null) toolPlacements.AddRange(tools);
        ApplyStoreDesign();
    }

    private void ApplyStoreDesign()
    {
        if (!TavernUiTheme.Active || activeLayout == null) return;
        if (toolDefaultPositions != null)
        {
            for (int i = 0; i < toolDefaultPositions.Length; i++)
            {
                var root = GetCookingTool(i)?.ToolRoot;
                if (root != null) root.transform.localPosition = toolDefaultPositions[i];
            }
        }

        foreach (var placement in toolPlacements)
        {
            if (placement.stage != currentStage) continue;
            var root = GetCookingTool(placement.index)?.ToolRoot;
            if (root != null) root.transform.localPosition = placement.localPosition;
        }

        if (interiorTiles != null && interiorTiles.Layout == activeLayout) interiorTiles.Clear();
        foreach (var tile in storeTileEdits)
            if (tile.stage == currentStage && CanEditInteriorCell(tile.cell)) DrawInteriorCell(tile);
        Physics2D.SyncTransforms();
    }
}

internal sealed class StoreInteriorTiles
{
    private static readonly Dictionary<StoreDesignMaterials.Entry, Tile> MaterialTiles =
        new Dictionary<StoreDesignMaterials.Entry, Tile>();
    private static readonly Vector3Int[] PartitionNeighbors =
        { Vector3Int.zero, Vector3Int.left, Vector3Int.right, Vector3Int.up, Vector3Int.down };
    private static readonly Matrix4x4 VerticalPartition = Matrix4x4.Rotate(Quaternion.Euler(0, 0, 90));
    private readonly Tilemap floorLayer, wallLayer, doorLayer;
    private readonly TilemapCollider2D wallCollider;
    internal StoreStageLayout Layout { get; }

    internal StoreInteriorTiles(StoreStageLayout layout)
    {
        Layout = layout;
        var floor = layout.PlacementFloor;
        var sourceRenderer = floor.GetComponent<TilemapRenderer>();
        int sortingLayer = sourceRenderer != null ? sourceRenderer.sortingLayerID : 0;
        int order = sourceRenderer != null ? sourceRenderer.sortingOrder : 0;
        floorLayer = CreateLayer(floor, "Edited Floors", sortingLayer, order + 1);
        doorLayer = CreateLayer(floor, "Edited Doorways", sortingLayer, order + 2);
        wallLayer = CreateLayer(floor, "Edited Interior Walls", sortingLayer, order + 5);
        if (layout.CollisionTilemap != null) wallLayer.gameObject.layer = layout.CollisionTilemap.gameObject.layer;
        wallCollider = wallLayer.gameObject.AddComponent<TilemapCollider2D>();
    }

    internal void Draw(SavedStoreTile tile)
    {
        var floor = GetTile(StoreDesignMaterials.Resolve(tile, StoreMaterialCategory.Floor));
        var wall = GetTile(StoreDesignMaterials.Resolve(tile, StoreMaterialCategory.Wall));
        var door = GetTile(StoreDesignMaterials.Resolve(tile, StoreMaterialCategory.Door));
        floorLayer.SetTile(tile.cell, floor);
        bool changed = doorLayer.GetTile(tile.cell) != door || wallLayer.GetTile(tile.cell) != wall;
        if (!changed) return;

        doorLayer.SetTile(tile.cell, door);
        wallLayer.SetTile(tile.cell, wall);
        foreach (var offset in PartitionNeighbors) UpdateDoorOrientation(tile.cell + offset);
        wallCollider.ProcessTilemapChanges();
    }

    private void UpdateDoorOrientation(Vector3Int cell)
    {
        if (!doorLayer.HasTile(cell)) return;
        bool vertical = IsPartition(cell + Vector3Int.up) || IsPartition(cell + Vector3Int.down);
        bool horizontal = IsPartition(cell + Vector3Int.left) || IsPartition(cell + Vector3Int.right);
        doorLayer.SetTransformMatrix(cell, vertical && !horizontal ? VerticalPartition : Matrix4x4.identity);
    }

    private bool IsPartition(Vector3Int cell) => wallLayer.HasTile(cell) || doorLayer.HasTile(cell);

    internal void Clear()
    {
        floorLayer.ClearAllTiles();
        doorLayer.ClearAllTiles();
        wallLayer.ClearAllTiles();
        wallCollider.ProcessTilemapChanges();
    }

    private static Tile GetTile(StoreDesignMaterials.Entry entry)
    {
        if (entry == null || entry.Sprite == null) return null;
        if (MaterialTiles.TryGetValue(entry, out var tile) && tile != null) return tile;
        tile = ScriptableObject.CreateInstance<Tile>();
        tile.sprite = entry.Sprite;
        tile.colliderType = entry.Category == StoreMaterialCategory.Wall ? Tile.ColliderType.Grid : Tile.ColliderType.None;
        tile.flags = TileFlags.None;
        MaterialTiles[entry] = tile;
        return tile;
    }

    private static Tilemap CreateLayer(Tilemap floor, string name, int sortingLayer, int order)
    {
        var layer = new GameObject(name, typeof(Tilemap), typeof(TilemapRenderer));
        layer.transform.SetParent(floor.transform.parent, false);
        layer.transform.localPosition = floor.transform.localPosition;
        layer.transform.localRotation = floor.transform.localRotation;
        layer.transform.localScale = floor.transform.localScale;
        var map = layer.GetComponent<Tilemap>();
        map.tileAnchor = floor.tileAnchor;
        map.orientation = floor.orientation;
        var renderer = layer.GetComponent<TilemapRenderer>();
        renderer.sortingLayerID = sortingLayer;
        renderer.sortingOrder = order;
        return map;
    }
}
