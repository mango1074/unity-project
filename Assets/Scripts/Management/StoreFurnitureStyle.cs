using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

[CreateAssetMenu(menuName = "Management/Store Furniture Style")]
public sealed class StoreFurnitureStyle : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [SerializeField] private bool chair;
    [SerializeField] private Sprite sprite;

    internal string Id => id;
    internal string DisplayName => displayName;
    internal bool Chair => chair;
    internal Sprite Sprite => sprite;

    private static StoreFurnitureStyle[] styles;
    internal static IReadOnlyList<StoreFurnitureStyle> All =>
        styles ??= Resources.LoadAll<StoreFurnitureStyle>("StoreFurniture");

    internal static StoreFurnitureStyle Find(string id, bool chair)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var style in All)
            if (style.Id == id && style.Chair == chair && style.Sprite != null) return style;
        return null;
    }
}

[Serializable]
public struct SavedTableStyle
{
    public int index;
    public string tableStyle;
    public string chairStyle;
    public int chairCount;
}

internal sealed class StoreTableAppearance
{
    private const string ChairSprite = "unity_full_tilepalette_v2_2937";
    private readonly Tilemap map;
    private readonly TilemapRenderer originalRenderer;
    private readonly List<(Vector3Int Cell, TileBase Tile)> table = new List<(Vector3Int, TileBase)>();
    private readonly List<(Vector3Int Cell, TileBase Tile)> chairs = new List<(Vector3Int, TileBase)>();
    private readonly List<SpriteRenderer> chairRenderers = new List<SpriteRenderer>();
    private SpriteRenderer tableRenderer;
    private Vector3 tableCenter;
    internal StoreTableSeating Seating { get; }

    internal StoreTableAppearance(Transform root)
    {
        Seating = new StoreTableSeating(root);
        map = root.GetComponentInChildren<Tilemap>(true);
        if (map == null) return;
        originalRenderer = map.GetComponent<TilemapRenderer>();
        foreach (var cell in map.cellBounds.allPositionsWithin)
        {
            var tile = map.GetTile(cell);
            if (tile == null) continue;
            if (map.GetSprite(cell)?.name == ChairSprite) chairs.Add((cell, tile));
            else
            {
                table.Add((cell, tile));
                tableCenter += map.GetCellCenterWorld(cell);
            }
        }
        if (table.Count > 0) tableCenter = map.transform.InverseTransformPoint(tableCenter / table.Count);
    }

    internal Sprite OriginalChairIcon => chairs.Count > 0 && chairs[0].Tile is Tile tile ? tile.sprite : null;
    internal Sprite OriginalTableIcon => table.Count > 0 && table[0].Tile is Tile tile ? tile.sprite : null;

    internal void Apply(Sprite tableSprite, Sprite chairSprite, int chairCount)
    {
        Seating.Apply(chairCount);
        if (map == null || originalRenderer == null || table.Count == 0) return;
        foreach (var entry in table) map.SetTile(entry.Cell, tableSprite == null ? entry.Tile : null);

        bool customized = Seating.IsCustomized;
        foreach (var entry in chairs)
            map.SetTile(entry.Cell, customized || chairSprite != null ? null : entry.Tile);

        if (tableSprite != null && tableRenderer == null)
            tableRenderer = CreateRenderer("Table Style", tableCenter);
        SetSprite(tableRenderer, tableSprite);

        int visibleChairs = customized ? Seating.Count : chairs.Count;
        var sprite = customized ? chairSprite ?? OriginalChairIcon : chairSprite;
        for (int i = 0; i < visibleChairs && sprite != null; i++)
        {
            var world = customized ? Seating.SeatPosition(i) : map.GetCellCenterWorld(chairs[i].Cell);
            var local = map.transform.InverseTransformPoint(world);
            if (i >= chairRenderers.Count) chairRenderers.Add(CreateRenderer($"Chair Style {i + 1}", local));
            chairRenderers[i].transform.localPosition = local;
            SetSprite(chairRenderers[i], sprite);
        }
        int used = sprite != null ? visibleChairs : 0;
        for (int i = used; i < chairRenderers.Count; i++) SetSprite(chairRenderers[i], null);
    }

    private SpriteRenderer CreateRenderer(string name, Vector3 localPosition)
    {
        var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.transform.SetParent(map.transform, false);
        renderer.transform.localPosition = localPosition;
        renderer.sortingLayerID = originalRenderer.sortingLayerID;
        renderer.sortingOrder = originalRenderer.sortingOrder;
        return renderer;
    }

    private static void SetSprite(SpriteRenderer renderer, Sprite sprite)
    {
        if (renderer == null) return;
        renderer.sprite = sprite;
        renderer.enabled = sprite != null;
    }
}

public partial class StoreExpansionManager
{
    private readonly Dictionary<int, SavedTableStyle> tableStyles = new Dictionary<int, SavedTableStyle>();
    private readonly Dictionary<int, StoreTableAppearance> tableAppearances = new Dictionary<int, StoreTableAppearance>();
    private StoreStageLayout appearanceLayout;

