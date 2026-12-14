using UnityEngine;

public class EquipmentManager : MonoBehaviour
{
    public static EquipmentManager Instance { get; private set; }

    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private EquipmentSlotUI headSlotUI;
    [SerializeField] private EquipmentSlotUI chestSlotUI;
    [SerializeField] private EquipmentSlotUI legsSlotUI;
    [SerializeField] private EquipmentSlotUI feetSlotUI;
    private PlayerStats playerStats;

    private readonly Item[] equippedItems = new Item[4];
    public static EquipmentUtilityBonus CurrentUtility => Instance != null && Instance.isActiveAndEnabled ? Instance.Utility : default;
    public EquipmentUtilityBonus Utility
    {
        get
        {
            var total = new EquipmentUtilityBonus();
            foreach (var item in equippedItems) if (item != null) total += item.equipmentUtility;
            return total.Clamped();
        }
    }

    private void Awake()
    {
        Instance = this;
        // 장착은 능력치와 UI만 갱신합니다. 아이콘을 몸체에 덧그리지 않습니다.
    }

    private void OnEnable()
    {
        playerStats = GetComponent<PlayerStats>();
        if (playerStats == null && Manager.Instance != null) playerStats = Manager.Instance.Stats;
        if (playerStats != null)
            for (int i = 0; i < equippedItems.Length; i++) UpdateStatModifier(i);
    }

