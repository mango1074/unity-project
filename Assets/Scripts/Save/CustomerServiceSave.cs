using System;
using System.Collections.Generic;
using UnityEngine;

public enum SavedGuestPhase { MovingToQueue, WaitingInQueue, MovingToTable, WaitingForFood, Eating }

[Serializable]
public sealed class SavedGuest
{
    public string recipeId, seat, spawner;
    public SavedGuestPhase phase;
    public Vector2 position;
    public int sequence, appearance = -1;
    public float patience, totalPatience, orderAge, mealRemaining, servedWaitRatio;
    public int arrival = -1, startRush = -1, servedRush = -1;
}

public sealed partial class GameSaveManager
{
    private List<SavedGuest> CaptureGuests()
    {
        var result = new List<SavedGuest>();
        var layout = StoreExpansionManager.Instance?.ActiveLayout;
        if (layout == null || StoreManager.Instance?.UsesDailyMenu != true ||
            DailyReportManager.Instance?.IsDayInProgress != true) return result;
        foreach (var customer in FindObjectsByType<CustomerNPC>(FindObjectsSortMode.None))
        {
            var guest = customer.CaptureVisit();
            if (guest == null) continue;
            var seat = customer.VisitSeat;
            if (seat != null) guest.seat = ObjectPath(seat.transform, layout.transform);
            if (customer.VisitSpawner != null) guest.spawner = ObjectPath(customer.VisitSpawner.transform);
            result.Add(guest);
        }
        return result;
    }

    private void ValidateGuests(GameSaveData data)
    {
        if (data.guests == null || data.guests.Count == 0) return;
        Require(data.guests.Count <= 512 && data.dailyReport?.dayInProgress == true,
            "저장된 손님 또는 영업 상태가 올바르지 않습니다.");
        var seats = new HashSet<string>();
        var database = RecipeBookManager.Instance?.Database;
        foreach (var guest in data.guests)
        {
            Require(guest != null && !string.IsNullOrEmpty(guest.recipeId) && guest.recipeId.Length <= 160 &&
                database != null && database.TryGetRecipe(guest.recipeId, out var recipe) && recipe.IsValid &&
                recipe.ResultItem.itemType == ItemType.Dish, "저장된 손님의 주문을 찾을 수 없습니다.");
            Require((int)guest.phase >= 0 && (int)guest.phase <= (int)SavedGuestPhase.Eating &&
                Finite(guest.position.x) && Finite(guest.position.y) && guest.sequence >= 0 &&
                guest.appearance >= -1 && guest.appearance < 32 && (guest.spawner?.Length ?? 0) <= 1024 &&
                Finite(guest.patience) && guest.patience >= 0f && Finite(guest.totalPatience) && guest.totalPatience >= guest.patience &&
                Finite(guest.orderAge) && guest.orderAge >= 0f && Finite(guest.mealRemaining) && guest.mealRemaining >= 0f &&
                Finite(guest.servedWaitRatio) && guest.servedWaitRatio >= 0f && guest.servedWaitRatio <= 1f &&
                ValidPeriod(guest.arrival) && ValidPeriod(guest.startRush) && ValidPeriod(guest.servedRush),
                "저장된 손님의 상태가 올바르지 않습니다.");
            if (guest.phase >= SavedGuestPhase.MovingToTable)
                Require(!string.IsNullOrEmpty(guest.seat) && guest.seat.Length <= 1024 && seats.Add(guest.seat),
                    "저장된 손님의 좌석이 없거나 중복됩니다.");
        }
    }

    private static bool ValidPeriod(int value) => value >= -1 && value < StoreTraffic.PeriodCount;

    private void RestoreGuests(List<SavedGuest> saved)
    {
        if (saved == null || saved.Count == 0) return;
        var store = StoreManager.Instance;
        var expansion = StoreExpansionManager.Instance;
        var layout = expansion?.ActiveLayout;
        var database = RecipeBookManager.Instance?.Database;
        if (store?.UsesDailyMenu != true || layout == null || database == null) return;
        var seats = new Dictionary<string, TableSlot>();
        foreach (var seat in expansion.GetAvailableTableSlots())
            seats[ObjectPath(seat.transform, layout.transform)] = seat;
        var spawners = new Dictionary<string, CustomerSpawner>();
        var fallback = FindAnyObjectByType<CustomerSpawner>();
        foreach (var spawner in FindObjectsByType<CustomerSpawner>(FindObjectsSortMode.None))
            spawners[ObjectPath(spawner.transform)] = spawner;

        var visits = new List<SavedGuest>(saved);
        visits.Sort((a,b) => a.sequence.CompareTo(b.sequence));
        foreach (var guest in visits)
        {
            if (!database.TryGetRecipe(guest.recipeId, out var recipe)) continue;
            TableSlot seat = null;
            if (!string.IsNullOrEmpty(guest.seat)) seats.TryGetValue(guest.seat, out seat);
            if (string.IsNullOrEmpty(guest.spawner) || !spawners.TryGetValue(guest.spawner, out var spawner))
                spawner = fallback;
            if (spawner == null || !spawner.RestoreCustomer(store, recipe, guest, seat))
                DailyReportManager.Instance?.RecordCustomerTurnedAway(guest.arrival < 0 ? (StoreTrafficPeriod?)null : (StoreTrafficPeriod)guest.arrival);
        }
    }
}
