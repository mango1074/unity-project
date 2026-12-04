using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Save/Asset Catalog")]
public sealed class SaveAssetCatalog : ScriptableObject
{
    [Serializable]
    public struct Entry { public string id; public Item item; }
    [SerializeField] private Entry[] entries = Array.Empty<Entry>();
    internal IReadOnlyList<Entry> Entries => entries;
    private Dictionary<string, Item> byId;
    private Dictionary<Item, string> byItem;

    private void Build()
    {
        if (byId != null) return;
        byId = new Dictionary<string, Item>();
        byItem = new Dictionary<Item, string>();
        foreach (Entry entry in entries)
            if (entry.item != null && !string.IsNullOrEmpty(entry.id))
            {
                byId[entry.id] = entry.item;
                byItem[entry.item] = entry.id;
            }
    }

    public Item Resolve(string id)
    {
        Build();
        if (string.IsNullOrEmpty(id)) return null;
        if (byId.TryGetValue(id, out Item item)) return item;
        const string marker = ":enhancement:";
        int split = id.LastIndexOf(marker, StringComparison.Ordinal);
        if (split <= 0 || !int.TryParse(id.Substring(split + marker.Length), out int level) ||
            level < 1 || level > EquipmentEnhancement.MaxLevel ||
            !byId.TryGetValue(id.Substring(0, split), out var basis) || basis.itemType != ItemType.Equipment)
            return null;
        return EquipmentEnhancement.Get(basis, level);
    }

    public string GetId(Item item)
    {
        if (item == null) return null;
        Build();
        if (EquipmentEnhancement.Level(item) > 0)
            return GetId(EquipmentEnhancement.BaseItem(item)) + ":enhancement:" + EquipmentEnhancement.Level(item);
        if (byItem.TryGetValue(item, out string id)) return id;
        throw new InvalidOperationException(item.name + "이 저장용 아이템 목록에 없습니다. Tools/Save/Refresh Item Catalog를 실행하세요.");
    }

#if UNITY_EDITOR
    public const string EditorAssetPath = "Assets/Save/SaveItemCatalog.asset";

    public void SetEntries(Entry[] value)
    {
        entries = value;
        byId = null;
        byItem = null;
    }
#endif
}