    internal string GetTableStyle(int index, bool chair)
    {
        if (!tableStyles.TryGetValue(index, out var saved)) return string.Empty;
        var id = chair ? saved.chairStyle : saved.tableStyle;
        return StoreFurnitureStyle.Find(id, chair)?.Id ?? string.Empty;
    }

    internal Sprite GetTableStyleIcon(int index, bool chair)
    {
        var current = StoreFurnitureStyle.Find(GetTableStyle(index, chair), chair);
        if (current != null) return current.Sprite;
        return GetOriginalFurnitureIcon(index, chair);
    }

    internal Sprite GetOriginalFurnitureIcon(int index, bool chair)
    {
        var appearance = GetTableAppearance(index);
        return chair ? appearance?.OriginalChairIcon :
            Resources.Load<Sprite>("StoreFurniture/OriginalWoodTableIcon") ?? appearance?.OriginalTableIcon;
    }

    internal bool SetTableStyle(int index, bool chair, string id)
    {
        if (index < 0 || index >= purchasedTableCount ||
            (!string.IsNullOrEmpty(id) && StoreFurnitureStyle.Find(id, chair) == null)) return false;
        var appearance = GetTableAppearance(index);
        if (appearance == null) return false;
        tableStyles.TryGetValue(index, out var saved);
        saved.index = index;
        if (chair) saved.chairStyle = id;
        else saved.tableStyle = id;
        RecordTableStyle(saved);
        ApplyTableStyle(appearance, saved);
        return true;
    }

    internal bool TrySetTableChairCount(int index, int count, out string reason)
    {
        var appearance = index >= 0 && index < purchasedTableCount ? GetTableAppearance(index) : null;
        if (appearance == null || PlacementMode == null)
        {
            reason = "구매한 테이블을 먼저 선택하세요.";
            return false;
        }
        if (!appearance.Seating.CanChangeTo(count, out reason)) return false;
        if (appearance.Seating.Count == count) return true;

        tableStyles.TryGetValue(index, out var previous);
        var next = previous;
        next.index = index;
        next.chairCount = count == appearance.Seating.DefaultCount ? 0 : count;
        ApplyTableStyle(appearance, next);
        Physics2D.SyncTransforms();
        if (!PlacementMode.ValidateChairLayout(activeLayout.GetTableRoot(index), out reason))
        {
            ApplyTableStyle(appearance, previous);
            Physics2D.SyncTransforms();
            return false;
        }

        RecordTableStyle(next);
        StateChanged?.Invoke();
        return true;
    }

    private void RecordTableStyle(SavedTableStyle style)
    {
        if (style.chairCount == 0 && string.IsNullOrEmpty(style.tableStyle) && string.IsNullOrEmpty(style.chairStyle))
            tableStyles.Remove(style.index);
        else
            tableStyles[style.index] = style;
    }

    private StoreTableAppearance GetTableAppearance(int index)
    {
        if (appearanceLayout != activeLayout)
        {
            tableAppearances.Clear();
            appearanceLayout = activeLayout;
        }
        if (!tableAppearances.TryGetValue(index, out var appearance))
        {
            var root = activeLayout?.GetTableRoot(index);
            if (root == null || !root.gameObject.activeInHierarchy) return null;
            appearance = new StoreTableAppearance(root);
            tableAppearances.Add(index, appearance);
        }
        return appearance;
    }

    internal List<SavedTableStyle> CaptureTableStyles() => new List<SavedTableStyle>(tableStyles.Values);

    internal static bool CanRestoreTableStyles(List<SavedTableStyle> styles, int purchasedTables)
    {
        if (styles == null) return true;
        var indices = new HashSet<int>();
        foreach (var style in styles)
            if (style.index < 0 || style.index >= purchasedTables || !indices.Add(style.index) ||
                style.chairCount < 0 || style.chairCount > StoreTableSeating.MaxChairs ||
                (style.tableStyle?.Length ?? 0) > 80 || (style.chairStyle?.Length ?? 0) > 80) return false;
        return true;
    }

    internal void RestoreTableStyles(List<SavedTableStyle> styles)
    {
        tableStyles.Clear();
        if (styles != null)
            foreach (var style in styles) tableStyles[style.index] = style;
        ApplyTableStyles(resetMissing: true);
    }

    private void ApplyTableStyles(bool resetMissing = false)
    {
        for (int index = 0; index < purchasedTableCount; index++)
        {
            bool hasStyle = tableStyles.TryGetValue(index, out var style);
            if (!hasStyle && !resetMissing) continue;
            var appearance = GetTableAppearance(index);
            if (appearance != null) ApplyTableStyle(appearance, style);
        }
    }

    private static void ApplyTableStyle(StoreTableAppearance appearance, SavedTableStyle style)
    {
        appearance.Apply(StoreFurnitureStyle.Find(style.tableStyle, false)?.Sprite,
            StoreFurnitureStyle.Find(style.chairStyle, true)?.Sprite, style.chairCount);
    }
}
