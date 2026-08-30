using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class CustomerGridPathfinder2D
{
    private const int SearchPadding = 6;
    private const int MaximumVisitedCells = 6000;
    private const float AgentClearance = 0.35f;

    private static readonly Vector3Int[] Directions =
    {
        Vector3Int.right,
        Vector3Int.left,
        Vector3Int.up,
        Vector3Int.down
    };

    public static bool TryFindPath(
        Vector2 startWorldPosition,
        Vector2 targetWorldPosition,
        out List<Vector2> worldPath
    )
    {
        worldPath = new List<Vector2>();
        Tilemap referenceGrid = GetReferenceGrid();

        if (referenceGrid == null)
        {
            return false;
        }

        Physics2D.SyncTransforms();
        Vector3Int startCell = referenceGrid.WorldToCell(startWorldPosition);
        Vector3Int targetCell = referenceGrid.WorldToCell(targetWorldPosition);
        List<Tilemap> blockingTilemaps = GetBlockingTilemaps();
        List<Collider2D> blockingColliders = GetBlockingColliders();
        bool exactTargetHasClearance = HasClearanceAtWorldPosition(
            blockingColliders,
            targetWorldPosition
        );
        BoundsInt searchBounds = CreateSearchBounds(
            referenceGrid,
            startCell,
            targetCell
        );

        if (!TryFindCellPath(
            referenceGrid,
            blockingTilemaps,
            blockingColliders,
            searchBounds,
            startCell,
            targetCell,
            exactTargetHasClearance,
            out List<Vector3Int> cellPath
        ))
        {
            return false;
        }

        BuildWorldPath(referenceGrid, cellPath, targetWorldPosition, worldPath);
        return worldPath.Count > 0;
    }

    private static bool TryFindCellPath(
        Tilemap referenceGrid,
        List<Tilemap> blockingTilemaps,
        List<Collider2D> blockingColliders,
        BoundsInt searchBounds,
        Vector3Int startCell,
        Vector3Int targetCell,
        bool exactTargetHasClearance,
        out List<Vector3Int> cellPath
    )
    {
        cellPath = new List<Vector3Int>();
        List<Vector3Int> openCells = new List<Vector3Int> { startCell };
        HashSet<Vector3Int> openSet = new HashSet<Vector3Int> { startCell };
        HashSet<Vector3Int> closedSet = new HashSet<Vector3Int>();
        Dictionary<Vector3Int, Vector3Int> previousCells =
            new Dictionary<Vector3Int, Vector3Int>();
        Dictionary<Vector3Int, int> movementCosts =
            new Dictionary<Vector3Int, int> { [startCell] = 0 };

        int visitedCellCount = 0;

        while (openCells.Count > 0 && visitedCellCount < MaximumVisitedCells)
        {
            Vector3Int currentCell = GetLowestCostCell(
                openCells,
                movementCosts,
                targetCell
            );

            if (currentCell == targetCell)
            {
                cellPath = ReconstructPath(previousCells, startCell, targetCell);
                return true;
            }

            openCells.Remove(currentCell);
            openSet.Remove(currentCell);
            closedSet.Add(currentCell);
            visitedCellCount++;

            foreach (Vector3Int direction in Directions)
            {
                Vector3Int neighbourCell = currentCell + direction;

                if (
                    !searchBounds.Contains(neighbourCell)
                    || closedSet.Contains(neighbourCell)
                    || IsBlocked(
                        referenceGrid,
                        blockingTilemaps,
                        blockingColliders,
                        neighbourCell,
                        neighbourCell == targetCell && exactTargetHasClearance
                    )
                )
                {
                    continue;
                }

                int newMovementCost = movementCosts[currentCell] + 1;

                if (
                    movementCosts.TryGetValue(neighbourCell, out int oldMovementCost)
                    && newMovementCost >= oldMovementCost
                )
                {
                    continue;
                }

                previousCells[neighbourCell] = currentCell;
                movementCosts[neighbourCell] = newMovementCost;

                if (openSet.Add(neighbourCell))
                {
                    openCells.Add(neighbourCell);
                }
            }
        }

        return false;
    }

    private static Vector3Int GetLowestCostCell(
        List<Vector3Int> openCells,
        Dictionary<Vector3Int, int> movementCosts,
        Vector3Int targetCell
    )
    {
        Vector3Int bestCell = openCells[0];
        int bestTotalCost = GetTotalCost(bestCell, movementCosts, targetCell);

        for (int i = 1; i < openCells.Count; i++)
        {
            Vector3Int candidateCell = openCells[i];
            int candidateTotalCost = GetTotalCost(
                candidateCell,
                movementCosts,
                targetCell
            );

            if (candidateTotalCost < bestTotalCost)
            {
                bestCell = candidateCell;
                bestTotalCost = candidateTotalCost;
            }
        }

        return bestCell;
    }

    private static int GetTotalCost(
        Vector3Int cell,
        Dictionary<Vector3Int, int> movementCosts,
        Vector3Int targetCell
    )
    {
        int distanceToTarget =
            Mathf.Abs(cell.x - targetCell.x)
            + Mathf.Abs(cell.y - targetCell.y);
        return movementCosts[cell] + distanceToTarget;
    }

    private static bool IsBlocked(
        Tilemap referenceGrid,
        List<Tilemap> blockingTilemaps,
        List<Collider2D> blockingColliders,
        Vector3Int cell,
        bool ignoreColliderClearance
    )
    {
        Vector3 worldCenter = referenceGrid.GetCellCenterWorld(cell);

        foreach (Tilemap tilemap in blockingTilemaps)
        {
            Vector3Int obstacleCell = tilemap.WorldToCell(worldCenter);

            if (tilemap.HasTile(obstacleCell))
            {
                return true;
            }
        }

        if (ignoreColliderClearance)
        {
            return false;
        }

        foreach (Collider2D obstacle in blockingColliders)
        {
            if (obstacle == null)
            {
                continue;
            }

            Vector2 closestPoint = obstacle.ClosestPoint(worldCenter);

            if (
                Vector2.SqrMagnitude(closestPoint - (Vector2)worldCenter)
                <= AgentClearance * AgentClearance
            )
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasClearanceAtWorldPosition(
        List<Collider2D> blockingColliders,
        Vector2 worldPosition
    )
    {
        foreach (Collider2D obstacle in blockingColliders)
        {
            if (obstacle == null)
            {
                continue;
            }

            Vector2 closestPoint = obstacle.ClosestPoint(worldPosition);

            if (
                Vector2.SqrMagnitude(closestPoint - worldPosition)
                <= AgentClearance * AgentClearance
            )
            {
                return false;
            }
        }

        return true;
    }

    private static List<Vector3Int> ReconstructPath(
        Dictionary<Vector3Int, Vector3Int> previousCells,
        Vector3Int startCell,
        Vector3Int targetCell
    )
    {
        List<Vector3Int> reversedPath = new List<Vector3Int> { targetCell };
        Vector3Int currentCell = targetCell;

        while (currentCell != startCell)
        {
            if (!previousCells.TryGetValue(currentCell, out currentCell))
            {
                return new List<Vector3Int>();
            }

            reversedPath.Add(currentCell);
        }

        reversedPath.Reverse();
        return reversedPath;
    }

    private static void BuildWorldPath(
        Tilemap referenceGrid,
        List<Vector3Int> cellPath,
        Vector2 exactTarget,
        List<Vector2> worldPath
    )
    {
        if (cellPath.Count <= 1)
        {
            worldPath.Add(exactTarget);
            return;
        }

        Vector3Int previousDirection = cellPath[1] - cellPath[0];

        for (int i = 2; i < cellPath.Count; i++)
        {
            Vector3Int direction = cellPath[i] - cellPath[i - 1];

            if (direction != previousDirection)
            {
                worldPath.Add(referenceGrid.GetCellCenterWorld(cellPath[i - 1]));
                previousDirection = direction;
            }
        }

        Vector2 lastCellCenter = referenceGrid.GetCellCenterWorld(
            cellPath[cellPath.Count - 1]
        );
        worldPath.Add(lastCellCenter);

        if (Vector2.Distance(lastCellCenter, exactTarget) > 0.01f)
        {
            worldPath.Add(exactTarget);
        }
    }

    private static BoundsInt CreateSearchBounds(
        Tilemap referenceGrid,
        Vector3Int startCell,
        Vector3Int targetCell
    )
    {
        BoundsInt storeBounds = referenceGrid.cellBounds;
        int minimumX = Mathf.Min(startCell.x, targetCell.x, storeBounds.xMin) - SearchPadding;
        int maximumX = Mathf.Max(startCell.x, targetCell.x, storeBounds.xMax - 1) + SearchPadding;
        int minimumY = Mathf.Min(startCell.y, targetCell.y, storeBounds.yMin) - SearchPadding;
        int maximumY = Mathf.Max(startCell.y, targetCell.y, storeBounds.yMax - 1) + SearchPadding;

        return new BoundsInt(
            minimumX,
            minimumY,
            0,
            maximumX - minimumX + 1,
            maximumY - minimumY + 1,
            1
        );
    }

    private static Tilemap GetReferenceGrid()
    {
        if (
            StoreExpansionManager.Instance != null
            && StoreExpansionManager.Instance.ActiveLayout != null
        )
        {
            return StoreExpansionManager.Instance.ActiveLayout.CollisionTilemap;
        }

        foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude))
        {
            if (tilemap.GetComponent<TilemapCollider2D>() != null)
            {
                return tilemap;
            }
        }

        return null;
    }

    private static List<Tilemap> GetBlockingTilemaps()
    {
        List<Tilemap> result = new List<Tilemap>();

        foreach (Tilemap tilemap in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude))
        {
            TilemapCollider2D collider = tilemap.GetComponent<TilemapCollider2D>();

            if (collider != null && collider.enabled)
            {
                result.Add(tilemap);
            }
        }

        return result;
    }

    private static List<Collider2D> GetBlockingColliders()
    {
        List<Collider2D> result = new List<Collider2D>();

        foreach (Collider2D collider in Object.FindObjectsByType<Collider2D>(FindObjectsInactive.Exclude))
        {
            if (
                collider.isTrigger
                || collider is TilemapCollider2D
                || collider.GetComponentInParent<CustomerNPC>() != null
                || collider.GetComponentInParent<PlayerController>() != null
            )
            {
                continue;
            }

            result.Add(collider);
        }

        return result;
    }
}
