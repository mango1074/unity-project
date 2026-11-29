using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class StoreBedroom : MonoBehaviour, IInteractable
{
    private const int MinutesPerDay = 24 * 60;
    private const int MorningHour = 9;

    [SerializeField] private Transform approach;
    [SerializeField] private Sprite bedIcon;
    [SerializeField] private BoundsInt reservedFloor = new BoundsInt(-4, 3, 0, 5, 4, 1);

    private readonly NpcServicePause pause = new NpcServicePause();
    private StoreSleepWindow window;
    private int selectedHour;
    private bool confirmingClose;

    internal Vector2 ApproachPoint => approach != null ? approach.position : transform.position;
    internal bool ReservesCell(Vector3Int cell) => reservedFloor.Contains(cell);

    internal bool IntersectsPlacement(Tilemap floor, Bounds footprint)
    {
        var inset = new Vector3(0.06f, 0.06f);
        var min = floor.WorldToCell(footprint.min + inset);
        var max = floor.WorldToCell(footprint.max - inset);
        return min.x < reservedFloor.xMax && max.x >= reservedFloor.xMin &&
            min.y < reservedFloor.yMax && max.y >= reservedFloor.yMin;
    }

    public void Interact()
    {
        var player = Manager.Instance?.player;
        var clock = TimeManager.Instance;
        if (player == null || clock == null || DailyReportManager.Instance?.IsClosingOrShowing == true ||
            Vector2.Distance(player.transform.position, ApproachPoint) > 1.5f || !pause.TryAcquire()) return;

        int now = clock.CurrentHour * 60 + clock.CurrentMinute;
        int untilMorning = (MorningHour * 60 - now + MinutesPerDay) % MinutesPerDay;
        int preferredHour = untilMorning > 0 && untilMorning <= 12 * 60
            ? MorningHour : ((now + 6 * 60 + 59) / 60) % 24;
        selectedHour = (preferredHour - clock.CurrentHour - 1 + 24) % 24;
        confirmingClose = false;
        window ??= new StoreSleepWindow(transform, bedIcon, ChangeWakeTime, Sleep, Close);
        window.Show();
        Refresh();
    }

    private void Update()
    {
        if (window?.IsOpen != true) return;
        pause.Maintain();
        if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true) Close();
    }

    private void OnDisable() => Close();

    private void ChangeWakeTime(int direction)
    {
        selectedHour = Mathf.Clamp(selectedHour + direction, 0, 23);
        confirmingClose = false;
        Refresh();
    }

    private void Refresh()
    {
        var clock = TimeManager.Instance;
        if (clock == null) return;
        int duration = MinutesUntilWake(clock);
        int hour = (clock.CurrentHour + 1 + selectedHour) % 24;
        bool nextDay = clock.CurrentHour + 1 + selectedHour >= 24;
        var projected = SleepFatigue.FromSleep(duration);
        var current = clock.SleepFatigueStatus;
        bool closing = StoreManager.Instance?.IsStoreOpen == true;
        window.SetTime($"{clock.CurrentHour:D2}:{clock.CurrentMinute:D2}", $"{(nextDay ? "다음 날" : "오늘")} {hour:D2}:00",
            FormatDuration(duration), projected, current, closing, confirmingClose, CustomerNPC.HasUnfinishedService(),
            selectedHour > 0, selectedHour < 23);
    }

    private int MinutesUntilWake(TimeManager clock) => 60 - clock.CurrentMinute + selectedHour * 60;

    private void Sleep()
    {
        var clock = TimeManager.Instance;
        if (window?.IsOpen != true || clock == null) return;
        var store = StoreManager.Instance;
        bool remaining = CustomerNPC.HasUnfinishedService();
        if (store?.IsStoreOpen == true && !confirmingClose)
        {
            confirmingClose = true;
            Refresh();
            return;
        }

        bool early = store?.CloseEarlyForSleep() == true;
        if (remaining)
        {
            if (early)
            {
                Close();
                GameSaveManager.Instance?.SetNotice(
                    $"조기 마감 · 평점 −{StoreRatingManager.EarlyCloseRatingCost:0.0} · 남은 손님을 응대해 주세요.");
            }
            return;
        }

        int duration = MinutesUntilWake(clock);
        Close();
        store?.ClearMenuConfirmation();
        clock.SleepUntilWake(duration);
        var fatigue = clock.SleepFatigueStatus;
        string result = fatigue.IsActive ? $" · 피로: 채집 속도 -{fatigue.PenaltyPercent}%" : " · 충분히 쉬었어요.";
        string earlyNotice = early ? $" · 조기 마감 평점 −{StoreRatingManager.EarlyCloseRatingCost:0.0}" : "";
        GameSaveManager.Instance?.SetNotice($"기상 {clock.CurrentHour:D2}:{clock.CurrentMinute:D2}{result}{earlyNotice}");
    }

    private void Close()
    {
        window?.Hide();
        pause.Release();
    }

    internal static string FormatDuration(int minutes) => minutes == 0 ? "0분" :
        minutes < 60 ? $"{minutes}분" :
        minutes % 60 == 0 ? $"{minutes / 60}시간" : $"{minutes / 60}시간 {minutes % 60}분";
}

internal readonly struct SleepFatigue
{
    internal readonly int RemainingMinutes;
    internal readonly int PenaltyPercent;
    internal bool IsActive => RemainingMinutes > 0;

    internal SleepFatigue(int remainingMinutes, int penaltyPercent)
    {
        RemainingMinutes = remainingMinutes;
        PenaltyPercent = penaltyPercent;
    }

    internal static SleepFatigue FromSleep(int minutes) => minutes >= 360 ? default :
        minutes >= 240 ? new SleepFatigue(120, 10) : new SleepFatigue(180, 20);

    internal bool IsValid => PenaltyPercent switch
    {
        0 => RemainingMinutes == 0,
        10 => RemainingMinutes > 0 && RemainingMinutes <= 120,
        20 => RemainingMinutes > 0 && RemainingMinutes <= 180,
        _ => false
    };
}
