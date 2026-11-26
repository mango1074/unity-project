using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

internal enum StoreRouteView { Hidden, Customers, Serving, Player }

internal sealed partial class TablePlacementMode
{
    private static readonly Color32 PlayerRouteColor = new Color32(59, 136, 176, 240);
    private static readonly Color32 CustomerRouteColor = new Color32(166, 105, 37, 240);
    private static readonly Color32 ServingRouteColor = new Color32(38, 116, 76, 245);
    private static readonly Color32 CrossingColor = new Color32(195, 69, 117, 235);

    private readonly List<List<Vector2>> playerPaths = new List<List<Vector2>>();
    private readonly List<List<Vector2>> customerPaths = new List<List<Vector2>>();
    private readonly List<List<Vector2>> servingPaths = new List<List<Vector2>>();
    private readonly List<LineRenderer> routeLines = new List<LineRenderer>();
    private readonly List<TableAreaMarker> crossingMarkers = new List<TableAreaMarker>();
    private Material routeMaterial;
    private StoreRouteView routeView;
    private bool showCrossings;
    private TableSlot hoveredSeat;
    private TableAreaMarker routeProblem;

    private void SetRouteView(StoreRouteView view)
    {
        routeView = view;
        UpdateRouteView();
    }

    private void ToggleRouteCrossings()
    {
        showCrossings = !showCrossings;
        UpdateRouteView();
    }

    private void UpdateRouteView()
    {
        palette.SetRouteOptions(routeView, showCrossings);
        hoveredSeat = null;
        preview?.Hide();
        previewCell = null;
        RefreshRoutes();
    }

    private void RefreshRoutes()
    {
        routeProblem?.Hide();
        HideRoutes();
        if (IsOpen && (routeView != StoreRouteView.Hidden || showCrossings))
            ValidateLayoutAccess(out _, showRoutes: true, markProblem: false);
    }

    private bool ValidateLayoutAccess(out string reason, bool showRoutes = false, bool markProblem = true)
    {
        if (!showRoutes)
            return CheckLayoutAccess(out reason, out _, null, null);

        customerPaths.Clear();
        playerPaths.Clear();
        servingPaths.Clear();
        var guests = routeView == StoreRouteView.Customers || showCrossings ? customerPaths : null;
        var players = routeView == StoreRouteView.Player ? playerPaths : null;
        bool valid = CheckLayoutAccess(out reason, out var problem, guests, players);
        if (!valid)
        {
            HideRoutes();
            if (markProblem && problem.HasValue) ShowRouteProblem(problem.Value);
            return false;
        }

        if (routeView == StoreRouteView.Serving || showCrossings)
            BuildServingPaths();
        DrawRoutes();
        return true;
    }

    private void ShowRouteProblem(Vector2 position)
    {
        routeProblem ??= new TableAreaMarker(transform, "StoreRouteProblem");
        routeProblem.Show(new Bounds(position, new Vector3(0.58f, 0.58f, 0)), InvalidColor);
    }

    private Vector2 ServingOrigin(Tilemap floor, CustomerSpawner spawner)
    {
        var entrance = StoreEntrance(floor, spawner);
        var kitchen = entrance;
        var approach = new List<List<Vector2>>();
        foreach (var tool in ActiveCookingTools())
        {
            if (tool.Job.JobProcess == ItemProcessType.Slice) continue;
            Vector2 anchor = tool.Station.transform.position;
            float reach = tool.Job.InteractionDistance;
            approach.Clear();
            if (!CanReachInteraction(floor, GetFootprint(tool.Root, tool.Interaction), entrance, anchor, reach,
                point => Vector2.Distance(point, anchor) <= reach, approach)) continue;
            var path = approach[0];
            kitchen = path[path.Count - 1];
            if (tool.Job.JobProcess == ItemProcessType.Stove) break;
        }
        return kitchen;
    }

    private void BuildServingPaths()
    {
        var floor = store.ActiveLayout.PlacementFloor;
        var spawner = GetCustomerSpawner();
        if (floor == null || spawner == null) return;
        var kitchen = ServingOrigin(floor, spawner);
        foreach (var seat in store.GetAvailableTableSlots())
            if (seat != null) CheckSeatAccess(floor, spawner, seat, servingRoutes: servingPaths, servingStart: kitchen);
    }

    private bool TryShowHoveredSeat(Vector2 pointer)
    {
        if (selectedTable == null || brush != Brush.Furniture) return false;
        foreach (var seat in selectedSeats)
        {
            if ((pointer - (Vector2)seat.SeatPosition).sqrMagnitude > 0.31f * 0.31f) continue;
            if (seat != hoveredSeat) ShowHoveredSeat(seat, selectedSeats);
            return true;
        }
        return false;
    }

