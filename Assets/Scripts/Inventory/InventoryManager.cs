using System.Collections.Generic;
using UnityEngine;
<<<<<<< Updated upstream
using UnityEngine.InputSystem;
using TMPro;

public class InventoryManager : MonoBehaviour
{
    public List<InventorySlot> items = new List<InventorySlot>();

    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform content;
    [SerializeField] private InventorySlotUI slotPrefab;

    

    public void AddItem(Item item)
    {
        InventorySlot slot = items.Find(s => s.item.itemName == item.itemName);

        if (slot != null)
        {
            slot.count++;
        }
        else
        {
            InventorySlot newSlot = new InventorySlot();
            newSlot.item = item;
            newSlot.count = 1;

            items.Add(newSlot);
        }

        RefreshInventoryUI();

        Debug.Log(item.itemName + " 획득!");
    }

    
    public void RemoveItem(Item item)
    {
        InventorySlot slot = items.Find(s => s.item.itemName == item.itemName);

        if (slot == null)
            return;

        slot.count--;

        if (slot.count <= 0)
        {
            items.Remove(slot);
        }

        RefreshInventoryUI();
    }
    
    private void Start()
    {
        inventoryPanel.SetActive(false);

        Item potion = new Item();
        potion.itemName = "Potion";

        Item mushroom = new Item();
        mushroom.itemName = "Mushroom";

        AddItem(potion);
        AddItem(mushroom);
    }

    private void Update()
    {
        if (Keyboard.current != null &&
        Keyboard.current.iKey.wasPressedThisFrame)
        {
            RefreshInventoryUI();
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);
        }

        if (Keyboard.current.pKey.wasPressedThisFrame)
        {
            Item apple = new Item();
            apple.itemName = "Apple";

            AddItem(apple);
        }
    }

    private void RefreshInventoryUI()
    {
        foreach (Transform child in content)
        {
            Destroy(child.gameObject);
        }

        foreach (InventorySlot slot in items)
        {
            InventorySlotUI slotUI = Instantiate(slotPrefab, content);

            slotUI.Setup(
                slot.item,
                slot.count
            );
        }
    }
}
=======

public class InventoryManager : MonoBehaviour
{
    public List<Item> items = new List<Item>();
}
>>>>>>> Stashed changes
