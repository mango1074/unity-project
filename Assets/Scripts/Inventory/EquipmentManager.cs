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
        if (!isActiveAndEnabled || item == null || item.itemType != ItemType.Equipment || inventoryManager == null ||
            (Manager.Instance != null && Manager.Instance.Vitality != null && Manager.Instance.Vitality.IsDead))
            return;

        int slotIndex = (int)item.equipmentSlot;
        if (slotIndex < 0 || slotIndex >= equippedItems.Length) return;
        InventorySlot ownedSlot = inventoryManager.items.Find(s => s != null && s.item == item && s.count > 0);
        if (ownedSlot == null) return; // 소유하지 않은 아이템을 장착하는 것을 막습니다.
        Item previousItem = equippedItems[slotIndex];

        if (previousItem == item)
            return;

        if (previousItem != null && !CanReturnItem(previousItem, ownedSlot.count == 1 ? 1 : 0)) return;

        inventoryManager.RemoveItem(item);

        if (previousItem != null)
        {
            if (playerStats == null && Manager.Instance != null) Manager.Instance.defence -= previousItem.defenceBonus;
            inventoryManager.AddItem(previousItem);
        }

        equippedItems[slotIndex] = item;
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
            GameSaveManager.Instance?.Discoveries.Discover(equippedItems[i]);
            if (playerStats != null) UpdateStatModifier(i);
            RefreshSlotUI((EquipmentSlotType)i);
        }
    }

    public void Unequip(EquipmentSlotType slot)
    {
        int slotIndex = (int)slot;
        if (slotIndex < 0 || slotIndex >= equippedItems.Length) return;
        Item item = equippedItems[slotIndex];

        if (item == null || inventoryManager == null)
            return;
        if (!CanReturnItem(item, 0)) return;

        equippedItems[slotIndex] = null;
        if (playerStats != null) UpdateStatModifier(slotIndex);
        else if (Manager.Instance != null) Manager.Instance.defence -= item.defenceBonus;
        inventoryManager.AddItem(item);

        RefreshSlotUI(slot);
    }

    private bool CanReturnItem(Item item, int freedSlots)
    {
        bool canStack = inventoryManager.items.Exists(s => s != null && s.item == item && s.count > 0);
        if (canStack || inventoryManager.items.Count - freedSlots < inventoryManager.MaxSlotCount) return true;
        Debug.Log("장비를 돌려받을 인벤토리 공간이 없습니다.", this);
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
