using UnityEngine;

[DisallowMultipleComponent]
public sealed class FirstDayTownFeatures : MonoBehaviour
{
    [SerializeField] private GameObject[] unlockAfterFirstDay = System.Array.Empty<GameObject>();

    private TimeManager clock;

    private void Start()
    {
        clock = TimeManager.Instance;
        if (clock == null) return;

        clock.OnDayChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (clock != null) clock.OnDayChanged -= Refresh;
    }

    private void Refresh()
    {
        bool firstDay = clock.CurrentYear == 1 && clock.CurrentSeason == Season.Spring &&
            clock.CurrentMonth == 1 && clock.CurrentDay == 1;
        bool visible = !firstDay;
        foreach (var feature in unlockAfterFirstDay)
            if (feature != null && feature.activeSelf != visible)
                feature.SetActive(visible);
    }
}
