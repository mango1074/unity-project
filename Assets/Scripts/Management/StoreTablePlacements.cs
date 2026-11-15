using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct SavedTablePlacement
{
    public int stage;
    public int index;
    public Vector3 localPosition;
}

public partial class StoreExpansionManager
{
    private readonly List<SavedTablePlacement> tablePlacements = new List<SavedTablePlacement>();
    internal TablePlacementMode PlacementMode { get; private set; }

    internal void RecordTablePlacement(int index, Vector3 localPosition)
    {
        int existing = tablePlacements.FindIndex(x => x.stage == currentStage && x.index == index);
        var placement = new SavedTablePlacement { stage = currentStage, index = index, localPosition = localPosition };
        if (existing >= 0) tablePlacements[existing] = placement;
        else tablePlacements.Add(placement);
    }

    internal List<SavedTablePlacement> CaptureTablePlacements() => new List<SavedTablePlacement>(tablePlacements);

    internal bool CanRestoreTablePlacements(List<SavedTablePlacement> placements)
    {
        if (placements == null) return true;
        var keys = new HashSet<(int, int)>();
        foreach (var placement in placements)
        {
            if (stagePrefabs == null || placement.stage < 1 || placement.stage > stagePrefabs.Length) return false;
            var layout = stagePrefabs[placement.stage - 1];
            if (layout == null || placement.index < 0 || placement.index >= layout.TableCapacity ||
                !keys.Add((placement.stage, placement.index))) return false;
            var root = layout.GetTableRoot(placement.index);
            Vector3 position = placement.localPosition;
            if (root == null || !float.IsFinite(position.x) || !float.IsFinite(position.y) || !float.IsFinite(position.z) ||
                Vector3.SqrMagnitude(position - root.localPosition) > 4096f) return false;
        }
        return true;
    }

    internal void RestoreTablePlacements(List<SavedTablePlacement> placements)
    {
        tablePlacements.Clear();
        if (placements != null) tablePlacements.AddRange(placements);
        ApplyTablePlacements();
    }

    private void ApplyTablePlacements()
    {
        if (activeLayout == null) return;
        foreach (var placement in tablePlacements)
        {
            if (placement.stage != currentStage) continue;
            var root = activeLayout.GetTableRoot(placement.index);
            if (root != null) root.localPosition = placement.localPosition;
        }
        Physics2D.SyncTransforms();
    }
}
