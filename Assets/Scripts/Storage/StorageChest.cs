using System;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
[DisallowMultipleComponent]
public sealed class StorageChest : MonoBehaviour, IInteractable
{
    [SerializeField] private string storageId;
    [SerializeField] private string displayName = "보관 상자";
    [SerializeField, Range(1, 54)] private int slotCount = 27;
    [SerializeField] private Sprite closedSprite, openSprite;
    [SerializeField] private Font uiFont;
    [SerializeField] private List<InventorySlot> items = new List<InventorySlot>();

    [SerializeField] private Item[] starterEquipment = new Item[0];
    [SerializeField] private StartingInventoryItem[] starterItems = Array.Empty<StartingInventoryItem>();
    [Header("Test / Normal Start")]
    [Tooltip("위 시작 목록을 테스트 모드에서만 지급하고, 평상시에는 아래 목록을 지급합니다.")]
    [SerializeField] private bool separateTestContents;
    [SerializeField] private Item[] normalStarterEquipment = Array.Empty<Item>();
    [SerializeField] private StartingInventoryItem[] normalStarterItems = Array.Empty<StartingInventoryItem>();
    private bool starterEquipmentGranted;
    public bool StarterEquipmentGranted => starterEquipmentGranted;

    public string StorageId => storageId;
    public string DisplayName => displayName;
    public int Capacity => Mathf.Clamp(slotCount, 1, 54);
    public IReadOnlyList<InventorySlot> Items => items;
    public Font UIFont => uiFont;
    public event Action Changed;

    private void Awake()
    {
        foreach (var slot in items)
            if (slot != null) slot.count = Mathf.Min(slot.count, ItemStackTransfer.MaxStackCount);
        SetOpenedVisual(false);
        EnsureStarterEquipment();
    }

    // Grant starting contents once per save, including chests added after that save.
    // A full chest defers the entire grant until enough space is freed.
    public void RestoreStarterEquipmentState(bool granted)
    {
        starterEquipmentGranted = granted;
        EnsureStarterEquipment();
    }

    private void EnsureStarterEquipment()
    {
        if (starterEquipmentGranted) return;
        var staged = new List<InventorySlot>();
        foreach (var slot in items) staged.Add(new InventorySlot { item = slot.item, count = slot.count,
            dishGrade = slot.dishGrade, priceAdjustment = slot.priceAdjustment });
        bool normalStart = separateTestContents && !GameplayTestSettings.AllowsTestGrants;
        foreach (var item in normalStart ? normalStarterEquipment : starterEquipment)
        {
            if (item == null) continue;
            if (!ItemStackTransfer.CanAdd(staged, Capacity, item, DishGrade.None, 0, 1, out _)) return;
            ItemStackTransfer.AddChecked(staged, item, DishGrade.None, 0, 1);
        }
        foreach (var entry in normalStart ? normalStarterItems : starterItems)
        {
            if (entry?.item == null || entry.count <= 0) continue;
            int count = Mathf.Min(entry.count, ItemStackTransfer.MaxStackCount);
            if (!ItemStackTransfer.CanAdd(staged, Capacity, entry.item, entry.dishGrade, 0, count, out _)) return;
            ItemStackTransfer.AddChecked(staged, entry.item, entry.dishGrade, 0, count);
        }
        items = staged;
        starterEquipmentGranted = true;
    }

    public bool IsPlayerCloseEnough()
    {
        var manager = Manager.Instance;
        if (manager == null || manager.player == null) return false;
        Vector2 position = manager.player.transform.position;
        return Vector2.Distance(position, GetComponent<Collider2D>().ClosestPoint(position)) <= manager.interactDistance;
    }

    public void Interact()
    {
        if (!isActiveAndEnabled || Manager.Instance == null || !Manager.Instance.CanAct ||
            Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput || !IsPlayerCloseEnough()) return;
        StorageChestUI.GetOrCreate().Open(this);
    }

    public bool TryDeposit(InventoryManager inventory, int index, bool wholeStack, out string message)
    {
        if (inventory == null) { message = "소지품을 찾을 수 없습니다."; return false; }
        if (!ItemStackTransfer.TryMove(inventory.items, items, Capacity, index, wholeStack ? int.MaxValue : 1, out message)) return false;
        inventory.NotifyItemsChanged();
        Changed?.Invoke();
        return true;
    }

    public bool TryWithdraw(InventoryManager inventory, int index, bool wholeStack, out string message)
    {
        if (inventory == null) { message = "소지품을 찾을 수 없습니다."; return false; }
        Item item = index >= 0 && index < items.Count ? items[index].item : null;
        if (!ItemStackTransfer.TryMove(items, inventory.items, inventory.MaxSlotCount, index, wholeStack ? int.MaxValue : 1, out message)) return false;
        GameSaveManager.Instance?.Discoveries.Discover(item);
        EnsureStarterEquipment();
        inventory.NotifyItemsChanged();
        Changed?.Invoke();
        return true;
    }

    public bool TryDepositHeld(PlayerFoodHolder holder, out string message)
    {
        Item item = holder != null ? holder.HeldItem : null;
        if (item == null) { message = "손에 든 아이템이 없습니다."; return false; }
        var grade = holder.HeldDishGrade;
        int adjustment = holder.HeldPriceAdjustment;
        if (!ItemStackTransfer.CanAdd(items, Capacity, item, grade, adjustment, 1, out message)) return false;
        Item taken; DishGrade takenGrade; int takenAdjustment;
        if (!holder.TryTakeItem(out taken, out takenGrade, out takenAdjustment))
        { message = "손에 든 아이템을 가져오지 못했습니다."; return false; }
        ItemStackTransfer.AddChecked(items, taken, takenGrade, takenAdjustment, 1);
        Changed?.Invoke();
        message = $"{taken.itemName} 1개를 보관했습니다.";
        return true;
    }

    public void RestoreItems(IEnumerable<InventorySlot> contents)
    {
        var restored = new List<InventorySlot>();
        if (contents != null)
            foreach (var slot in contents)
                restored.Add(new InventorySlot { item = slot.item, dishGrade = DishGradeUtility.NormalizeForItem(slot.item, slot.dishGrade),
                    priceAdjustment = slot.priceAdjustment, count = Mathf.Min(slot.count, ItemStackTransfer.MaxStackCount) });
        items = restored;
        Changed?.Invoke();
    }

    public void SetOpenedVisual(bool opened)
    {
        var renderer = GetComponent<SpriteRenderer>();
        if (renderer == null) return;
        var sprite = opened && openSprite != null ? openSprite : closedSprite;
        if (sprite != null) renderer.sprite = sprite;
    }

    private void OnDisable()
    {
        if (StorageChestUI.Instance != null) StorageChestUI.Instance.CloseIfSource(this);
    }

    private void Reset()
    {
        storageId = Guid.NewGuid().ToString("N");
        int layer = LayerMask.NameToLayer("Interactable");
        if (layer >= 0) gameObject.layer = layer;
    }
}
