using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[Serializable]
public struct SavedStoreRelocation
{
    public bool cookingTool;
    public int index;
}

internal sealed class StoreExpansionBlueprint
{
    internal int Stage;
    internal int CurrentTables;
    internal int NextTables;
    internal BoundsInt Bounds;
    internal readonly HashSet<Vector3Int> CurrentFloor = new HashSet<Vector3Int>();
    internal readonly HashSet<Vector3Int> NextFloor = new HashSet<Vector3Int>();
    internal readonly HashSet<Vector3Int> Entrances = new HashSet<Vector3Int>();
    internal readonly List<string> Tools = new List<string>();
}

public partial class StoreExpansionManager
{
    private sealed class ExpansionDesign
    {
        internal readonly List<FurnitureTransfer> Furniture = new List<FurnitureTransfer>();
        internal readonly List<TileTransfer> Tiles = new List<TileTransfer>();
    }

    private struct FurnitureTransfer
    {
        internal bool CookingTool;
        internal int Index;
        internal Vector3 Anchor;
        internal (Item Item, DishGrade Grade, int Adjustment)[] Dishes;
    }

    private struct TileTransfer
    {
        internal Vector3 Position;
        internal SavedStoreTile Tile;
    }

    private readonly List<SavedStoreRelocation> relocations = new List<SavedStoreRelocation>();
    private int skippedExpansionTiles;

    internal bool NeedsRelocation(bool tool, int index) => relocations.Exists(x => x.cookingTool == tool && x.index == index);
    internal void ClearRelocation(bool tool, int index) => relocations.RemoveAll(x => x.cookingTool == tool && x.index == index);
    internal List<SavedStoreRelocation> CaptureRelocations() => new List<SavedStoreRelocation>(relocations);
    internal int SkippedExpansionTiles => skippedExpansionTiles;
    internal int RelocationCount => relocations.Count;

    internal void RestoreRelocations(List<SavedStoreRelocation> saved, int skippedTiles)
    {
        relocations.Clear();
        if (saved != null) relocations.AddRange(saved);
        skippedExpansionTiles = skippedTiles;
    }

    internal bool CanRestoreRelocations(List<SavedStoreRelocation> saved, int tables, int tools, int skippedTiles)
    {
        if (skippedTiles < 0) return false;
        if (saved == null) return true;
        var keys = new HashSet<(bool, int)>();
        foreach (var item in saved)
            if (item.index < 0 || item.index >= (item.cookingTool ? tools : tables) ||
                !keys.Add((item.cookingTool, item.index))) return false;
        return true;
    }

    private ExpansionDesign CaptureExpansionDesign()
    {
        if (PlacementMode == null || activeLayout == null) return null;
        var design = new ExpansionDesign();
        for (int i = 0; i < purchasedTableCount; i++)
        {
            var root = activeLayout.GetTableRoot(i);
            var seats = root != null ? root.GetComponentsInChildren<TableSlot>() : Array.Empty<TableSlot>();
            if (seats.Length == 0) continue;
            var dishes = Array.ConvertAll(seats, seat => (seat.CurrentItem, seat.CurrentDishGrade, seat.CurrentPriceAdjustment));
            design.Furniture.Add(new FurnitureTransfer { Index = i, Anchor = seats[0].transform.position, Dishes = dishes });
        }
        for (int i = 0; i < CookingToolCount; i++)
        {
            if (!IsCookingToolPurchased(i)) continue;
            var root = GetCookingTool(i)?.ToolRoot;
            if (root == null || !TablePlacementMode.TryGetStation(root.transform, out var station, out _, out _)) continue;
            design.Furniture.Add(new FurnitureTransfer { CookingTool = true, Index = i, Anchor = station.transform.position });
        }
        var floor = activeLayout.PlacementFloor;
        if (floor != null)
            foreach (var tile in storeTileEdits)
                if (tile.stage == currentStage)
                    design.Tiles.Add(new TileTransfer { Tile = tile, Position = floor.GetCellCenterWorld(tile.cell) });
        return design;
    }

