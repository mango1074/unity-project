using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class InventoryManager : MonoBehaviour
{
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform content;
    [SerializeField] private InventorySlotUI slotPrefab;
    [SerializeField] private int maxSlotCount = 27;

    [SerializeField] private Item potionAsset;
    [SerializeField] private Item mushroomAsset;
    [SerializeField] private Item appleAsset;

    public List<InventorySlot> items = new List<InventorySlot>();

    private List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

    private void Awake()
    {
        // 27개 슬롯을 딱 한 번만 미리 만들어둠 (이후로는 부수지 않음)
        for (int i = 0; i < maxSlotCount; i++)
        {
            InventorySlotUI slotUI = Instantiate(slotPrefab, content);
            slotUIs.Add(slotUI);
        }
    }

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

        AddItem(potionAsset);
        AddItem(mushroomAsset);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
        {
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);

            if (inventoryPanel.activeSelf)
                RefreshInventoryUI();
        }

        if (Keyboard.current.pKey.wasPressedThisFrame)
        {
            AddItem(appleAsset);
        }
    }

    private void RefreshInventoryUI()
    {
        // Destroy/Instantiate 없이, 이미 만들어둔 슬롯의 내용만 다시 채움
        for (int i = 0; i < slotUIs.Count; i++)
        {
            if (i < items.Count)
                slotUIs[i].Setup(items[i].item, items[i].count);
            else
                slotUIs[i].Setup(null, 0);
        }
    }
}