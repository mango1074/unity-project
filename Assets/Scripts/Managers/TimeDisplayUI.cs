using TMPro;
using UnityEngine;

public class TimeDisplayUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timeText;   // 시:분 표시용
    [SerializeField] private TextMeshProUGUI dateText;   // 년/계절/월/일 표시용

    private void Start()
    {
        if (TimeManager.Instance == null)
        {
            Debug.LogError("[TimeDisplayUI] TimeManager.Instance가 null입니다.");
            return;
        }

        TimeManager.Instance.OnMinuteChanged += UpdateTimeDisplay;
        TimeManager.Instance.OnDayChanged += UpdateDateDisplay;
        TimeManager.Instance.OnMonthChanged += UpdateDateDisplay;
        TimeManager.Instance.OnSeasonChanged += UpdateDateDisplay;
        TimeManager.Instance.OnYearChanged += UpdateDateDisplay;

        UpdateTimeDisplay();
        UpdateDateDisplay();
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnMinuteChanged -= UpdateTimeDisplay;
            TimeManager.Instance.OnDayChanged -= UpdateDateDisplay;
            TimeManager.Instance.OnMonthChanged -= UpdateDateDisplay;
            TimeManager.Instance.OnSeasonChanged -= UpdateDateDisplay;
            TimeManager.Instance.OnYearChanged -= UpdateDateDisplay;
        }
    }

    private void UpdateTimeDisplay()
    {
        if (timeText == null) return;

        int hour = TimeManager.Instance.CurrentHour;
        int minute = TimeManager.Instance.CurrentMinute;

        string period = hour < 12 ? "AM" : "PM";
        int displayHour = hour % 12;
        if (displayHour == 0) displayHour = 12;

        timeText.text = $"{period} {displayHour}:{minute:D2}";
        if (GameplayTestSettings.UsesRestaurantProgression && TimeManager.Instance.SleepFatigueStatus.IsActive)
            timeText.text += $"  피로 -{TimeManager.Instance.SleepFatigueStatus.PenaltyPercent}%";
    }

    private void UpdateDateDisplay()
    {
        if (dateText == null) return;

        int year = TimeManager.Instance.CurrentYear;
        string season = TimeManager.Instance.GetSeasonKorean();
        int month = TimeManager.Instance.CurrentMonth;
        int day = TimeManager.Instance.CurrentDay;

        dateText.text = $"{year}년차 {season} {month}월 {day}일";
    }
}
