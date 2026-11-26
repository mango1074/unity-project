using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

internal sealed partial class TablePlacementMode
{
    private readonly List<Vector2> staffStands = new List<Vector2>(StoreStaff.MaximumEmployees);
    private Tilemap lastStaffFloor;
    private Vector2? staffCounterPosition;
    private bool staffPlacementDirty = true;

    internal TableSlot SyncStaffCounter(bool requested)
    {
        if (!requested && ServingCounter == null) return null;
        UpdateStaffPlacement();
        if (requested && ServingCounter == null) CreateServingCounter(forStaff: true);
        if (ServingCounter != null)
        {
            if (staffCounterPosition.HasValue) ServingCounter.transform.position = staffCounterPosition.Value;
            bool show = requested && staffCounterPosition.HasValue;
            if (ServingCounter.gameObject.activeSelf != show) ServingCounter.gameObject.SetActive(show);
        }
        return ServingCounter;
    }

    internal bool TryGetStaffStand(int employee, out Vector2 point)
    {
        UpdateStaffPlacement();
        if (staffStands.Count == 0) { point = default; return false; }
        point = staffStands[employee % staffStands.Count];
        return true;
    }

    private void UpdateStaffPlacement()
    {
        var expansion = store != null ? store : GetComponent<StoreExpansionManager>();
        var floor = expansion?.ActiveLayout?.PlacementFloor;
        if (!staffPlacementDirty && lastStaffFloor == floor) return;
        staffPlacementDirty = false;
        lastStaffFloor = floor;
        staffStands.Clear();
        staffCounterPosition = null;
        if (floor == null || !floor.gameObject.activeInHierarchy) return;

        var seats = expansion.GetAvailableTableSlots();
        var spawner = GetCustomerSpawner();
        Vector2 entrance = spawner != null ? spawner.PlacementOrigin : floor.GetCellCenterWorld(floor.cellBounds.min);
        var points = new List<Vector2>();
        Physics2D.SyncTransforms();
        foreach (var cell in floor.cellBounds.allPositionsWithin)
        {
            if (!floor.HasTile(cell)) continue;
            Vector2 center = floor.GetCellCenterWorld(cell);
            if (IsStaffTileClear(center, seats)) points.Add(center);
        }
        points.Sort((a, b) => (a - entrance).sqrMagnitude.CompareTo((b - entrance).sqrMagnitude));
        foreach (var point in points)
        {
            if (CustomerGridPathfinder2D.TryFindPath(entrance, point, out _)) staffStands.Add(point);
            if (staffStands.Count == StoreStaff.MaximumEmployees) break;
        }
        if (staffStands.Count == 0)
            foreach (var point in points)
            {
                if (CustomerGridPathfinder2D.TryFindPath(point, point, out _)) staffStands.Add(point);
                if (staffStands.Count == StoreStaff.MaximumEmployees) break;
            }
        if (staffStands.Count == 0) return;

        var stove = FindAnyObjectByType<Stove>();
        Vector2 origin = stove != null ? (Vector2)stove.transform.position + new Vector2(-1, 0f) : staffStands[0];
        points.Sort((a, b) => (a - origin).sqrMagnitude.CompareTo((b - origin).sqrMagnitude));
        foreach (var point in points)
        {
            if (staffStands.Contains(point)) continue;
            if (!CustomerGridPathfinder2D.TryFindPath(staffStands[0], point, out _)) continue;
            staffCounterPosition = point;
            break;
        }
    }

    private bool IsStaffTileClear(Vector2 center, TableSlot[] seats)
    {
        foreach (var seat in seats)
            if (seat != null && ((Vector2)seat.SeatPosition - center).sqrMagnitude < .45f) return false;
        foreach (var collider in Physics2D.OverlapBoxAll(center, new Vector2(.82f, .65f), 0f))
        {
            if (collider.GetComponentInParent<PlayerController>() != null || collider.GetComponentInParent<CustomerNPC>() != null ||
                (ServingCounter != null && collider.transform.IsChildOf(ServingCounter.transform))) continue;
            if (!collider.isTrigger || collider.GetComponentInParent<IInteractable>() != null) return false;
        }
        return true;
    }
}
