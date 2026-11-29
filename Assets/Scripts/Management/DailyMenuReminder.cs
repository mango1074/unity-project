using UnityEngine;

[DisallowMultipleComponent]
public class DailyMenuReminder : MonoBehaviour
{
    private const string Title = "오늘의 메뉴를 확정하세요";
    private const string Guide = "E로 수첩을 열고 '오늘의 메뉴'에서 요리를 등록한 뒤 확정하면 바로 개점해요.";

    private TutorialPanel panel;
    private FirstDayTutorial tutorial;
    private int dismissedDay = -1;
    private float nextCheck;

    private void Start() => tutorial = FindAnyObjectByType<FirstDayTutorial>();

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.5f;

        StoreManager store = StoreManager.Instance;
        TimeManager clock = TimeManager.Instance;
        GameSaveManager save = GameSaveManager.Instance;
        bool needed = store != null && clock != null && store.UsesDailyMenu && save != null && save.HasSession &&
            !store.IsStoreOpen && !store.DailyMenuConfirmed && store.IsBusinessHour(clock.CurrentHour) &&
            DayOf(clock) != dismissedDay && (tutorial == null || !tutorial.IsRunning);
        if (!needed)
        {
            HidePanel();
            return;
        }

        if (panel == null) panel = TutorialPanel.Create(transform, Dismiss);
        string issue = store.DailyMenu.Count > 0 ? store.DailyMenuConfirmationIssue(store.GetMenuSupply()) : null;
        panel.Show("영업 준비", Title, issue ?? Guide, null);
    }

    private void Dismiss()
    {
        if (TimeManager.Instance != null) dismissedDay = DayOf(TimeManager.Instance);
        HidePanel();
    }

    private void HidePanel()
    {
        if (panel == null) return;
        panel.Close();
        panel = null;
    }

    private static int DayOf(TimeManager clock) =>
        ((clock.CurrentYear * 4 + (int)clock.CurrentSeason) * 13 + clock.CurrentMonth) * 32 + clock.CurrentDay;
}
