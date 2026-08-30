using UnityEngine;

public class EquipmentManager : MonoBehaviour
{
    public static EquipmentManager Instance { get; private set; }

    [SerializeField] private InventoryManager inventoryManager;
    [SerializeField] private EquipmentSlotUI headSlotUI;
    [SerializeField] private EquipmentSlotUI chestSlotUI;
    [SerializeField] private EquipmentSlotUI legsSlotUI;
    [SerializeField] private EquipmentSlotUI feetSlotUI;

    private readonly Item[] equippedItems = new Item[4];

    private void Awake()
    {
        Instance = this;
    }

    public Item GetEquipped(EquipmentSlotType slot)
    {
        return equippedItems[(int)slot];
    }

    public void Equip(Item item)
    {
        if (item == null || item.itemType != ItemType.Equipment || inventoryManager == null)
            return;

        int slotIndex = (int)item.equipmentSlot;
        Item previousItem = equippedItems[slotIndex];

        if (previousItem == item)
            return;

        inventoryManager.RemoveItem(item);

        if (previousItem != null)
        {
            Manager.Instance.defence -= previousItem.defenceBonus;
            inventoryManager.AddItem(previousItem);
        }

        equippedItems[slotIndex] = item;
        Manager.Instance.defence += item.defenceBonus;

        RefreshSlotUI((EquipmentSlotType)slotIndex);
    }

    public void Unequip(EquipmentSlotType slot)
    {
        int slotIndex = (int)slot;
        Item item = equippedItems[slotIndex];

        if (item == null || inventoryManager == null)
            return;

        equippedItems[slotIndex] = null;
        Manager.Instance.defence -= item.defenceBonus;
        inventoryManager.AddItem(item);

        RefreshSlotUI(slot);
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
            case EquipmentSlotType.Legs: return legsSlotUI;
            case EquipmentSlotType.Feet: return feetSlotUI;
            default: return null;
        }
    }
}
