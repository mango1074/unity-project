using System;
using UnityEngine;

public enum Season //계절시스템
{
    Spring,
    Summer,
    Autumn,
    Winter
}

public class TimeManager : MonoBehaviour
{
    public static TimeManager Instance { get; private set; }

    [Header("시간 설정")]
    [SerializeField] private float realSecondsPerGameMinute = 0.625f;
    [SerializeField] private int minutesPerHour = 60;
    [SerializeField] private int hoursPerDay = 24;
    [Range(0, 23)] [SerializeField] private int startingHour;

    [Header("날짜 설정")]
    [SerializeField] private int daysPerMonth = 10;
    [SerializeField] private int monthsPerSeason = 3;
    [SerializeField] private int seasonsPerYear = 4;

    public int CurrentMinute { get; private set; }
    public int CurrentHour { get; private set; }
    public int CurrentDay { get; private set; }      
    public int CurrentMonth { get; private set; }     
    public Season CurrentSeason { get; private set; }
    public int CurrentYear { get; private set; }    
    public bool IsPaused { get; private set; }
    internal SleepFatigue SleepFatigueStatus { get; private set; }

    private float timer;
    private bool isSleeping;
    public int MinutesAwake { get; private set; }
    public int CompletedSleeps { get; private set; }

    public event Action OnMinuteChanged;
    public event Action OnHourChanged;
    public event Action OnDayChanged;
    public event Action<int, int, Season, int> OnMidnight;
    public event Action OnMonthChanged;
    public event Action OnSeasonChanged;
    public event Action OnYearChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        CurrentHour = Mathf.Clamp(startingHour, 0, hoursPerDay - 1);
        //초기설정
        if (CurrentDay == 0) CurrentDay = 1;
        if (CurrentMonth == 0) CurrentMonth = 1;
        if (CurrentYear == 0) CurrentYear = 1;
    }

    private void Update()
    {
        if (IsPaused) return;

        timer += Time.deltaTime;
        if (timer >= realSecondsPerGameMinute)
        {
            timer = 0f;
            AdvanceMinute();
        }
    }

    private void AdvanceMinute()
    {
        if (SleepFatigueStatus.IsActive)
        {
            int remaining = SleepFatigueStatus.RemainingMinutes - 1;
            SleepFatigueStatus = remaining == 0 ? default : new SleepFatigue(remaining, SleepFatigueStatus.PenaltyPercent);
        }

        if (!isSleeping && GameplayTestSettings.UsesRestaurantProgression)
        {
            MinutesAwake = Mathf.Min(2880, MinutesAwake + 1);
            if (MinutesAwake >= 18 * 60)
            {
                SleepFatigueStatus = new SleepFatigue(180, 20);
                if (MinutesAwake == 18 * 60)
                    GameSaveManager.Instance?.SetNotice("오래 깨어 있어 피곤해요. 이동·채집 속도가 20% 감소합니다. 침대에서 쉬세요.");
            }
        }
        CurrentMinute++;
        if (CurrentMinute >= minutesPerHour)
        {
            CurrentMinute = 0;
            CurrentHour++;
            if (CurrentHour >= hoursPerDay)
            {
                int completedDay = CurrentDay;
                int completedMonth = CurrentMonth;
                Season completedSeason = CurrentSeason;
                int completedYear = CurrentYear;
                CurrentHour = 0;
                AdvanceDay();
                OnMidnight?.Invoke(completedDay, completedMonth, completedSeason, completedYear);
            }
            OnHourChanged?.Invoke();
        }
        OnMinuteChanged?.Invoke();
    }

    private void AdvanceDay()
    {
        bool newMonth = ++CurrentDay > daysPerMonth;
        bool newSeason = false;
        bool newYear = false;
        if (newMonth)
        {
            CurrentDay = 1;
            newSeason = ++CurrentMonth > monthsPerSeason;
            if (newSeason)
            {
                CurrentMonth = 1;
                CurrentSeason = (Season)(((int)CurrentSeason + 1) % seasonsPerYear);
                newYear = (int)CurrentSeason == 0;
                if (newYear) CurrentYear++;
            }
        }

        OnDayChanged?.Invoke();
        if (newMonth) OnMonthChanged?.Invoke();
        if (newSeason) OnSeasonChanged?.Invoke();
        if (newYear) OnYearChanged?.Invoke();
    }

    internal void SleepUntilWake(int minutes)
    {
        // Apply the new fatigue at wake time. Minute and midnight listeners still see all the time spent asleep.
        timer = 0;
        isSleeping = true;
        try { AdvanceMinutes(minutes); }
        finally { isSleeping = false; }
        MinutesAwake = 0;
        CompletedSleeps++;
        SleepFatigueStatus = SleepFatigue.FromSleep(minutes);
        OnMinuteChanged?.Invoke();
    }

    public void AdvanceMinutes(int minutes)
    {
        for (int i = 0; i < Mathf.Clamp(minutes, 0, 2880); i++) AdvanceMinute();
    }

    internal void RestoreMinutesAwake(int minutes) => MinutesAwake = Mathf.Clamp(minutes, 0, 2880);

    internal void RestoreSleepFatigue(SleepFatigue fatigue) =>
        SleepFatigueStatus = fatigue.IsValid ? fatigue : default;

    public void SetPaused(bool paused) => IsPaused = paused;

    // 세이브/로드용
    public void LoadTime(int minute, int hour, int day, int month, Season season, int year)
    {
        CurrentMinute = Mathf.Clamp(minute, 0, minutesPerHour - 1);
        CurrentHour = Mathf.Clamp(hour, 0, hoursPerDay - 1);
        CurrentDay = Mathf.Clamp(day, 1, daysPerMonth);
        CurrentMonth = Mathf.Clamp(month, 1, monthsPerSeason);
        CurrentSeason = (Season)Mathf.Clamp((int)season, 0, seasonsPerYear - 1);
        CurrentYear = Mathf.Max(1, year);
        timer = 0;
        OnHourChanged?.Invoke();
        OnMinuteChanged?.Invoke();
        OnDayChanged?.Invoke();
        OnMonthChanged?.Invoke();
        OnSeasonChanged?.Invoke();
        OnYearChanged?.Invoke();
    }

    public string GetSeasonKorean() => FormatSeason(CurrentSeason);

    internal static string FormatSeason(Season season)
    {
        return season switch
        {
            Season.Spring => "봄",
            Season.Summer => "여름",
            Season.Autumn => "가을",
            Season.Winter => "겨울",
            _ => ""
        };
    }
}
