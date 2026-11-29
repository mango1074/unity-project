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
        return !string.IsNullOrEmpty(id) && byId.TryGetValue(id, out Item item) ? item : null;
    }

    public string GetId(Item item)
    {
        if (item == null) return null;
        Build();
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
