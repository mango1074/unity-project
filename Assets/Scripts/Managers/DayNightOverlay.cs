using UnityEngine;
using UnityEngine.UI;

public class DayNightOverlay : MonoBehaviour
{
    [SerializeField] private Image overlayImage;
    [SerializeField, Range(0f, 1f)] private float maxNightAlpha = 0.6f;

    private void Start()
    {
        if (TimeManager.Instance == null)
        {
            Debug.LogError("[DayNightOverlay] TimeManager.Instance가 null입니다.");
            return;
        }

        TimeManager.Instance.OnMinuteChanged += UpdateOverlay;
        CLickTeleport.Transitioned += UpdateAfterTravel;
        UpdateOverlay();
    }

    private void OnDestroy()
    {
        CLickTeleport.Transitioned -= UpdateAfterTravel;
        if (TimeManager.Instance != null)
        {
            TimeManager.Instance.OnMinuteChanged -= UpdateOverlay;
        }
    }

    private void UpdateAfterTravel(Vector2 previous, Vector2 current)
    {
        if (WorkshopRoom.FindAt(previous) != WorkshopRoom.FindAt(current))
            UpdateOverlay();
    }

    internal void UpdateOverlay()
    {
        var clock = TimeManager.Instance;
        if (overlayImage == null || clock == null)
        {
            return;
        }

        bool useDaylight = StoreExpansionManager.Instance?.PlacementMode?.IsOpen == true ||
            (Manager.Instance?.player != null && WorkshopRoom.FindAt(Manager.Instance.player.transform.position) != null);
#if UNITY_EDITOR
        useDaylight |= Manager.Instance != null && Manager.Instance.DisableDayNightOverlayForTesting;
#endif
        if (useDaylight)
        {
            Color clearColor = overlayImage.color;
            clearColor.a = 0f;
            overlayImage.color = clearColor;
            return;
        }
        float hourFraction = (clock.CurrentHour + clock.CurrentMinute / 60f) / 24f;

        // 정오(0.5)에 가장 밝고, 자정(0/1)에 가장 어두운 코사인 곡선
        float brightness = (Mathf.Cos((hourFraction - 0.5f) * 2f * Mathf.PI) + 1f) * 0.5f;
        float darkness = 1f - brightness;

        Color color = overlayImage.color;
        color.a = darkness * maxNightAlpha;
        overlayImage.color = color;
    }
}
