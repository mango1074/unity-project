using TMPro;
using UnityEngine;

public class TimeDisplayUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timeText;

    private void Start()
    {
        TimeManager.Instance.OnMinuteChanged += UpdateTimeDisplay;
        UpdateTimeDisplay();
    }

    private void OnDestroy()
    {
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnMinuteChanged -= UpdateTimeDisplay;
        }
    }

    private void UpdateTimeDisplay()
    {
        int hour = TimeManager.Instance.CurrentHour;
        int minute = TimeManager.Instance.CurrentMinute;

        string period = hour < 12 ? "AM" : "PM";
        int displayHour = hour % 12;
        if (displayHour == 0) displayHour = 12;

        timeText.text = $"{period} {displayHour}:{minute:D2}";
    }
}