using System;
using UnityEngine;

public class TimeManager : MonoBehaviour
{
    public static TimeManager Instance { get; private set; }

    [Header("시간 설정")]
    [SerializeField] private float realSecondsPerGameMinute = 0.625f; // 15분 = 24시간 기준
    [SerializeField] private int minutesPerHour = 60;
    [SerializeField] private int hoursPerDay = 24;
    [SerializeField] private int daysPerSeason = 30;
    [SerializeField] private int seasonsPerYear = 4;

    [Header("디버그용")]
    [SerializeField] private int debugMinute;
    [SerializeField] private int debugHour;
    [SerializeField] private int debugDay;
    [SerializeField] private int debugSeason;
    [SerializeField] private int debugYear;

    public int CurrentMinute { get; private set; }
    public int CurrentHour { get; private set; }
    public int CurrentDay { get; private set; }
    public int CurrentSeason { get; private set; }
    public int CurrentYear { get; private set; }
    public bool IsPaused { get; private set; }

    private float timer;

    public event Action OnMinuteChanged;
    public event Action OnHourChanged;
    public event Action OnDayChanged;
    public event Action OnSeasonChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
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

        //인스펙터
        debugMinute = CurrentMinute;
        debugHour = CurrentHour;
        debugDay = CurrentDay;
        debugSeason = CurrentSeason;
        debugYear = CurrentYear;
    }

    private void AdvanceMinute()
    {
        CurrentMinute++;
        OnMinuteChanged?.Invoke();

        if (CurrentMinute >= minutesPerHour)
        {
            CurrentMinute = 0;
            CurrentHour++;
            OnHourChanged?.Invoke();

            if (CurrentHour >= hoursPerDay)
            {
                CurrentHour = 0;
                CurrentDay++;
                OnDayChanged?.Invoke();

                if (CurrentDay >= daysPerSeason)
                {
                    CurrentDay = 0;
                    CurrentSeason++;
                    OnSeasonChanged?.Invoke();

                    if (CurrentSeason >= seasonsPerYear)
                    {
                        CurrentSeason = 0;
                        CurrentYear++;
                    }
                }
            }
        }
    }

    public void SetPaused(bool paused) => IsPaused = paused;

    public void LoadTime(int minute, int hour, int day, int season, int year)
    {
        CurrentMinute = minute;
        CurrentHour = hour;
        CurrentDay = day;
        CurrentSeason = season;
        CurrentYear = year;
    }
}