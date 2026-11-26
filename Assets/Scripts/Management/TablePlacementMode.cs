using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

[DefaultExecutionOrder(-210)]
internal sealed partial class TablePlacementMode : MonoBehaviour
{
    private static readonly Color ValidColor = new Color32(144, 224, 122, 255);
    private static readonly Color InvalidColor = new Color32(235, 102, 83, 255);
    private const string Instructions = "금색 선: 편집 경계   ·   휠: 확대/축소   ·   휠 버튼 드래그: 이동";
    private enum Brush { Furniture, Floor, Wall, Door, Erase }
    private enum SeatAccess { Open, Blocked, ServingBlocked, CustomerBlocked }

    private StoreExpansionManager store;
    private Manager playerManager;
    private Camera worldCamera;
    private TableSlot selectedTable;
    private TableSlot[] selectedSeats;
    private Collider2D selectionCollider;
    private Transform furnitureRoot;
    private int furnitureIndex;
    private StoreTestCookingTool selectedTestTool;
    private bool newTestTool;
    private Brush brush;
    private StorePlacementPanel palette;
    private StorePlacementCategory category;
    private StoreDesignMaterials.Entry material;
    private System.Action returnTo;
    private Vector3 previousCameraPosition;
    private float previousCameraSize;
    private float fittedSize;
    private Vector2 pan;
    private Vector2? lastPanPointer;
    private Vector3Int? previewCell;
    private TableAreaMarker preview;
    private readonly List<TableAreaMarker> seatMarkers = new List<TableAreaMarker>();
    private readonly List<bool> previewSeatAccess = new List<bool>();
    private readonly Dictionary<TableSlot, bool> seatAccess = new Dictionary<TableSlot, bool>();
    private CustomerSpawner customerSpawner;
    private StorePlacementGrid placementGrid;
    private Text message;
    private float toastUntil;
    private float previousTimeScale;

    internal bool IsOpen { get; private set; }
    internal TableSlot ServingCounter { get; private set; }

    private void Start()
    {
        store = GetComponent<StoreExpansionManager>();
        store.StateChanged += InvalidateSeatAccess;
        if (StoreManager.Instance?.UsesDailyMenu != true) CreateServingCounter();
    }

    private void OnEnable() => TableSlot.ServeRejected += OnServeRejected;

    private void OnDisable()
    {
        TableSlot.ServeRejected -= OnServeRejected;
        CloseEditor(false);
    }

    private void OnDestroy()
    {
        if (store != null) store.StateChanged -= InvalidateSeatAccess;
        if (routeMaterial != null) Destroy(routeMaterial);
    }

    private void InvalidateSeatAccess()
    {
        seatAccess.Clear();
        staffPlacementDirty = true;
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (!IsOpen)
        {
            if (message != null && message.gameObject.activeInHierarchy && Time.unscaledTime >= toastUntil)
                message.transform.parent.gameObject.SetActive(false);
            return;
        }

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (palette.CloseRouteOptions()) return;
            if (palette.IsChoosingStyle) BackToPlacement();
            else Close();
            return;
        }

        palette.SetBalance(MoneyManager.Instance != null ? MoneyManager.Instance.CurrentMoney : 0);
        var mouse = Mouse.current;
        var floor = store.ActiveLayout != null ? store.ActiveLayout.PlacementFloor : null;
        if (playerManager == null || worldCamera == null || floor == null)
        {
            CloseEditor(false);
            return;
        }
        if (mouse == null) return;
        bool overPanel = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (UpdateEditorCamera(floor, mouse, overPanel)) return;
        if (overPanel)
        {
            ClearSeatHover();
            return;
        }
        if (mouse.leftButton.wasPressedThisFrame && palette.CloseRouteOptions()) return;
        if (palette.IsChoosingStyle)
        {
            if (mouse.rightButton.wasPressedThisFrame) BackToPlacement();
            return;
        }
        if (mouse.rightButton.wasPressedThisFrame)
        {
            SelectCategory(category);
            return;
        }
        if (brush == Brush.Furniture && category >= StorePlacementCategory.Floors)
        {
            if (mouse.leftButton.wasPressedThisFrame) SetMessage("왼쪽 목록에서 사용할 타일을 선택하세요.");
            return;
        }

        Vector2 pointer = worldCamera.ScreenToWorldPoint(mouse.position.ReadValue());
        bool clicked = mouse.leftButton.wasPressedThisFrame;
        if (brush == Brush.Furniture && furnitureRoot == null)
        {
            if (clicked) SelectAt(pointer);
            return;
        }

        if (TryShowHoveredSeat(pointer)) return;
        ClearSeatHover();

        var cell = floor.WorldToCell(pointer);
        if (previewCell == cell && !clicked) return;
        previewCell = cell;
        routeProblem?.Hide();
        preview ??= new TableAreaMarker(transform, "StorePlacementPreview");

        if (brush != Brush.Furniture)
        {
            bool canPaint = TryPaintCell(cell, brush, clicked, out string paintReason, showRoutes: true);
            var tileBounds = StorePlacementGrid.GetPlacementBounds(floor, cell, Vector2.zero);
            preview.Show(tileBounds, canPaint ? ValidColor : InvalidColor);
            SetMessage(string.IsNullOrEmpty(paintReason) ? "좌클릭: 적용   ·   우클릭: 선택 취소" : paintReason);
            if (canPaint && clicked)
            {
                palette.SetBalance(MoneyManager.Instance != null ? MoneyManager.Instance.CurrentMoney : 0);
                palette.Refresh(keepScroll: true);
                RefreshRoutes();
            }
            return;
        }

        if (selectedTestTool != null && !selectedTestTool.Placed)
        {
            PreviewTestCookingTool(cell, clicked);
            return;
        }

