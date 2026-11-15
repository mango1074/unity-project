using System.Collections.Generic;
using UnityEngine;

public enum StoreMaterialCategory { Floor, Wall, Door }

[CreateAssetMenu(menuName = "Management/Store Design Material")]
public sealed class StoreDesignMaterial : ScriptableObject
{
    [SerializeField] private string id;
    [SerializeField] private string displayName;
    [SerializeField] private StoreMaterialCategory category;
    [SerializeField] private Sprite sprite;
    [Tooltip("-1이면 기본 단가를 사용합니다.")]
    [Min(-1)] [SerializeField] private int pricePerCell = -1;

    internal string Id => id;
    internal string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
    internal StoreMaterialCategory Category => category;
    internal Sprite Sprite => sprite;
    internal int PricePerCell => pricePerCell;
}

internal static class StoreDesignMaterials
{
    internal const string Hall = "hall-wood";
    internal const string Kitchen = "kitchen-stone";
    internal const string Wall = "wood-wall";
    internal const string Door = "wood-door";

    internal sealed class Entry
    {
        internal string Id { get; }
        internal string Name { get; }
        internal StoreMaterialCategory Category { get; }
        internal Sprite Sprite { get; }
        internal int PricePerCell { get; }

        internal Entry(string id, string name, StoreMaterialCategory category, Sprite sprite, int price = -1)
        {
            Id = id; Name = name; Category = category; Sprite = sprite;
            PricePerCell = category == StoreMaterialCategory.Door ? 0 :
                price >= 0 ? price : (category == StoreMaterialCategory.Wall ? 40 : 20);
        }
    }

    private static List<Entry> entries;
    internal static IReadOnlyList<Entry> Entries
    {
        get
        {
            if (entries == null) Load();
            return entries;
        }
    }

    internal static Entry Find(string id, StoreMaterialCategory category)
    {
        foreach (var entry in Entries)
            if (entry.Id == id && entry.Category == category) return entry;
        return null;
    }

    internal static Entry Resolve(SavedStoreTile tile, StoreMaterialCategory category)
    {
        switch (category)
        {
            case StoreMaterialCategory.Floor:
                string floor = !string.IsNullOrEmpty(tile.floorMaterial) ? tile.floorMaterial :
                    tile.kitchenFloor ? Kitchen : tile.hallFloor ? Hall : null;
                return Find(floor, category);
            case StoreMaterialCategory.Wall when tile.partition == StorePartition.Wall:
                return Find(tile.partitionMaterial, category) ?? Find(Wall, category);
            case StoreMaterialCategory.Door when tile.partition == StorePartition.Door:
                return Find(tile.partitionMaterial, category) ?? Find(Door, category);
            default:
                return null;
        }
    }

    private static void Load()
    {
        entries = new List<Entry>
        {
            BuiltIn(Hall, "나무 홀 바닥", StoreMaterialCategory.Floor, "HallFloor"),
            BuiltIn(Kitchen, "회색 석재 바닥", StoreMaterialCategory.Floor, "KitchenFloor"),
            BuiltIn(Wall, "나무 칸막이", StoreMaterialCategory.Wall, "InteriorWall"),
            BuiltIn(Door, "나무 문턱", StoreMaterialCategory.Door, "Doorway")
        };
        var ids = new HashSet<string> { Hall, Kitchen, Wall, Door };
        foreach (var material in Resources.LoadAll<StoreDesignMaterial>("StoreDesign"))
        {
            if (material == null || string.IsNullOrWhiteSpace(material.Id) || material.Id.Length > 80 ||
                material.Sprite == null || !ids.Add(material.Id)) continue;
            entries.Add(new Entry(material.Id, material.DisplayName, material.Category, material.Sprite, material.PricePerCell));
        }
    }

    private static Entry BuiltIn(string id, string name, StoreMaterialCategory category, string resource) =>
        new Entry(id, name, category, Resources.Load<Sprite>("StoreDesign/" + resource));
}
