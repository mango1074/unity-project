using TMPro;
using UnityEngine;

public class TimeDisplayUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timeText;

    private void Start()
    {
        Debug.Log("[TimeDisplayUI] Start 실행됨");

        if (timeText == null)
        {
            Debug.LogError("[TimeDisplayUI] timeText가 연결되지 않았습니다! Inspector에서 TimeText 오브젝트를 드래그해서 연결해주세요.");
            return;
        }

        if (TimeManager.Instance == null)
        {
            Debug.LogError("[TimeDisplayUI] TimeManager.Instance가 null입니다! 씬에 TimeManager 오브젝트가 있는지, 스크립트가 붙어있는지 확인해주세요.");
            return;
        }

        TimeManager.Instance.OnMinuteChanged += UpdateTimeDisplay;
        UpdateTimeDisplay();
        Debug.Log("[TimeDisplayUI] 구독 및 첫 업데이트 완료");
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