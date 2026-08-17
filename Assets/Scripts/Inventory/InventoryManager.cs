using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
public class StartingInventoryItem
{
    public Item item;

    [Min(1)]
    public int count = 1;
}

public class InventoryManager : MonoBehaviour
{
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Transform content;
    [SerializeField] private InventorySlotUI slotPrefab;
    [SerializeField] private int maxSlotCount = 27;

    [Header("Drop")]
    [SerializeField] private float dropScatterRadius = 0.5f;
    [SerializeField] private int dropSortingOrder = 2;

    [Header("Test Inventory")]
    [Tooltip("켜면 Play 시작 시 아래 목록의 아이템을 인벤토리에 추가합니다.")]
    [SerializeField] private bool useTestStartingItems = true;
    [SerializeField] private List<StartingInventoryItem> testStartingItems = new List<StartingInventoryItem>();

    public List<InventorySlot> items = new List<InventorySlot>();

    private List<InventorySlotUI> slotUIs = new List<InventorySlotUI>();

    private void Awake()
    {
        // 27개 슬롯을 딱 한 번만 미리 만들어둠 (이후로는 부수지 않음)
        for (int i = 0; i < maxSlotCount; i++)
        {
            InventorySlotUI slotUI = Instantiate(slotPrefab, content);
            slotUI.SetInventoryManager(this);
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

    public void DropItem(Item item)
    {
        if (item == null)
        {
            return;
        }

        InventorySlot slot = items.Find(s => s.item.itemName == item.itemName);

        if (slot == null)
        {
            return;
        }

        RemoveItem(item);
        SpawnDroppedItem(item);
    }

    private void SpawnDroppedItem(Item item)
    {
        GameObject player = Manager.Instance != null ? Manager.Instance.player : null;
        Vector3 basePosition = player != null ? player.transform.position : transform.position;
        Vector2 scatter = Random.insideUnitCircle * dropScatterRadius;
        Vector3 dropPosition = basePosition + new Vector3(scatter.x, scatter.y, 0f);

        GameObject dropObject = new GameObject(item.itemName + " (Dropped)");
        dropObject.transform.position = dropPosition;
        dropObject.layer = LayerMask.NameToLayer("Interactable");

        SpriteRenderer spriteRenderer = dropObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = item.icon;
        spriteRenderer.sortingOrder = dropSortingOrder;

        BoxCollider2D dropCollider = dropObject.AddComponent<BoxCollider2D>();
        dropCollider.isTrigger = true;

        ItemPickup pickup = dropObject.AddComponent<ItemPickup>();
        pickup.Initialize(this, item);
    }

    private void Start()
    {
        inventoryPanel.SetActive(false);

        if (useTestStartingItems)
        {
            AddTestStartingItems();
        }
    }

    private void AddTestStartingItems()
    {
        foreach (StartingInventoryItem startingItem in testStartingItems)
        {
            if (startingItem == null || startingItem.item == null)
            {
                continue;
            }

            int itemCount = Mathf.Max(1, startingItem.count);

            for (int i = 0; i < itemCount; i++)
            {
                AddItem(startingItem.item);
            }
        }
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.iKey.wasPressedThisFrame)
        {
            inventoryPanel.SetActive(!inventoryPanel.activeSelf);

            if (inventoryPanel.activeSelf)
                RefreshInventoryUI();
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