    private void OnDisable()
    {
        if (playerStats != null)
            for (int i = 0; i < equippedItems.Length; i++) playerStats.RemoveModifier("Equipment:" + i);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public Item GetEquipped(EquipmentSlotType slot)
    {
        return (int)slot >= 0 && (int)slot < equippedItems.Length ? equippedItems[(int)slot] : null;
    }

    public void Equip(Item item)
    {
        if (!CanEquip(item, out int slotIndex)) return;
        InventorySlot ownedSlot = inventoryManager.items.Find(s => s != null && s.item == item && s.count > 0);
        TryEquipInventoryStack(ownedSlot, slotIndex);
    }

    // Shift + 클릭은 빈 칸에만 장착한다. 일반 장착의 교체 동작은 그대로 둔다.
    internal bool TryQuickEquip(InventorySlot stack)
    {
        if (!CanEquip(stack?.item, out int index) || equippedItems[index] != null ||
            !inventoryManager.items.Contains(stack)) return false;
        return TryEquipInventoryStack(stack, index);
    }

    private bool TryEquipInventoryStack(InventorySlot ownedSlot, int slotIndex)
    {
        if (ownedSlot == null || ownedSlot.count <= 0) return false;
        Item previousItem = equippedItems[slotIndex];
        if (previousItem == ownedSlot.item) return false;
        if (previousItem != null && !CanReturnItem(previousItem, ownedSlot.count == 1 ? 1 : 0)) return false;

        ownedSlot.count--;
        if (ownedSlot.count == 0) inventoryManager.items.Remove(ownedSlot);
        if (previousItem != null)
            ItemStackTransfer.AddChecked(inventoryManager.items, previousItem, DishGrade.None, 0, 1);
        SetEquippedItem(slotIndex, ownedSlot.item);
        inventoryManager.NotifyItemsChanged();
        return true;
    }

    internal void ClickSlot(EquipmentSlotType slot)
    {
        var selected = inventoryManager?.CursorStack;
        if (selected != null)
        {
            if (!CanEquip(selected.item, out int selectedIndex) || selectedIndex != (int)slot)
                inventoryManager.SetCursorStatus("알맞은 장비 칸을 선택해 주세요.");
            else if (equippedItems[selectedIndex] == selected.item)
                inventoryManager.SetCursorStatus("이미 장착한 장비예요.");
            else if (TryEquipInventoryStack(selected, selectedIndex))
                inventoryManager.CancelCursorSelection();
            else
                inventoryManager.SetCursorStatus("기존 장비를 넣을 공간이 없어요.");
            return;
        }

        var holder = inventoryManager != null ? inventoryManager.ItemHolder : null;
        if (holder == null || !holder.HasItem)
        {
            Unequip(slot);
            return;
        }

        var item = holder.HeldItem;
        if (!CanEquip(item, out int slotIndex) || slotIndex != (int)slot) return;
        var previous = equippedItems[slotIndex];
        if (previous == item || !holder.TryTakeItem(out var taken, out var grade, out var adjustment)) return;
        if (previous != null && !holder.TryHoldItem(previous))
        {
            holder.TryHoldItem(taken, grade, adjustment);
            return;
        }

        SetEquippedItem(slotIndex, taken);
    }

    private bool CanEquip(Item item, out int slotIndex)
    {
        slotIndex = item != null ? (int)item.equipmentSlot : -1;
        return isActiveAndEnabled && inventoryManager != null && item != null && item.itemType == ItemType.Equipment &&
            slotIndex >= 0 && slotIndex < equippedItems.Length &&
            (Manager.Instance == null || Manager.Instance.Vitality == null || !Manager.Instance.Vitality.IsDead);
    }

    private void SetEquippedItem(int slotIndex, Item item)
    {
        var previous = equippedItems[slotIndex];
        if (playerStats == null && Manager.Instance != null && previous != null)
            Manager.Instance.defence -= previous.defenceBonus;
        equippedItems[slotIndex] = item;
        GameSaveManager.Instance?.Discoveries.RecordEquipment(item);
        GameSaveManager.Instance?.Discoveries.Discover(item);
        if (playerStats != null) UpdateStatModifier(slotIndex);
        else if (Manager.Instance != null) Manager.Instance.defence += item.defenceBonus;

        RefreshSlotUI((EquipmentSlotType)slotIndex);
    }

    public void RestoreEquipment(Item[] items)
    {
        if (playerStats == null && Manager.Instance != null) playerStats = Manager.Instance.Stats;
        for (int i = 0; i < equippedItems.Length; i++)
        {
            equippedItems[i] = items != null && i < items.Length ? items[i] : null;
            GameSaveManager.Instance?.Discoveries.RecordEquipment(equippedItems[i]);
            GameSaveManager.Instance?.Discoveries.Discover(equippedItems[i]);
            if (playerStats != null) UpdateStatModifier(i);
            RefreshSlotUI((EquipmentSlotType)i);
        }
    }

    internal bool ReplaceForEnhancement(Item expected, Item upgraded)
    {
        if (expected == null || upgraded == null || GetEquipped(expected.equipmentSlot) != expected ||
            upgraded.equipmentSlot != expected.equipmentSlot) return false;
        if (playerStats == null && Manager.Instance != null) playerStats = Manager.Instance.Stats;
        SetEquippedItem((int)expected.equipmentSlot, upgraded);
        return true;
    }

    public void Unequip(EquipmentSlotType slot)
    {
        int slotIndex = (int)slot;
        if (slotIndex < 0 || slotIndex >= equippedItems.Length) return;
        Item item = equippedItems[slotIndex];

        if (item == null || inventoryManager == null)
            return;
        if (!CanReturnItem(item, 0)) return;

        ItemStackTransfer.AddChecked(inventoryManager.items, item, DishGrade.None, 0, 1);
        equippedItems[slotIndex] = null;
        if (playerStats != null) UpdateStatModifier(slotIndex);
        else if (Manager.Instance != null) Manager.Instance.defence -= item.defenceBonus;
        RefreshSlotUI(slot);
        inventoryManager.NotifyItemsChanged();
    }

    private bool CanReturnItem(Item item, int freedSlots)
    {
        if (ItemStackTransfer.CanAdd(inventoryManager.items, inventoryManager.MaxSlotCount + freedSlots,
            item, DishGrade.None, 0, 1, out string message)) return true;
        Debug.Log(message, this);
        return false;
    }

    private void UpdateStatModifier(int slotIndex)
    {
        Item item = equippedItems[slotIndex];
        string source = "Equipment:" + slotIndex;
        if (item == null) playerStats.RemoveModifier(source);
        else
        {
            StatValues bonus = item.equipmentBonus;
            bonus.defence += item.defenceBonus;
            playerStats.SetModifier(source, bonus);
        }
    }

    private void RefreshSlotUI(EquipmentSlotType slot)
    {
        EquipmentSlotUI slotUI = GetSlotUI(slot);

        if (slotUI != null)
            slotUI.Setup(equippedItems[(int)slot]);
    }

    private EquipmentSlotUI GetSlotUI(EquipmentSlotType slot)
    {
        switch (slot)
        {
            case EquipmentSlotType.Head: return headSlotUI;
            case EquipmentSlotType.Chest: return chestSlotUI;
            case EquipmentSlotType.Accessory: return legsSlotUI;
            case EquipmentSlotType.Feet: return feetSlotUI;
            default: return null;
        }
    }
}
