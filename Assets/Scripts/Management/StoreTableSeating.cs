using System;
using System.Collections.Generic;
using UnityEngine;

internal sealed class StoreTableSeating
{
    internal const int MaxChairs = 4;
    private const float RowOffset = 0.47f;
    private const float ChairClearance = 0.53f;

    private sealed class Seat
    {
        internal readonly TableSlot Slot;
        internal readonly BoxCollider2D Hitbox;
        internal readonly Vector3 OriginalPosition, OriginalAnchor, OriginalDish;
        internal readonly Vector2 OriginalOffset, OriginalSize;
        internal readonly string OriginalLabel;

        internal Seat(TableSlot slot)
        {
            Slot = slot;
            Hitbox = slot.GetComponent<BoxCollider2D>();
            OriginalPosition = slot.transform.localPosition;
            OriginalAnchor = slot.SeatAnchor.localPosition;
            OriginalDish = slot.DishVisual.transform.localPosition;
            OriginalOffset = Hitbox.offset;
            OriginalSize = Hitbox.size;
            OriginalLabel = slot.SeatLabel;
        }

        internal void Restore()
        {
            Slot.transform.localPosition = OriginalPosition;
            Slot.SeatAnchor.localPosition = OriginalAnchor;
            Slot.DishVisual.transform.localPosition = OriginalDish;
            Hitbox.offset = OriginalOffset;
            Hitbox.size = OriginalSize;
            Slot.SetSeatLabel(OriginalLabel);
        }
    }

    private readonly Transform table;
    private readonly BoxCollider2D obstacle;
    private readonly List<Seat> slots = new List<Seat>(MaxChairs);
    private readonly float firstSide;
    private Transform addedSeats;

    internal int DefaultCount { get; }
    internal int Count { get; private set; }
    internal bool IsCustomized => Count != DefaultCount;
    internal bool CanCustomize => obstacle != null && slots.Count > 0;

    internal StoreTableSeating(Transform table)
    {
        this.table = table;
        obstacle = Array.Find(table.GetComponentsInChildren<BoxCollider2D>(), collider => !collider.isTrigger);
        var original = table.GetComponentsInChildren<TableSlot>();
        DefaultCount = Count = original.Length;
        if (obstacle == null || original.Length == 0 || original.Length > MaxChairs) return;
        foreach (var slot in original)
        {
            if (slot.SeatAnchor == null || slot.DishVisual == null || slot.GetComponent<BoxCollider2D>() == null)
            {
                slots.Clear();
                return;
            }
            slots.Add(new Seat(slot));
        }
        var center = obstacle.transform.TransformPoint(obstacle.offset);
        firstSide = original[0].SeatPosition.x < center.x ? -1f : 1f;
    }

    internal Vector3 SeatPosition(int index) => slots[index].Slot.SeatPosition;

    internal bool CanChangeTo(int count, out string reason)
    {
        if (!CanCustomize || count < 1 || count > MaxChairs)
        {
            reason = "이 테이블의 의자 수를 바꿀 수 없습니다.";
            return false;
        }
        for (int i = 0; i < Count; i++)
        {
            var seat = slots[i].Slot;
            if (seat.IsReserved || (i >= count && seat.HasItem()))
            {
                reason = "손님이 이용 중이거나 음식이 놓인 자리는 줄일 수 없습니다.";
                return false;
            }
        }
        reason = string.Empty;
        return true;
    }

    internal void Apply(int requestedCount)
    {
        if (!CanCustomize) return;
        Count = requestedCount == 0 ? DefaultCount : requestedCount;
        while (slots.Count < Count) slots.Add(CreateSeat(slots.Count));
        var center = obstacle.transform.TransformPoint(obstacle.offset);
        float halfWidth = obstacle.bounds.extents.x;
        if (halfWidth <= 0f) halfWidth = obstacle.size.x * Mathf.Abs(obstacle.transform.lossyScale.x) * 0.5f;
        for (int i = 0; i < slots.Count; i++)
        {
            var seat = slots[i];
            if (i >= Count)
            {
                seat.Slot.gameObject.SetActive(false);
                continue;
            }
            if (IsCustomized) Position(seat, i, center, halfWidth);
            else seat.Restore();
            seat.Slot.gameObject.SetActive(true);
        }
    }

    private void Position(Seat seat, int index, Vector3 center, float halfWidth)
    {
        float side = index < 2 ? firstSide : -firstSide;
        bool upper = index % 2 != 0;
        float row = Count == 1 ? 0f : upper ? RowOffset : -RowOffset;
        seat.Slot.transform.position = center + new Vector3(side * (halfWidth - 0.06f), row, 0);
        seat.Hitbox.offset = Vector2.zero;
        seat.Hitbox.size = new Vector2(1.34f, Count == 1 ? 1.05f : 0.84f);
        seat.Slot.SeatAnchor.position = center + new Vector3(side * (halfWidth + ChairClearance), row, 0);
        seat.Slot.DishVisual.transform.position = center + new Vector3(side * halfWidth * 0.65f, row * 0.85f, 0);
        string sideLabel = side < 0f ? "왼쪽" : "오른쪽";
        seat.Slot.SetSeatLabel(Count == 1 ? sideLabel : $"{sideLabel} {(upper ? "위" : "아래")}");
    }

    private Seat CreateSeat(int index)
    {
        if (addedSeats == null)
        {
            addedSeats = new GameObject("AdditionalSeats").transform;
            addedSeats.SetParent(table, false);
        }

        var root = new GameObject($"AdditionalSeat_{index + 1}");
        root.SetActive(false);
        root.layer = slots[0].Slot.gameObject.layer;
        root.transform.SetParent(addedSeats, false);
        root.AddComponent<BoxCollider2D>().isTrigger = true;
        var slot = root.AddComponent<TableSlot>();
        var anchor = new GameObject("SeatPoint").transform;
        anchor.SetParent(root.transform, false);
        var visual = new GameObject("ItemVisual", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        var original = slots[0].Slot.DishVisual;
        visual.transform.SetParent(root.transform, false);
        visual.transform.localScale = original.transform.localScale;
        visual.sortingLayerID = original.sortingLayerID;
        visual.sortingOrder = original.sortingOrder;
        visual.sharedMaterial = original.sharedMaterial;
        slot.ConfigureSeat(anchor, visual);
        return new Seat(slot);
    }
}
