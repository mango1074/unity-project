using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public static class CustomerGridPathfinder2D
{
    private const int MaximumVisitedCells = 6000;
    private const float ClearanceInset = 0.02f;
    private static readonly Vector3Int[] Directions =
    {
        Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down
    };

    public static bool TryFindPath(Vector2 start, Vector2 target, out List<Vector2> path)
    {
        return TryFindPath(start, target, new Vector2(0.55f, 0.35f), new Vector2(0f, -0.3f), out path);
    }

    internal static bool TryFindPlayerPath(Vector2 start, Vector2 target, out List<Vector2> path)
    {
        var player = Manager.Instance != null ? Manager.Instance.player : null;
        var body = player != null ? player.GetComponent<BoxCollider2D>() : null;
        Vector2 size = body != null ? body.bounds.size : new Vector2(0.8f, 0.6f);
        Vector2 offset = body != null
            ? (Vector2)(body.bounds.center - player.transform.position)
            : new Vector2(0.025f, -0.33f);
        return TryFindPath(start, target, size, offset, out path, canOpenBedroomDoor: true);
    }

    private static bool TryFindPath(Vector2 start, Vector2 target, Vector2 size, Vector2 offset,
        out List<Vector2> path, bool canOpenBedroomDoor = false)
    {
        path = new List<Vector2>();
        var layout = StoreExpansionManager.Instance?.ActiveLayout;
        var floor = layout != null ? layout.PlacementFloor : null;
        var grid = floor != null ? floor : layout != null ? layout.CollisionTilemap : null;
        if (grid == null)
        {
            foreach (var map in Object.FindObjectsByType<Tilemap>(FindObjectsInactive.Exclude))
            {
                if (map.GetComponent<TilemapCollider2D>() == null) continue;
                grid = map;
                break;
            }
        }
        if (grid == null) return false;

        Physics2D.SyncTransforms();
        return new RouteSearch(grid, floor, size, offset, start, target, canOpenBedroomDoor).TryBuild(path);
    }

    private sealed class RouteSearch
    {
        private readonly Tilemap grid;
        private readonly Tilemap floor;
        private readonly Vector2 size;
        private readonly Vector2 offset;
        private readonly Vector2 start;
        private readonly Vector2 target;
        private readonly BoundsInt bounds;
        private readonly bool canOpenBedroomDoor;
        private readonly ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        private readonly List<Collider2D> overlaps = new List<Collider2D>();
        private readonly List<RaycastHit2D> hits = new List<RaycastHit2D>();
        private readonly Dictionary<Collider2D, bool> obstacles = new Dictionary<Collider2D, bool>();
        private readonly Dictionary<Vector3Int, bool> freeCells = new Dictionary<Vector3Int, bool>();

        internal RouteSearch(Tilemap grid, Tilemap floor, Vector2 size, Vector2 offset,
            Vector2 start, Vector2 target, bool canOpenBedroomDoor)
        {
            this.grid = grid;
            this.floor = floor;
            this.size = size - Vector2.one * ClearanceInset;
            this.offset = offset;
            this.start = start;
            this.target = target;
            this.canOpenBedroomDoor = canOpenBedroomDoor;

            bounds = grid.cellBounds;
            if (floor == null)
            {
                var a = grid.WorldToCell(start);
                var b = grid.WorldToCell(target);
                var min = new Vector3Int(Mathf.Min(a.x, b.x, bounds.xMin) - 6,
                    Mathf.Min(a.y, b.y, bounds.yMin) - 6, 0);
                var max = new Vector3Int(Mathf.Max(a.x + 1, b.x + 1, bounds.xMax) + 6,
                    Mathf.Max(a.y + 1, b.y + 1, bounds.yMax) + 6, 1);
                bounds = new BoundsInt(min, max - min);
            }
        }

        internal bool TryBuild(List<Vector2> path)
        {
            if (!IsClear(start) || !IsClear(target) || IsPointBlocked(target)) return false;
            var startCell = grid.WorldToCell(start);
            var targetCell = grid.WorldToCell(target);
            if (startCell == targetCell && CanTraverse(start, target))
            {
                path.Add(start);
                path.Add(target);
                return true;
            }

            var open = new List<Vector3Int>(GetConnections(start));
            var finishes = new HashSet<Vector3Int>(GetConnections(target));
            if (open.Count == 0 || finishes.Count == 0) return false;

            var costs = new Dictionary<Vector3Int, float>();
            var previous = new Dictionary<Vector3Int, Vector3Int>();
            var closed = new HashSet<Vector3Int>();
            foreach (var cell in open) costs[cell] = Vector2.Distance(start, Center(cell));

            while (open.Count > 0 && closed.Count < MaximumVisitedCells)
            {
                int best = 0;
                float bestCost = float.PositiveInfinity;
                for (int i = 0; i < open.Count; i++)
                {
                    float score = costs[open[i]] + Vector2.Distance(Center(open[i]), target);
                    if (score >= bestCost) continue;
                    best = i;
                    bestCost = score;
                }

                var cell = open[best];
                if (finishes.Contains(cell))
                {
                    path.Add(target);
                    path.Add(Center(cell));
                    while (previous.TryGetValue(cell, out var parent))
                    {
                        cell = parent;
                        path.Add(Center(cell));
                    }
                    path.Add(start);
                    path.Reverse();
                    return true;
                }

                open.RemoveAt(best);
                closed.Add(cell);
                Vector2 center = Center(cell);
                foreach (var direction in Directions)
                {
                    var next = cell + direction;
                    if (closed.Contains(next) || !IsWalkable(next)) continue;
                    Vector2 nextCenter = Center(next);
                    float cost = costs[cell] + Vector2.Distance(center, nextCenter);
                    bool discovered = costs.TryGetValue(next, out float oldCost);
                    if ((discovered && cost >= oldCost) || !CanTraverse(center, nextCenter)) continue;
                    costs[next] = cost;
                    previous[next] = cell;
                    if (!discovered) open.Add(next);
                }
            }
            return false;
        }

        private IEnumerable<Vector3Int> GetConnections(Vector2 point)
        {
            var cell = grid.WorldToCell(point);
            bool exterior = floor != null && !floor.HasTile(cell);
            int range = exterior ? 3 : 1;
            for (int y = -range; y <= range; y++)
            {
                for (int x = -range; x <= range; x++)
                {
                    var neighbor = cell + new Vector3Int(x, y, 0);
                    if (!IsWalkable(neighbor)) continue;
                    Vector2 center = Center(neighbor);
                    if (exterior && Vector2.Distance(point, center) > 3.5f) continue;
                    if (CanTraverse(point, center) && (exterior || IsOverFloor(point, center)))
                        yield return neighbor;
                }
            }
        }

        private bool IsOverFloor(Vector2 from, Vector2 to)
        {
            if (floor == null) return true;
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) / 0.2f);
            for (int i = 1; i < steps; i++)
                if (!floor.HasTile(floor.WorldToCell(Vector2.Lerp(from, to, (float)i / steps)))) return false;
            return true;
        }

        private Vector2 Center(Vector3Int cell) => grid.GetCellCenterWorld(cell);

        private bool IsWalkable(Vector3Int cell)
        {
            if (!bounds.Contains(cell) || (floor != null && !floor.HasTile(cell))) return false;
            if (freeCells.TryGetValue(cell, out bool clear)) return clear;
            clear = IsClear(Center(cell));
            freeCells.Add(cell, clear);
            return clear;
        }

        private bool IsPointBlocked(Vector2 point)
        {
            Physics2D.OverlapCircle(point, 0.02f, filter, overlaps);
            foreach (var collider in overlaps)
                if (IsObstacle(collider)) return true;
            return false;
        }

        private bool IsClear(Vector2 point)
        {
            Physics2D.OverlapBox(point + offset, size, 0f, filter, overlaps);
            foreach (var collider in overlaps)
                if (IsObstacle(collider)) return false;
            return true;
        }

        private bool CanTraverse(Vector2 from, Vector2 to)
        {
            Vector2 direction = to - from;
            float distance = direction.magnitude;
            if (distance < 0.001f) return true;
            Physics2D.BoxCast(from + offset, size, 0f, direction / distance, filter, hits, distance);
            foreach (var hit in hits)
                if (IsObstacle(hit.collider)) return false;
            return true;
        }

        private bool IsObstacle(Collider2D collider)
        {
            if (collider == null || collider.isTrigger) return false;
            if (obstacles.TryGetValue(collider, out bool blocking)) return blocking;
            blocking = collider.GetComponentInParent<CustomerNPC>() == null &&
                collider.GetComponentInParent<PlayerController>() == null &&
                (!canOpenBedroomDoor || collider.GetComponent<BedroomDoor>() == null);
            obstacles.Add(collider, blocking);
            return blocking;
        }
    }
}