    private void ShowHoveredSeat(TableSlot seat, TableSlot[] seats)
    {
        hoveredSeat = seat;
        preview?.Hide();
        routeProblem?.Hide();
        previewCell = null;
        var floor = store.ActiveLayout.PlacementFloor;
        var spawner = GetCustomerSpawner();
        previewSeatAccess.Clear();
        foreach (var entry in seats) previewSeatAccess.Add(CanUseSeat(floor, spawner, entry));
        int usable = ShowSeatMarkers(seats, Vector3.zero, previewSeatAccess);

        customerPaths.Clear();
        servingPaths.Clear();
        var access = CheckSeatAccess(floor, spawner, seat, customerPaths, servingPaths, ServingOrigin(floor, spawner));
        DrawRoutes(seatOnly: true);
        string label = string.IsNullOrEmpty(seat.SeatLabel) ? "좌석" : seat.SeatLabel + " 자리";
        string status = access == SeatAccess.Open ? "금색 손님 · 초록색 서빙" :
            access == SeatAccess.Blocked ? "이 의자에 앉을 수 없어요." : SeatAccessMessage(access);
        SetMessage($"{furnitureIndex + 1}번 테이블 · {label} · {usable}/{seats.Length}석 사용 가능\n{status}");
    }

    private void ClearSeatHover()
    {
        if (hoveredSeat == null) return;
        hoveredSeat = null;
        previewCell = null;
        RefreshRoutes();
        if (selectedTable != null)
            SetMessage("놓을 바닥 칸을 클릭하세요. 의자에 마우스를 올리면 경로를 볼 수 있어요.");
    }

    private void HideRoutes()
    {
        foreach (var line in routeLines) line.enabled = false;
        foreach (var marker in crossingMarkers) marker.Hide();
    }

    private void DrawRoutes(bool seatOnly = false)
    {
        HideRoutes();
        if (!seatOnly && routeView == StoreRouteView.Hidden && !showCrossings) return;

        int index = 0;
        if (seatOnly || routeView == StoreRouteView.Customers)
            Draw(customerPaths, CustomerRouteColor, 0.075f, 108);
        if (seatOnly || routeView == StoreRouteView.Serving)
            Draw(servingPaths, ServingRouteColor, 0.075f, 109);
        if (!seatOnly && routeView == StoreRouteView.Player)
            Draw(playerPaths, PlayerRouteColor, 0.075f, 107);
        if (!seatOnly && showCrossings) HighlightRouteCrossings();

        void Draw(List<List<Vector2>> paths, Color color, float width, int order)
        {
            foreach (var path in paths)
            {
                if (path.Count < 2) continue;
                if (index == routeLines.Count)
                {
                    if (routeMaterial == null)
                    {
                        var shader = Shader.Find("Sprites/Default");
                        if (shader == null) return;
                        routeMaterial = new Material(shader);
                    }
                    var line = new GameObject("StoreRoute", typeof(LineRenderer)).GetComponent<LineRenderer>();
                    line.transform.SetParent(transform, false);
                    line.sharedMaterial = routeMaterial;
                    line.numCornerVertices = 2;
                    line.numCapVertices = 2;
                    routeLines.Add(line);
                }
                var renderer = routeLines[index++];
                renderer.startWidth = renderer.endWidth = width;
                renderer.startColor = renderer.endColor = color;
                renderer.sortingOrder = order;
                renderer.positionCount = path.Count;
                for (int i = 0; i < path.Count; i++)
                    renderer.SetPosition(i, new Vector3(path[i].x, path[i].y, -0.2f));
                renderer.enabled = true;
            }
        }
    }

    private void HighlightRouteCrossings()
    {
        if (servingPaths.Count == 0) return;
        var floor = store.ActiveLayout.PlacementFloor;
        var people = CoveredCells(customerPaths);
        people.IntersectWith(CoveredCells(servingPaths));
        int index = 0;
        foreach (var cell in people)
        {
            if (index == crossingMarkers.Count)
                crossingMarkers.Add(new TableAreaMarker(transform, $"StoreRouteCrossing{index}"));
            crossingMarkers[index++].Show(new Bounds(floor.GetCellCenterWorld(cell), new Vector3(.48f, .48f, 0)),
                CrossingColor);
        }

        HashSet<Vector3Int> CoveredCells(List<List<Vector2>> routes)
        {
            var cells = new HashSet<Vector3Int>();
            foreach (var route in routes)
            for (int i = 1; i < route.Count; i++)
            {
                int samples = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(route[i - 1], route[i]) * 4));
                for (int step = 0; step <= samples; step++)
                    cells.Add(floor.WorldToCell(Vector2.Lerp(route[i - 1], route[i], (float)step / samples)));
            }
            return cells;
        }
    }
}