        var footprint = GetFootprint(furnitureRoot, selectionCollider);
        var bounds = StorePlacementGrid.GetPlacementBounds(floor, cell, footprint.size);
        Vector3 delta = (Vector2)(bounds.center - footprint.center);
        var seats = selectedSeats;
        previewSeatAccess.Clear();
        bool valid = ValidateMove(furnitureRoot, selectionCollider, selectedTable, delta, out string reason,
            previewSeatAccess, showRoutes: true);
        preview.Show(bounds, valid ? ValidColor : InvalidColor);
        int usable = ShowSeatMarkers(seats, delta, previewSeatAccess);
        string controls = "좌클릭: 배치   ·   우클릭: 선택 취소";
        SetMessage(valid && seats != null ? $"{usable}/{seats.Length}석 사용 가능   ·   {controls}" :
            valid ? controls : reason);
        if (valid && clicked) CommitMove(delta);
    }

    private void CommitMove(Vector3 delta)
    {
        furnitureRoot.position += delta;
        Physics2D.SyncTransforms();
        InvalidateSeatAccess();
        if (selectedTestTool == null)
        {
            if (selectedTable != null) store.RecordTablePlacement(furnitureIndex, furnitureRoot.localPosition);
            else store.RecordCookingToolPlacement(furnitureIndex, furnitureRoot.localPosition);
            store.ClearRelocation(selectedTable == null, furnitureIndex);
        }
        ClearSelection();
        palette.Refresh(keepScroll: true);
        RefreshRoutes();
        SetMessage("배치했습니다. " + Instructions);
    }

    private void SelectCategory(StorePlacementCategory next)
    {
        ClearSelection();
        category = next;
        brush = Brush.Furniture;
        material = null;
        SetMessage(category >= StorePlacementCategory.Floors ? "왼쪽 목록에서 사용할 타일을 선택하세요." : Instructions);
    }

    private void BrowseTestCookingTools()
    {
        if (!store.CanPlaceTestCookingTools) return;
        ClearSelection();
        palette.ShowStyles("조리 도구 테스트 배치", GetTestCookingToolRows);
        SetMessage("놓을 도구를 고르세요. 종류마다 4개씩 무료로 시험할 수 있습니다.");
    }

    private IEnumerable<StorePlacementPanel.Row> GetTestCookingToolRows()
    {
        for (int i = 0; i < store.CookingToolCount; i++)
        {
            if (!store.HasTestCookingToolTemplate(i)) continue;
            int index = i;
            int remaining = store.RemainingTestCookingTools(index);
            var tool = store.GetCookingTool(index);
            yield return new StorePlacementPanel.Row
            {
                Name = tool.DisplayName + $" · {remaining}개 추가 가능",
                Icon = GetCookingToolIcon(tool.ToolRoot.transform),
                Key = "test-tool-type:" + index,
                Select = remaining > 0 ? () => BeginTestCookingToolPlacement(index) : null
            };
        }
    }

    private void BeginTestCookingToolPlacement(int index)
    {
        palette.ShowPlacementList();
        var tool = store.CreateTestCookingTool(index);
        if (tool != null) SelectTestCookingTool(tool, isNew: true);
    }

    private static Sprite GetCookingToolIcon(Transform root) =>
        root.GetComponentInChildren<CookingToolMotion>(true)?.EquipmentPreview ??
        root.GetComponentInChildren<SpriteRenderer>(true)?.sprite;

    private void SelectTestCookingTool(StoreTestCookingTool tool, bool isNew = false)
    {
        ClearSelection();
        if (tool.Placed && tool.Station.HasPendingWork)
        {
            SetMessage("조리를 끝내고 결과를 가져간 뒤 도구를 옮기거나 회수할 수 있습니다.");
            return;
        }
        selectedTestTool = tool;
        newTestTool = isNew;
        brush = Brush.Furniture;
        SelectFurniture(tool.Root, tool.Interaction, tool.ToolIndex);
        palette.SetSelection(tool.SaveKey);
        palette.SetTestToolSelected(!isNew);
    }

    private void RemoveSelectedTestCookingTool()
    {
        var tool = selectedTestTool;
        if (tool == null || newTestTool) return;
        if ((tool.Placed && tool.Station.HasPendingWork) || tool.PackedJob != null)
        {
            SetMessage("조리를 끝내고 결과를 가져간 뒤 도구를 회수할 수 있습니다.");
            return;
        }
        ClearSelection();
        store.RemoveTestCookingTool(tool);
        Physics2D.SyncTransforms();
        InvalidateSeatAccess();
        palette.Refresh(keepScroll: true);
        RefreshRoutes();
        SetMessage("테스트 도구를 회수했습니다.");
    }

    private void PreviewTestCookingTool(Vector3Int cell, bool clicked)
    {
        bool valid = TryPlaceTestCookingTool(selectedTestTool, cell, clicked, out var bounds, out string reason,
            showRoutes: true);
        if (clicked && valid)
        {
            newTestTool = false;
            ClearSelection();
            InvalidateSeatAccess();
            palette.Refresh(keepScroll: true);
            RefreshRoutes();
            SetMessage("테스트 도구를 배치했습니다. " + Instructions);
            return;
        }
        preview.Show(bounds, valid ? ValidColor : InvalidColor);
        SetMessage(valid ? "좌클릭: 테스트 도구 배치   ·   우클릭: 취소" : reason);
    }

    internal bool TryReplaceTestCookingTool(StoreTestCookingTool tool) =>
        TryPlaceTestCookingTool(tool, null, true, out _, out _);

    private bool TryPlaceTestCookingTool(StoreTestCookingTool tool, Vector3Int? cell, bool commit,
        out Bounds bounds, out string reason, bool showRoutes = false)
    {
        var original = tool.Root.position;
        tool.Root.gameObject.SetActive(true);
        Physics2D.SyncTransforms();
        bool placed = false;
        try
        {
            var footprint = GetFootprint(tool.Root, tool.Interaction);
            bounds = cell.HasValue
                ? StorePlacementGrid.GetPlacementBounds(store.ActiveLayout.PlacementFloor, cell.Value, footprint.size)
                : footprint;
            Vector3 delta = (Vector2)(bounds.center - footprint.center);
            bool valid = ValidateMove(tool.Root, tool.Interaction, null, delta, out reason, showRoutes: showRoutes);
            if (commit && valid)
            {
                tool.Root.position += delta;
                Physics2D.SyncTransforms();
                store.FinishTestCookingToolPlacement(tool);
                placed = true;
            }
            return valid;
        }
        finally
        {
            if (!placed)
            {
                tool.Root.gameObject.SetActive(false);
                tool.Root.position = original;
                Physics2D.SyncTransforms();
            }
        }
    }

    private void SelectMaterial(StoreDesignMaterials.Entry entry)
    {
        ClearSelection();
        material = entry;
        palette.SetSelection("material:" + entry.Id);
        brush = entry.Category == StoreMaterialCategory.Floor ? Brush.Floor :
            entry.Category == StoreMaterialCategory.Wall ? Brush.Wall : Brush.Door;
        SetMessage(entry.PricePerCell > 0
            ? $"{entry.Name} · {entry.PricePerCell:N0}원/칸 · 좌클릭으로 구매 및 배치"
            : entry.Name + " · 놓을 바닥 칸을 클릭하세요.");
    }

    private void SelectEraser()
    {
        ClearSelection();
        material = null;
        brush = Brush.Erase;
        palette.SetSelection("erase");
        SetMessage("복원할 칸을 클릭하세요.");
    }

    internal bool CanOpenFromManagement(out string reason)
    {
        if (store == null || store.ActiveLayout == null || store.ActiveLayout.PlacementFloor == null || Camera.main == null)
        { reason = "가게 배치 화면을 열 수 없습니다."; return false; }
        if ((StoreManager.Instance != null && StoreManager.Instance.IsStoreOpen) ||
            FindAnyObjectByType<CustomerNPC>() != null)
        { reason = "영업을 마치고 손님이 모두 나간 뒤 편집할 수 있습니다."; return false; }
        if (DailyReportManager.Instance != null && DailyReportManager.Instance.IsClosingOrShowing)
        { reason = "정산표를 닫은 뒤 편집할 수 있습니다."; return false; }
        reason = string.Empty;
        return true;
    }

    internal bool OpenFromManagement(System.Action onClose)
    {
        if (IsOpen) return true;
        var manager = Manager.Instance;
        if (!CanOpenFromManagement(out _) || manager == null || manager.isInteracting || manager.player == null ||
            Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput) return false;

        worldCamera = Camera.main;
        previousCameraPosition = worldCamera.transform.position;
        previousCameraSize = worldCamera.orthographicSize;
        playerManager = manager;
        returnTo = onClose;
        previousTimeScale = Time.timeScale;
        playerManager.isInteracting = true;
        Time.timeScale = 0f;
        IsOpen = true;
        RefreshEditorLighting();
        var floor = store.ActiveLayout.PlacementFloor;
        var bounds = StoreViewBounds(floor);
        fittedSize = Mathf.Max(bounds.size.y * 0.5f + 1.1f, (bounds.size.x + 2f) / (worldCamera.aspect * 1.46f));
        worldCamera.orthographicSize = fittedSize;
        pan = Vector2.zero;
        FrameEditorCamera(floor);
        placementGrid = new StorePlacementGrid(transform, floor, store);
        routeView = StoreRouteView.Hidden;
        showCrossings = false;
        RefreshRoutes();
        SetMessage(Instructions);
        palette.Show();
        if (store.RelocationCount > 0 || store.SkippedExpansionTiles > 0)
            SetMessage($"재배치 가구 {store.RelocationCount}개 · 새 공간과 겹친 타일 {store.SkippedExpansionTiles}칸");
        return true;
    }

    private void Close() => CloseEditor(true);

    private void CloseEditor(bool reopenManagement)
    {
        if (!IsOpen) return;
        IsOpen = false;
        RefreshEditorLighting();
        placementGrid?.Dispose();
        placementGrid = null;
        ClearSelection();
        routeProblem?.Hide();
        HideRoutes();
        if (message != null) message.transform.parent.gameObject.SetActive(false);
        palette?.Hide();
        if (worldCamera != null)
        {
            worldCamera.transform.position = previousCameraPosition;
            worldCamera.orthographicSize = previousCameraSize;
        }
        worldCamera = null;
        lastPanPointer = null;
        if (playerManager != null && playerManager == Manager.Instance && !GameSaveManager.BlocksGameplayInput)
        {
            playerManager.isInteracting = false;
            Time.timeScale = previousTimeScale;
        }
        playerManager = null;
        var onClose = returnTo;
        returnTo = null;
        if (reopenManagement) onClose?.Invoke();
    }

    private static void RefreshEditorLighting()
    {
        foreach (var overlay in FindObjectsByType<DayNightOverlay>(FindObjectsSortMode.None))
            overlay.UpdateOverlay();
    }

    private static Bounds StoreViewBounds(Tilemap floor)
    {
        var cells = floor.cellBounds;
        var minimum = floor.CellToWorld(new Vector3Int(cells.xMin, cells.yMin, 0));
        var maximum = floor.CellToWorld(new Vector3Int(cells.xMax, cells.yMax, 0));
        return new Bounds((minimum + maximum) * 0.5f, maximum - minimum);
    }

    private void FrameEditorCamera(Tilemap floor)
    {
        Vector3 center = StoreViewBounds(floor).center;
        center.x -= worldCamera.orthographicSize * worldCamera.aspect * 0.25f;
        worldCamera.transform.position = new Vector3(center.x + pan.x, center.y + pan.y, previousCameraPosition.z);
    }

    private bool UpdateEditorCamera(Tilemap floor, Mouse mouse, bool overPanel)
    {
        Vector2 pointer = mouse.position.ReadValue();
        if (!overPanel)
        {
            float wheel = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(wheel) > 0.01f)
            {
                float factor = wheel > 0 ? 0.85f : 1.18f;
                worldCamera.orthographicSize = Mathf.Clamp(worldCamera.orthographicSize * factor, 2.8f, fittedSize * 1.35f);
                FrameEditorCamera(floor);
                previewCell = null;
            }
        }
        if (mouse.middleButton.isPressed && (!overPanel || lastPanPointer.HasValue))
        {
            if (lastPanPointer.HasValue)
            {
                float unitsPerPixel = 2f * worldCamera.orthographicSize / Mathf.Max(1, Screen.height);
                pan -= (pointer - lastPanPointer.Value) * unitsPerPixel;
                var limit = StoreViewBounds(floor).extents;
                pan.x = Mathf.Clamp(pan.x, -limit.x, limit.x);
                pan.y = Mathf.Clamp(pan.y, -limit.y, limit.y);
                FrameEditorCamera(floor);
            }
            lastPanPointer = pointer;
            ClearSeatHover();
            routeProblem?.Hide();
            preview?.Hide();
            HideSeatMarkers();
            previewCell = null;
            return true;
        }
        lastPanPointer = null;
        return false;
    }

    private void SelectAt(Vector2 pointer)
    {
        foreach (var collider in Physics2D.OverlapPointAll(pointer))
        {
            var slot = collider.GetComponentInParent<TableSlot>();
            if (slot != null && store.ActiveLayout.TryGetTableRoot(slot, out var root, out int index))
            {
                SelectTable(root, slot, index);
                return;
            }
        }
        for (int i = 0; i < store.PurchasedTableCount; i++)
        {
            var root = store.ActiveLayout.GetTableRoot(i);
            var table = root != null ? root.GetComponentInChildren<TableSlot>() : null;
            if (table == null) continue;
            var bounds = GetFootprint(root, table.GetComponent<Collider2D>());
            if (!bounds.Contains(new Vector3(pointer.x, pointer.y, bounds.center.z))) continue;
            SelectTable(root, table, i);
            return;
        }
        for (int i = 0; i < store.PurchasedCookingToolCount; i++)
        {
            var tool = store.GetCookingTool(i)?.ToolRoot;
            if (tool != null && TryGetStation(tool.transform, out _, out var job, out var interaction) &&
                interaction.OverlapPoint(pointer))
            {
                SelectCookingTool(tool.transform, job, interaction, i);
                return;
            }
        }
        foreach (var testTool in store.TestCookingTools)
        {
            if (!testTool.Placed || !testTool.Interaction.OverlapPoint(pointer)) continue;
            if (category != StorePlacementCategory.Tools) palette.ShowTools();
            SelectTestCookingTool(testTool);
            return;
        }
        SetMessage("테이블이나 조리 도구를 선택하세요.");
    }

    private void SelectTable(Transform root, TableSlot table, int index)
    {
        ClearSelection();
        var seats = root.GetComponentsInChildren<TableSlot>();
        if (System.Array.Exists(seats, seat => seat.IsReserved))
        { SetMessage("손님이 이용 중인 테이블은 옮길 수 없습니다."); return; }
        brush = Brush.Furniture;
        selectedTable = table;
        selectedSeats = seats;
        SelectFurniture(root, table.GetComponent<Collider2D>(), index);
        palette.SetTableSelected(true);
        palette.SetSelection($"table-{index}");
        var floor = store.ActiveLayout.PlacementFloor;
        var spawner = GetCustomerSpawner();
        previewSeatAccess.Clear();
        foreach (var seat in seats) previewSeatAccess.Add(CanUseSeat(floor, spawner, seat));
        int usable = ShowSeatMarkers(seats, Vector3.zero, previewSeatAccess);
        RefreshRoutes();
        SetMessage($"{usable}/{seats.Length}석 사용 가능   ·   의자에 마우스를 올리면 경로를 볼 수 있어요.");
    }

    private void SelectCookingTool(Transform root, ICookingJobStation job, Collider2D interaction, int index)
    {
        ClearSelection();
        if (job.HasPendingWork)
        { SetMessage("조리를 끝내고 결과를 가져간 뒤 도구를 옮길 수 있습니다."); return; }
        brush = Brush.Furniture;
        SelectFurniture(root, interaction, index);
        palette.SetSelection($"tool-{index}");
    }

    private IEnumerable<StorePlacementPanel.Row> GetRows(StorePlacementCategory tab)
    {
        if (tab == StorePlacementCategory.Tables)
        {
            for (int i = 0; i < store.PurchasedTableCount; i++)
            {
                int index = i;
                var root = store.ActiveLayout.GetTableRoot(index);
                var table = root != null ? root.GetComponentInChildren<TableSlot>() : null;
                if (table == null) continue;
                int count = root.GetComponentsInChildren<TableSlot>().Length;
                yield return new StorePlacementPanel.Row { Name = $"{count}인 테이블 {index + 1}" +
                    (store.NeedsRelocation(false, index) ? " · 재배치" : ""),
                    Icon = store.GetTableStyleIcon(index, false),
                    Key = $"table-{index}", Select = () => SelectTable(root, table, index) };
            }
            yield break;
        }
        if (tab == StorePlacementCategory.Tools)
        {
            for (int i = 0; i < store.PurchasedCookingToolCount; i++)
            {
                int index = i;
                var tool = store.GetCookingTool(index);
                var root = tool?.ToolRoot != null ? tool.ToolRoot.transform : null;
                if (!TryGetStation(root, out _, out var job, out var collider)) continue;
                yield return new StorePlacementPanel.Row { Name = tool.DisplayName +
                    (store.NeedsRelocation(true, index) ? " · 재배치" : ""),
                    Icon = GetCookingToolIcon(root), ToolName = tool.DisplayName,
                    Key = $"tool-{index}", Select = () => SelectCookingTool(root, job, collider, index) };
            }
            foreach (var testTool in store.TestCookingTools)
            {
                if (newTestTool && testTool == selectedTestTool) continue;
                var tool = store.GetCookingTool(testTool.ToolIndex);
                yield return new StorePlacementPanel.Row
                {
                    Name = tool.DisplayName + " · 테스트" + (testTool.Placed ? "" : " · 재배치"),
                    Icon = GetCookingToolIcon(tool.ToolRoot.transform),
                    ToolName = tool.DisplayName,
                    Key = testTool.SaveKey,
                    Select = () => SelectTestCookingTool(testTool)
                };
            }
            yield break;
        }
        var target = tab == StorePlacementCategory.Floors ? StoreMaterialCategory.Floor :
            tab == StorePlacementCategory.Walls ? StoreMaterialCategory.Wall : StoreMaterialCategory.Door;
        var quantities = store.GetInteriorMaterialCounts(target);
        foreach (var entry in StoreDesignMaterials.Entries)
        {
            if (entry.Category != target || entry.Sprite == null) continue;
            quantities.TryGetValue(entry, out int quantity);
            yield return new StorePlacementPanel.Row { Name = entry.Name, Icon = entry.Sprite, Quantity = quantity,
                PricePerCell = entry.PricePerCell,
                Key = "material:" + entry.Id, Select = () => SelectMaterial(entry) };
        }
    }

    private void BrowseFurnitureStyles(bool chair)
    {
        if (selectedTable == null) return;
        preview?.Hide();
        HideSeatMarkers();
        string categoryName = chair ? "의자 외형" : "테이블 외형";
        palette.ShowStyles($"{furnitureIndex + 1}번 테이블 · {categoryName}", () => GetFurnitureStyles(chair));
        palette.SetSelection("style:" + store.GetTableStyle(furnitureIndex, chair));
        SetMessage("외형을 선택하면 가게에 바로 적용됩니다.");
    }

    private void BrowseChairCounts()
    {
        if (selectedTable == null) return;
        preview?.Hide();
        int count = furnitureRoot.GetComponentsInChildren<TableSlot>().Length;
        palette.ShowStyles($"{furnitureIndex + 1}번 테이블 · 의자 수", GetChairCountRows);
        palette.SetSelection("chairs:" + count);
        SetMessage("의자 수를 선택하세요. 손님과 서빙 동선이 확보된 자리만 추가할 수 있어요.");
    }

    private IEnumerable<StorePlacementPanel.Row> GetChairCountRows()
    {
        for (int count = 1; count <= StoreTableSeating.MaxChairs; count++)
        {
            int candidate = count;
            yield return new StorePlacementPanel.Row
            {
                Name = $"의자 {candidate}개",
                Icon = store.GetTableStyleIcon(furnitureIndex, true),
                Key = "chairs:" + candidate,
                Select = () => ApplyChairCount(candidate)
            };
        }
    }

    private void ApplyChairCount(int count)
    {
        if (selectedTable == null) return;
        if (!store.TrySetTableChairCount(furnitureIndex, count, out string reason))
        {
            SetMessage(reason);
            return;
        }

        var seats = furnitureRoot.GetComponentsInChildren<TableSlot>();
        selectedTable = seats[0];
        selectedSeats = seats;
        selectionCollider = selectedTable.GetComponent<Collider2D>();
        palette.SetSelection("chairs:" + count);
        previewSeatAccess.Clear();
        var floor = store.ActiveLayout.PlacementFloor;
        foreach (var seat in seats) previewSeatAccess.Add(CanUseSeat(floor, GetCustomerSpawner(), seat));
        int usable = ShowSeatMarkers(seats, Vector3.zero, previewSeatAccess);
        RefreshRoutes();
        SetMessage($"{furnitureIndex + 1}번 테이블 · 의자 {count}개 · {usable}/{count}석 사용 가능");
    }

    private void BackToPlacement()
    {
        palette.ShowPlacementList();
        if (selectedTable != null) SelectTable(furnitureRoot, selectedTable, furnitureIndex);
    }

    private IEnumerable<StorePlacementPanel.Row> GetFurnitureStyles(bool chair)
    {
        yield return new StorePlacementPanel.Row
        {
            Name = chair ? "기본 원형 스툴" : "기본 목재 테이블",
            Icon = store.GetOriginalFurnitureIcon(furnitureIndex, chair),
            Key = "style:",
            Select = () => ApplyFurnitureStyle(chair, string.Empty)
        };
        foreach (var style in StoreFurnitureStyle.All)
            if (style.Chair == chair && style.Sprite != null)
                yield return new StorePlacementPanel.Row
                {
                    Name = style.DisplayName,
                    Icon = style.Sprite,
                    Key = "style:" + style.Id,
                    Select = () => ApplyFurnitureStyle(chair, style.Id)
                };
    }

    private void ApplyFurnitureStyle(bool chair, string id)
    {
        if (selectedTable == null || !store.SetTableStyle(furnitureIndex, chair, id)) return;
        palette.SetSelection("style:" + id);
        SetMessage($"{furnitureIndex + 1}번 테이블의 {(chair ? "의자" : "테이블")} 외형을 바꿨습니다.");
    }

    private void SelectFurniture(Transform root, Collider2D interaction, int index)
    {
        furnitureRoot = root;
        selectionCollider = interaction;
        furnitureIndex = index;
        SetMessage("놓을 바닥 칸을 클릭하세요.");
    }

    private void ClearSelection()
    {
        if (newTestTool) store.RemoveTestCookingTool(selectedTestTool);
        selectedTestTool = null;
        newTestTool = false;
        palette?.SetTestToolSelected(false);
        palette?.SetTableSelected(false);
        palette?.SetSelection(null);
        bool restoreRoutes = hoveredSeat != null || previewCell.HasValue;
        selectedTable = null;
        selectedSeats = null;
        hoveredSeat = null;
        selectionCollider = null;
        furnitureRoot = null;
        previewCell = null;
        preview?.Hide();
        routeProblem?.Hide();
        HideSeatMarkers();
        if (restoreRoutes) RefreshRoutes();
    }

    private void HideSeatMarkers()
    {
        foreach (var marker in seatMarkers) marker.Hide();
    }

    private int ShowSeatMarkers(TableSlot[] seats, Vector3 delta, List<bool> access)
    {
        HideSeatMarkers();
        if (seats == null) return 0;
        int usable = 0;
        for (int i = 0; i < seats.Length; i++)
        {
            if (i >= seatMarkers.Count)
                seatMarkers.Add(new TableAreaMarker(transform, $"StoreSeatPreview{i + 1}"));
            bool available = i < access.Count && access[i];
            if (available) usable++;
            seatMarkers[i].Show(new Bounds(seats[i].SeatPosition + delta, new Vector3(0.55f, 0.55f, 0f)),
                available ? ValidColor : InvalidColor);
        }
        return usable;
    }

    internal bool TryMoveForExpansion(Transform root, Collider2D interaction, TableSlot table, Vector3 delta)
    {
        if (!ValidateMove(root, interaction, table, delta, out _)) return false;
        root.position += delta;
        Physics2D.SyncTransforms();
        return true;
    }

    private bool ValidateMove(Transform root, Collider2D interaction, TableSlot table, Vector3 delta,
        out string reason, List<bool> seatPreview = null, bool showRoutes = false)
    {
        if (showRoutes) HideRoutes();
        var floor = store.ActiveLayout.PlacementFloor;
        Vector3 original = root.position;
        root.position = original + delta;
        Physics2D.SyncTransforms();
        try
        {
            var bounds = GetFootprint(root, interaction);
            var seats = table != null ? root.GetComponentsInChildren<TableSlot>() : null;
            if (!FitsFloor(floor, bounds) || (seats != null && System.Array.Exists(seats, seat => !OnFloor(floor, seat.SeatPosition))))
            {
                reason = "가구와 의자를 가게 바닥 안에 놓아 주세요.";
                return false;
            }
            if (store.Bedroom?.IntersectsPlacement(floor, bounds) == true ||
                (seats != null && store.Bedroom != null && System.Array.Exists(seats,
                    seat => store.Bedroom.ReservesCell(floor.WorldToCell(seat.SeatPosition)))))
            {
                reason = "침실과 침실 입구는 비워 주세요.";
                return false;
            }
            if (HasObstacle(root, Physics2D.OverlapBoxAll(bounds.center, (Vector2)bounds.size - Vector2.one * 0.06f, 0),
                    includeInteractables: true) ||
                (seats != null && System.Array.Exists(seats, seat => HasObstacle(null, Physics2D.OverlapCircleAll(seat.SeatPosition, 0.32f), true))) ||
                (seats != null && HasOverlappingChairs(seats)) ||
                IntersectsDoorway(floor, bounds))
            {
                reason = "가구나 의자가 다른 물건, 벽 또는 문과 겹칩니다.";
                return false;
            }
            if (seats != null && seatPreview != null)
            {
                var spawner = GetCustomerSpawner();
                foreach (var seat in seats) seatPreview.Add(CanUseSeat(floor, spawner, seat));
            }
            return ValidateLayoutAccess(out reason, showRoutes);
        }
        finally
        {
            root.position = original;
            Physics2D.SyncTransforms();
        }
    }

    internal bool ValidateChairLayout(Transform table, out string reason)
    {
        var seats = table.GetComponentsInChildren<TableSlot>();
        var floor = store.ActiveLayout.PlacementFloor;
        var spawner = GetCustomerSpawner();
        if (HasOverlappingChairs(seats))
        {
            reason = "다른 테이블의 의자와 겹칩니다. 먼저 테이블을 옮겨 주세요.";
            return false;
        }

        foreach (var seat in seats)
        {
            if (CanUseSeat(floor, spawner, seat)) continue;
            reason = "모든 의자에 앉고 서빙할 수 있는 공간을 남겨 주세요.";
            return false;
        }

        return ValidateLayoutAccess(out reason);
    }

    private bool HasOverlappingChairs(TableSlot[] seats)
    {
        var all = store.GetAvailableTableSlots();
        foreach (var seat in seats)
            foreach (var other in all)
                if (other != seat && Vector2.SqrMagnitude((Vector2)(seat.SeatPosition - other.SeatPosition)) < 0.65f * 0.65f)
                    return true;
        return false;
    }

    private bool TryPaintCell(Vector3Int cell, Brush tool, bool commit, out string reason, bool showRoutes)
    {
        var after = store.GetInteriorCell(cell);
        switch (tool)
        {
            case Brush.Floor:
                after.hallFloor = after.kitchenFloor = false;
                after.floorMaterial = material.Id;
                break;
            case Brush.Wall:
                after.partition = StorePartition.Wall;
                after.partitionMaterial = material.Id;
                break;
            case Brush.Door:
                after.partition = StorePartition.Door;
                after.partitionMaterial = material.Id;
                break;
            case Brush.Erase:
                after.hallFloor = after.kitchenFloor = false;
                after.floorMaterial = null;
                after.partition = StorePartition.None;
                after.partitionMaterial = null;
                break;
            default: reason = "편집 도구를 선택해 주세요."; return false;
        }
        int price = 0;
        if ((tool == Brush.Floor || tool == Brush.Wall) && store.CanEditInteriorCell(cell))
        {
            var before = store.GetInteriorCell(cell);
            var previous = StoreDesignMaterials.Resolve(before, material.Category);
            if (previous == material || (tool == Brush.Floor && previous == null &&
                string.IsNullOrEmpty(before.floorMaterial) &&
                store.ActiveLayout.PlacementFloor.GetSprite(cell) == material.Sprite))
            {
                reason = "이미 같은 재료가 배치되어 있습니다.";
                return true;
            }
            price = material.PricePerCell;
        }
        return TryApplyTile(after, commit, price, out reason, showRoutes);
    }

    internal bool TryApplyInteriorTile(SavedStoreTile after, bool commit, out string reason) =>
        TryApplyTile(after, commit, 0, out reason);

    private bool TryApplyTile(SavedStoreTile after, bool commit, int price, out string reason, bool showRoutes = false)
    {
        var cell = after.cell;
        var floor = store.ActiveLayout.PlacementFloor;
        if (!store.CanEditInteriorCell(cell))
        { reason = "현재 증축 단계의 가게 바닥 안에서 편집하세요."; return false; }
        var before = store.GetInteriorCell(cell);
        if (before.Equals(after))
        { reason = string.Empty; return true; }

        if (after.partition != before.partition && after.partition != StorePartition.None)
        {
            var center = floor.GetCellCenterWorld(cell);
            var footprint = (Vector2)floor.cellSize - Vector2.one * 0.06f;
            foreach (var collider in Physics2D.OverlapBoxAll(center, footprint, 0))
            {
                if (before.partition == StorePartition.Wall && collider.name == "Edited Interior Walls") continue;
                if (!collider.isTrigger || collider.GetComponentInParent<IInteractable>() != null)
                {
                    reason = "가구나 플레이어가 있는 칸은 비워 주세요.";
                    return false;
                }
            }
            foreach (var table in store.GetAvailableTableSlots())
                if (floor.WorldToCell(table.SeatPosition) == cell)
                {
                    reason = "손님이 앉는 칸은 비워 주세요.";
                    return false;
                }
        }

        var money = MoneyManager.Instance;
        if (price > 0 && (money == null || !money.CanAfford(price)))
        {
            reason = $"소지금이 부족합니다. 이 칸을 배치하려면 {price:N0}원이 필요합니다.";
            return false;
        }

        bool changesAccess = after.partition == StorePartition.Wall && before.partition != StorePartition.Wall;
        if (changesAccess)
        {
            store.DrawInteriorCell(after);
            Physics2D.SyncTransforms();
            try
            {
                if (!ValidateLayoutAccess(out reason, showRoutes)) return false;
            }
            finally
            {
                store.DrawInteriorCell(before);
                Physics2D.SyncTransforms();
            }
        }

        if (commit)
        {
            if (price > 0 && !money.TrySpendMoney(price))
            {
                reason = $"소지금이 부족합니다. 이 칸을 배치하려면 {price:N0}원이 필요합니다.";
                return false;
            }
            store.DrawInteriorCell(after);
            if (changesAccess) Physics2D.SyncTransforms();
            store.RecordInteriorCell(after);
            InvalidateSeatAccess();
        }
        reason = price > 0
            ? commit ? $"{price:N0}원에 구매해 배치했습니다." : $"좌클릭: {price:N0}원에 구매 및 배치   ·   우클릭: 선택 취소"
            : string.Empty;
        return true;
    }

    private bool CheckLayoutAccess(out string reason, out Vector2? problem, List<List<Vector2>> customerRoutes,
        List<List<Vector2>> playerRoutes)
    {
        problem = null;
        var floor = store.ActiveLayout.PlacementFloor;
        var spawner = GetCustomerSpawner();
        Vector2 entrance = StoreEntrance(floor, spawner);
        Vector2 player = Manager.Instance != null && Manager.Instance.player != null
            ? (Vector2)Manager.Instance.player.transform.position : entrance;
        if (!OnFloor(floor, player)) player = entrance;

        if (!AddPlayerPath(entrance, player, playerRoutes))
        {
            reason = "플레이어가 출입구로 가는 길이 막혀요.";
            problem = entrance;
            return false;
        }
        if (TriggerTeleport.StoreExitEntrance is Vector2 exit && OnFloor(floor, exit) &&
            !AddPlayerPath(entrance, exit, playerRoutes))
        {
            reason = "플레이어가 출구로 가는 길이 막혀요.";
            problem = exit;
            return false;
        }
        if (store.Bedroom != null && !AddPlayerPath(entrance, store.Bedroom.ApproachPoint, playerRoutes))
        {
            reason = "침실 입구로 가는 길이 막혀요.";
            problem = store.Bedroom.ApproachPoint;
            return false;
        }
        if (spawner != null && !spawner.TryFindQueuePathsForPlacement(customerRoutes, out problem))
        {
            reason = "손님의 대기 자리 또는 출구로 가는 길이 막혀요.";
            return false;
        }
        for (int i = 0; i < store.PurchasedTableCount; i++)
        {
            var root = store.ActiveLayout.GetTableRoot(i);
            if (root == null) continue;
            var seats = root.GetComponentsInChildren<TableSlot>();
            if (seats.Length == 0) continue;
            bool usable = false;
            SeatAccess failure = SeatAccess.Blocked;
            var failedSeat = seats[0];
            foreach (var seat in seats)
            {
                var access = CheckSeatAccess(floor, spawner, seat, customerRoutes);
                if (access == SeatAccess.Open)
                {
                    usable = true;
                    if (customerRoutes == null) break;
                }
                else if (failure == SeatAccess.Blocked && access != SeatAccess.Blocked)
                {
                    failure = access;
                    failedSeat = seat;
                }
            }
            if (usable) continue;
            reason = $"{i + 1}번 테이블 · {SeatAccessMessage(failure)}";
            problem = failedSeat.SeatPosition;
            return false;
        }

        foreach (var tool in ActiveCookingTools())
        {
            var bounds = GetFootprint(tool.Root, tool.Interaction);
            Vector2 anchor = tool.Station.transform.position;
            float reach = tool.Job.InteractionDistance;
            if (!CanReachInteraction(floor, bounds, entrance, anchor, reach,
                point => Vector2.Distance(point, anchor) <= reach, playerRoutes))
            {
                reason = $"{tool.Name}에 접근해서 조리할 수 있는 공간이 필요합니다.";
                problem = anchor;
                return false;
            }
        }
        reason = string.Empty;
        return true;
    }

    private IEnumerable<(Transform Root, Component Station, ICookingJobStation Job, Collider2D Interaction, string Name)>
        ActiveCookingTools()
    {
        for (int i = 0; i < store.PurchasedCookingToolCount; i++)
        {
            var tool = store.GetCookingTool(i);
            var root = tool?.ToolRoot != null ? tool.ToolRoot.transform : null;
            if (TryGetStation(root, out var station, out var job, out var interaction))
                yield return (root, station, job, interaction, tool.DisplayName);
        }
        foreach (var tool in store.TestCookingTools)
            if (tool.Root.gameObject.activeInHierarchy)
                yield return (tool.Root, tool.Component, tool.Station, tool.Interaction, store.GetCookingTool(tool.ToolIndex).DisplayName);
    }

    private CustomerSpawner GetCustomerSpawner()
    {
        if (customerSpawner == null) customerSpawner = FindAnyObjectByType<CustomerSpawner>();
        return customerSpawner;
    }

    internal bool IsSeatOpenForService(TableSlot seat)
    {
        if (!TavernUiTheme.Active || store?.ActiveLayout?.PlacementFloor == null) return true;
        if (!seatAccess.TryGetValue(seat, out bool usable))
        {
            usable = CanUseSeat(store.ActiveLayout.PlacementFloor, GetCustomerSpawner(), seat);
            seatAccess.Add(seat, usable);
        }
        return usable;
    }

    private static bool CanUseSeat(Tilemap floor, CustomerSpawner spawner, TableSlot seat) =>
        CheckSeatAccess(floor, spawner, seat) == SeatAccess.Open;

    private static SeatAccess CheckSeatAccess(Tilemap floor, CustomerSpawner spawner, TableSlot seat,
        List<List<Vector2>> customerRoutes = null, List<List<Vector2>> servingRoutes = null, Vector2? servingStart = null)
    {
        if (floor == null || spawner == null || !OnFloor(floor, seat.SeatPosition) ||
            HasObstacle(null, Physics2D.OverlapCircleAll(seat.SeatPosition, 0.26f), true))
            return SeatAccess.Blocked;

        var interaction = seat.GetComponent<Collider2D>();
        var bounds = interaction.bounds;
        float reach = Manager.Instance != null ? Manager.Instance.interactDistance : 0f;
        var servingPath = servingRoutes != null ? new List<List<Vector2>>() : null;
        if (!CanReachInteraction(floor, bounds, servingStart ?? StoreEntrance(floor, spawner), bounds.center,
            Mathf.Max(bounds.extents.x, bounds.extents.y) + reach,
            point => Vector2.Distance(point, interaction.ClosestPoint(point)) <= reach, servingPath))
            return SeatAccess.ServingBlocked;
        if (!spawner.CanReachSeatForPlacement(seat.SeatPosition, customerRoutes))
            return SeatAccess.CustomerBlocked;

        if (servingPath != null) servingRoutes.AddRange(servingPath);
        return SeatAccess.Open;
    }

    private static string SeatAccessMessage(SeatAccess access) => access switch
    {
        SeatAccess.ServingBlocked => "서빙할 길이 막혀요.",
        SeatAccess.CustomerBlocked => "손님이 좌석에 오갈 길이 막혀요.",
        _ => "사용할 수 있는 좌석을 하나 이상 남겨 주세요."
    };

    private static Vector2 StoreEntrance(Tilemap floor, CustomerSpawner spawner)
    {
        if (CLickTeleport.StoreArrival is Vector2 arrival && OnFloor(floor, arrival)) return arrival;
        if (spawner != null) return spawner.PlacementOrigin;
        if (Manager.Instance != null && Manager.Instance.player != null)
            return Manager.Instance.player.transform.position;
        return floor.GetCellCenterWorld(floor.cellBounds.min);
    }

    private static bool AddPlayerPath(Vector2 start, Vector2 target, List<List<Vector2>> routes)
    {
        if (!CustomerGridPathfinder2D.TryFindPlayerPath(start, target, out var path)) return false;
        routes?.Add(path);
        return true;
    }

    internal static bool TryGetStation(Transform root, out Component station, out ICookingJobStation job,
        out Collider2D interaction, bool includeInactive = false)
    {
        if (root != null && (includeInactive || root.gameObject.activeInHierarchy))
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(includeInactive))
                if (component is ICookingJobStation candidate && component.TryGetComponent(out Collider2D collider))
                {
                    station = component;
                    job = candidate;
                    interaction = collider;
                    return true;
                }
        station = null;
        job = null;
        interaction = null;
        return false;
    }

    private bool IntersectsDoorway(Tilemap floor, Bounds bounds)
    {
        var inset = new Vector3(0.06f, 0.06f);
        var minimum = floor.WorldToCell(bounds.min + inset);
        var maximum = floor.WorldToCell(bounds.max - inset);
        for (int y = minimum.y; y <= maximum.y; y++)
            for (int x = minimum.x; x <= maximum.x; x++)
                if (store.GetInteriorCell(new Vector3Int(x, y, 0)).partition == StorePartition.Door) return true;
        return false;
    }

    private static bool FitsFloor(Tilemap floor, Bounds bounds)
    {
        var inset = new Vector3(0.06f, 0.06f);
        return OnFloor(floor, bounds.min + inset) && OnFloor(floor, bounds.max - inset) &&
            OnFloor(floor, new Vector3(bounds.min.x + inset.x, bounds.max.y - inset.y)) &&
            OnFloor(floor, new Vector3(bounds.max.x - inset.x, bounds.min.y + inset.y));
    }

    private static bool CanReachInteraction(Tilemap floor, Bounds bounds, Vector2 player, Vector2 anchor,
        float reach, System.Predicate<Vector2> inRange, List<List<Vector2>> playerRoutes)
    {
        const float margin = 0.55f;
        Vector2 center = bounds.center;
        var candidates = new[]
        {
            center + Vector2.right * (bounds.extents.x + margin),
            center + Vector2.left * (bounds.extents.x + margin),
            center + Vector2.up * (bounds.extents.y + margin),
            center + Vector2.down * (bounds.extents.y + margin)
        };
        foreach (var candidate in candidates)
            if (CanStandAt(candidate)) return true;

        // Furniture can leave access diagonally between two adjacent worktops.
        const float step = 0.25f;
        int samples = Mathf.CeilToInt(reach / step);
        for (int y = -samples; y <= samples; y++)
            for (int x = -samples; x <= samples; x++)
                if (CanStandAt(anchor + new Vector2(x * step, y * step))) return true;
        return false;

        bool CanStandAt(Vector2 candidate) => inRange(candidate) && OnFloor(floor, candidate) &&
            !HasObstacle(null, Physics2D.OverlapCircleAll(candidate, 0.30f), true) &&
            AddPlayerPath(player, candidate, playerRoutes);
    }

    private static bool HasObstacle(Transform ignoredRoot, Collider2D[] colliders, bool ignoreCharacters = false, bool includeInteractables = false)
    {
        foreach (var collider in colliders)
        {
            if (ignoredRoot != null && collider.transform.IsChildOf(ignoredRoot)) continue;
            if (ignoreCharacters && (collider.GetComponentInParent<PlayerController>() != null ||
                collider.GetComponentInParent<CustomerNPC>() != null)) continue;
            if (!collider.isTrigger || (includeInteractables && collider.GetComponentInParent<IInteractable>() != null))
                return true;
        }
        return false;
    }

    private static Bounds GetFootprint(Transform root, Collider2D interaction)
    {
        Bounds? bounds = null;
        foreach (var collider in root.GetComponentsInChildren<Collider2D>())
        {
            if (collider.isTrigger || !collider.enabled) continue;
            if (!bounds.HasValue) bounds = collider.bounds;
            else
            {
                var combined = bounds.Value;
                combined.Encapsulate(collider.bounds);
                bounds = combined;
            }
        }
        return bounds ?? interaction.bounds;
    }

    private static bool OnFloor(Tilemap floor, Vector3 position) => floor.HasTile(floor.WorldToCell(position));

    private void OnServeRejected(TableSlot slot, string reason)
    {
        if (!IsOpen && TavernUiTheme.Active) ShowToast(reason);
    }

    private void ShowToast(string text)
    {
        SetMessage(text);
        toastUntil = Time.unscaledTime + 2f;
    }

    private void SetMessage(string text)
    {
        if (message == null)
        {
            var hud = new GameObject("StorePlacementHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            hud.transform.SetParent(transform, false);
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 140;
            var scaler = hud.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 800);

            var frame = new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            frame.transform.SetParent(hud.transform, false);
            var rect = frame.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, -20);
            rect.sizeDelta = new Vector2(770, 55);
            frame.color = TavernUiTheme.Shade;
            frame.raycastTarget = false;
            TavernUiTheme.SkinDark(frame);

            message = new GameObject("Message", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            message.transform.SetParent(rect, false);
            message.rectTransform.anchorMin = Vector2.zero;
            message.rectTransform.anchorMax = Vector2.one;
            message.rectTransform.offsetMin = new Vector2(12, 4);
            message.rectTransform.offsetMax = new Vector2(-12, -4);
            var stats = FindAnyObjectByType<PlayerStatsWindow>();
            var sample = stats != null ? stats.GetComponentInChildren<Text>(true) : null;
            message.font = GameFonts.Resolve(sample != null ? sample.font : null);
            message.fontSize = 19;
            message.color = TavernUiTheme.Cream;
            message.alignment = TextAnchor.MiddleCenter;
            message.raycastTarget = false;
            palette = new StorePlacementPanel(hud.transform, message.font, GetRows, SelectCategory, SelectEraser, Close,
                BrowseFurnitureStyles, BrowseChairCounts, BackToPlacement, BrowseTestCookingTools, RemoveSelectedTestCookingTool,
                SetRouteView, ToggleRouteCrossings);
        }
        ((RectTransform)message.transform.parent).anchoredPosition = new Vector2(IsOpen ? 155 : 0, -20);
        message.transform.parent.gameObject.SetActive(true);
        message.text = text;
    }

    private void CreateServingCounter(bool forStaff = false)
    {
        var stove = forStaff ? null : FindAnyObjectByType<Stove>(FindObjectsInactive.Include);
        var sprite = Resources.Load<Sprite>("TavernUI/ServingCounter");
        if (sprite == null || (!forStaff && stove == null)) return;
        var root = new GameObject(forStaff ? "직원 전달대" : "서빙대");
        root.transform.SetParent(transform, false);
        if (stove != null) root.transform.position = stove.transform.position + new Vector3(-1.1f, 1.05f, 0);
        if (forStaff) root.transform.localScale = Vector3.one * .8f;
        root.layer = LayerMask.NameToLayer("Interactable");
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 5;
        var trigger = root.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = new Vector2(1.2f, 0.85f);

        var item = new GameObject("ItemVisual", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        item.transform.SetParent(root.transform, false);
        item.transform.localPosition = Vector3.up * 0.22f;
        item.sortingOrder = 6;
        ServingCounter = root.AddComponent<TableSlot>();
        ServingCounter.ConfigureServingCounter(item);
    }
}