    private void ApplyExpansionDesign(ExpansionDesign design)
    {
        relocations.Clear();
        skippedExpansionTiles = 0;
        if (design == null || PlacementMode == null || activeLayout == null) return;

        foreach (var entry in design.Furniture)
        {
            var root = entry.CookingTool ? GetCookingTool(entry.Index)?.ToolRoot?.transform : activeLayout.GetTableRoot(entry.Index);
            if (root == null) continue;
            var table = entry.CookingTool ? null : root.GetComponentInChildren<TableSlot>();
            Collider2D interaction;
            if (entry.CookingTool)
            {
                if (!TablePlacementMode.TryGetStation(root, out _, out _, out interaction)) continue;
            }
            else interaction = table != null ? table.GetComponent<Collider2D>() : null;
            if (interaction == null) continue;

            var delta = entry.Anchor - interaction.transform.position;
            delta.z = 0;
            if (delta.sqrMagnitude > 0.0001f)
            {
                if (PlacementMode.TryMoveForExpansion(root, interaction, table, delta))
                {
                    if (entry.CookingTool) RecordCookingToolPlacement(entry.Index, root.localPosition);
                    else RecordTablePlacement(entry.Index, root.localPosition);
                }
                else relocations.Add(new SavedStoreRelocation { cookingTool = entry.CookingTool, index = entry.Index });
            }
            if (entry.Dishes == null) continue;
            var seats = root.GetComponentsInChildren<TableSlot>();
            for (int i = 0; i < seats.Length && i < entry.Dishes.Length; i++)
            {
                var dish = entry.Dishes[i];
                if (dish.Item != null) seats[i].RestoreItem(dish.Item, dish.Grade, dish.Adjustment);
            }
        }

        var floor = activeLayout.PlacementFloor;
        if (floor == null) return;
        // Place openings and finishes before walls so the route check sees their final passages.
        for (int pass = 0; pass < 2; pass++)
            foreach (var entry in design.Tiles)
            {
                var tile = entry.Tile;
                if ((tile.partition == StorePartition.Wall) != (pass == 1)) continue;
                tile.stage = currentStage;
                tile.cell = floor.WorldToCell(entry.Position);
                if (PlacementMode.TryApplyInteriorTile(tile, true, out _)) continue;
                skippedExpansionTiles++;
                if (tile.partition == StorePartition.None) continue;
                tile.partition = StorePartition.None;
                tile.partitionMaterial = null;
                PlacementMode.TryApplyInteriorTile(tile, true, out _);
            }
    }

    internal StoreExpansionBlueprint BuildExpansionPreview()
    {
        if (IsMaxStage || activeLayout == null) return null;
        var next = GetDesignStage(currentStage + 1);
        var floor = next != null ? next.PlacementFloor : null;
        if (floor == null) return null;

        var blueprint = new StoreExpansionBlueprint { Stage = currentStage + 1, CurrentTables = CurrentTableCapacity,
            NextTables = next.TableCapacity, Bounds = floor.cellBounds };
        AddPreviewFloor(activeLayout, blueprint.CurrentFloor);
        AddPreviewFloor(next, blueprint.NextFloor);
        foreach (var cell in blueprint.NextFloor)
            if (cell.y == blueprint.Bounds.yMin) blueprint.Entrances.Add(cell);
        for (int i = 0; i < CookingToolCount; i++)
        {
            var tool = GetCookingTool(i);
            if (tool != null && tool.RequiredStage > currentStage && tool.RequiredStage <= blueprint.Stage)
                blueprint.Tools.Add(GetCookingToolRankLock(i) is string rank
                    ? $"{tool.DisplayName} ({rank} 랭크 필요)" : tool.DisplayName);
        }
        return blueprint;
    }

    private static void AddPreviewFloor(StoreStageLayout layout, HashSet<Vector3Int> cells)
    {
        var floor = layout.PlacementFloor;
        if (floor == null) return;
        var collision = layout.CollisionTilemap;
        foreach (var cell in floor.cellBounds.allPositionsWithin)
            if (floor.HasTile(cell) && (collision == null || !collision.HasTile(cell))) cells.Add(cell);
    }

    internal List<CookingRecipe> GetExpansionRecipes()
    {
        var result = new List<CookingRecipe>();
        var contract = NextContract;
        var book = RecipeBookManager.Instance;
        if (contract == null || book == null || book.Database == null || !CanDeliverDish) return result;
        foreach (var recipe in book.Database.Recipes)
        {
            if (recipe == null || !book.IsUnlocked(recipe) ||
                !expansionContracts.Accepts(contract, recipe.ResultItem, DishGrade.Best)) continue;
            if (contract.deliveryKind == ExpansionDeliveryKind.DifferentMonsterDishes &&
                deliveredDishes.Exists(x => x.itemId == recipe.ResultItem.itemId)) continue;
            result.Add(recipe);
        }
        return result;
    }
}
