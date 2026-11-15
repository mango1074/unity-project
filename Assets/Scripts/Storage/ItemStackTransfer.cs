using System.Collections.Generic;
using UnityEngine;

/// <summary>Moves a stack atomically after checking destination capacity and overflow.</summary>
public static class ItemStackTransfer
{
    public const int MaxStackCount = 999;
    public static InventorySlot FindStack(List<InventorySlot> items, Item item, DishGrade grade, int adjustment)
    {
        var normalized = DishGradeUtility.NormalizeForItem(item, grade);
        return items.Find(x => x != null && x.item == item &&
            DishGradeUtility.NormalizeForItem(item, x.dishGrade) == normalized && x.priceAdjustment == adjustment);
    }

    public static bool CanAdd(List<InventorySlot> items, int capacity, Item item, DishGrade grade, int adjustment, int amount, out string message)
    {
        if (items == null || item == null || amount <= 0)
        { message = "옮길 아이템이 없습니다."; return false; }
        var stack = FindStack(items, item, grade, adjustment);
        if (stack == null && items.Count >= capacity)
        { message = "받는 쪽의 빈 칸이 부족합니다."; return false; }
        int count = stack != null ? stack.count : 0;
        if (amount > MaxStackCount || count < 0 || count > MaxStackCount - amount)
        { message = "한 묶음은 최대 999개까지 보관할 수 있습니다."; return false; }
        message = string.Empty;
        return true;
    }

    public static void AddChecked(List<InventorySlot> items, Item item, DishGrade grade, int adjustment, int amount)
    {
        var normalized = DishGradeUtility.NormalizeForItem(item, grade);
        var stack = FindStack(items, item, normalized, adjustment);
        if (stack != null) stack.count += amount;
        else items.Add(new InventorySlot { item = item, dishGrade = normalized, priceAdjustment = adjustment, count = amount });
    }

    public static bool TryMove(List<InventorySlot> source, List<InventorySlot> destination, int capacity,
        int index, int amount, out string message)
    {
        if (source == null || destination == null || object.ReferenceEquals(source, destination) ||
            index < 0 || index >= source.Count || source[index] == null || source[index].item == null ||
            source[index].count <= 0 || amount <= 0)
        { message = "옮길 아이템이 없습니다."; return false; }
        var slot = source[index];
        var destinationStack = FindStack(destination, slot.item, slot.dishGrade, slot.priceAdjustment);
        int remaining = MaxStackCount - Mathf.Clamp(destinationStack?.count ?? 0, 0, MaxStackCount);
        if (remaining == 0)
        { message = "받는 묶음이 이미 999개로 가득 찼습니다."; return false; }
        int count = Mathf.Min(Mathf.Min(amount, slot.count), remaining);
        if (!CanAdd(destination, capacity, slot.item, slot.dishGrade, slot.priceAdjustment, count, out message)) return false;
        AddChecked(destination, slot.item, slot.dishGrade, slot.priceAdjustment, count);
        slot.count -= count;
        if (slot.count == 0) source.RemoveAt(index);
        message = $"{count:N0}개를 옮겼습니다.";
        return true;
    }
}
