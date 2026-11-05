using System;
using System.Collections.Generic;

[Serializable]
public sealed class SavedChest
{
    public string id;
    public bool starterEquipmentGranted;
    public List<SavedItem> items = new List<SavedItem>();
}

public sealed partial class GameSaveManager
{
    private Dictionary<string, StorageChest> StorageRegistry()
    {
        var result = new Dictionary<string, StorageChest>();
        foreach (var chest in FindObjectsByType<StorageChest>(UnityEngine.FindObjectsInactive.Include, UnityEngine.FindObjectsSortMode.None))
        {
            Require(!string.IsNullOrWhiteSpace(chest.StorageId) && chest.StorageId.Length <= 128 && !result.ContainsKey(chest.StorageId),
                "보관 상자의 저장 ID가 없거나 중복됩니다.");
            result.Add(chest.StorageId, chest);
        }
        return result;
    }

    private List<SavedChest> CaptureStorageChests()
    {
        var result = new List<SavedChest>();
        foreach (var pair in StorageRegistry())
        {
            var saved = new SavedChest { id = pair.Key, starterEquipmentGranted = pair.Value.StarterEquipmentGranted };
            foreach (var slot in pair.Value.Items)
                saved.items.Add(Pack(slot.item, slot.dishGrade, slot.priceAdjustment, slot.count));
            result.Add(saved);
        }
        return result;
    }

    private void ValidateStorageChests(List<SavedChest> saved)
    {
        var registry = StorageRegistry();
        if (saved == null) return; // Existing saves have no chest records.
        Require(saved.Count <= registry.Count, "저장된 보관 상자 목록이 변경되었습니다.");
        var ids = new HashSet<string>();
        foreach (var chest in saved)
        {
            Require(chest != null && !string.IsNullOrEmpty(chest.id) && ids.Add(chest.id) && registry.ContainsKey(chest.id),
                "보관 상자를 찾을 수 없거나 저장 ID가 중복됩니다.");
            Require(chest.items != null && chest.items.Count <= registry[chest.id].Capacity, "상자 보관 칸 수를 초과했습니다.");
            var stacks = new HashSet<string>();
            foreach (var slot in chest.items)
            {
                ValidateItem(slot);
                var item = itemCatalog.Resolve(slot.id);
                Require(slot.grade == DishGradeUtility.NormalizeForItem(item, slot.grade) &&
                    stacks.Add(slot.id + "|" + (int)slot.grade + "|" + slot.adjustment), "상자의 아이템 등급 또는 묶음 정보가 올바르지 않습니다.");
            }
        }
    }

    private void RestoreStorageChests(List<SavedChest> saved)
    {
        var registry = StorageRegistry();
        foreach (var chest in registry.Values) chest.RestoreItems(null);
        if (saved == null)
        {
            foreach (var chest in registry.Values) chest.RestoreStarterEquipmentState(false);
            return;
        }
        foreach (var chest in saved)
        {
            var contents = new List<InventorySlot>();
            foreach (var slot in chest.items)
                contents.Add(new InventorySlot { item = itemCatalog.Resolve(slot.id), count = slot.count,
                    dishGrade = slot.grade, priceAdjustment = slot.adjustment });
            registry[chest.id].RestoreItems(contents);
            registry[chest.id].RestoreStarterEquipmentState(chest.starterEquipmentGranted);
        }
        foreach (var pair in registry)
            if (!saved.Exists(x => x.id == pair.Key)) pair.Value.RestoreStarterEquipmentState(false);
    }
}
