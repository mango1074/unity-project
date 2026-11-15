using UnityEngine;

public partial class StoreManager
{
    private int pausedOrderIntakeDate = -1;

    internal bool IsPlayerInServiceArea => Manager.Instance?.player is GameObject player &&
        IsInServiceArea(player.transform.position);

    private void OnEnable() => CLickTeleport.Transitioned += HandleServiceDeparture;
    private void OnDisable() => CLickTeleport.Transitioned -= HandleServiceDeparture;

    private static bool IsInServiceArea(Vector2 position)
    {
        var floor = StoreExpansionManager.Instance?.ActiveLayout?.PlacementFloor;
        return floor != null && floor.cellBounds.Contains(floor.WorldToCell(position));
    }

    private void HandleServiceDeparture(Vector2 previous, Vector2 destination)
    {
        if (!UsesDailyMenu || !IsStoreOpen || !IsInServiceArea(previous) || IsInServiceArea(destination)) return;
        int pending = 0;
        foreach (var stock in GetMenuSupply().Values) pending += stock.Pending;
        GameSaveManager.Instance?.SetNotice(pending > 0
            ? $"외출 중 신규 접수 중지 · 접수된 주문 {pending}건"
            : "외출 중에는 신규 주문 접수가 멈춥니다.");
    }

    internal bool IsOrderIntakePaused => pausedOrderIntakeDate >= 0 && pausedOrderIntakeDate == CurrentServiceDate;
    internal bool IsTakingOrders => IsStoreOpen && (!UsesDailyMenu || (!IsOrderIntakePaused && IsPlayerInServiceArea));

    private static int CurrentServiceDate
    {
        get
        {
            var clock = TimeManager.Instance;
            return clock != null ? ((clock.CurrentYear * 4 + (int)clock.CurrentSeason) * 3 + clock.CurrentMonth) * 10 + clock.CurrentDay : 0;
        }
    }

    internal void SetRestoredOrderIntakePause(bool paused) =>
        pausedOrderIntakeDate = paused ? CurrentServiceDate : -1;

    internal void ToggleOrderIntake()
    {
        if (!UsesDailyMenu || !IsStoreOpen) return;
        SetRestoredOrderIntakePause(!IsOrderIntakePaused);
    }
}
