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

    private float timer;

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
        CurrentMinute++;

        if (CurrentMinute >= minutesPerHour)
        {
            CurrentMinute = 0;
            CurrentHour++;
            OnHourChanged?.Invoke();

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
        }

        OnMinuteChanged?.Invoke();
    }

    private void AdvanceDay()
    {
        CurrentDay++;
        OnDayChanged?.Invoke();

        if (CurrentDay > daysPerMonth)
        {
            CurrentDay = 1;
            AdvanceMonth();
        }
    }

    private void AdvanceMonth()
    {
        CurrentMonth++;
        OnMonthChanged?.Invoke();

        if (CurrentMonth > monthsPerSeason)
        {
            CurrentMonth = 1;
            AdvanceSeason();
        }
    }

    private void AdvanceSeason()
    {
        int nextSeason = ((int)CurrentSeason + 1) % seasonsPerYear;
        CurrentSeason = (Season)nextSeason;
        OnSeasonChanged?.Invoke();

        if (nextSeason == 0) 
        {
            CurrentYear++;
            OnYearChanged?.Invoke();
        }
    }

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
