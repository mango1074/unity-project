using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class StoreSleepWindow
{
    private readonly GameObject root;
    private readonly Text currentTime, wakeTime, sleepDuration, outcome, note, sleepButtonText;
    private readonly Button earlier, later, sleepButton;
    internal bool IsOpen => root.activeSelf;

    internal StoreSleepWindow(Transform parent, Sprite bed, Action<int> changeHour, Action sleep, Action close)
    {
        root = new GameObject("SleepWindow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(parent, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 162;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 800);
        scaler.matchWidthOrHeight = 1f;
        TavernUiTheme.ConfigureCanvas(scaler);
        var backdrop = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        backdrop.transform.SetParent(root.transform, false);
        var backdropRect = backdrop.rectTransform;
        backdropRect.anchorMin = Vector2.zero;
        backdropRect.anchorMax = Vector2.one;
        backdropRect.offsetMin = backdropRect.offsetMax = Vector2.zero;
        TavernUiTheme.SkinModalBackdrop(backdrop, new Color(0.12f, 0.07f, 0.04f, 0.54f));

        var font = GameFonts.Resolve(null);
        var frame = StoreEditorControls.Rect(backdropRect, "Bedside", 0, 0, 546, 374);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
        frame.anchoredPosition = Vector2.zero;
        TavernUiTheme.SkinDark(frame.gameObject.AddComponent<Image>());
        var paper = StoreEditorControls.Rect(frame, "Paper", 11, 57, 524, 306);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());

        StoreEditorControls.Label(frame, "Title", "침실", font, 24, 11, 210, 40, 25, TavernUiTheme.Cream);
        StoreEditorControls.Button(frame, "Close", "닫기", font, 453, 14, 69, 32, close);
        if (bed != null)
        {
            var icon = StoreEditorControls.Rect(paper, "Bed", 22, 13, 53, 65).gameObject.AddComponent<Image>();
            icon.sprite = bed;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
        }

        currentTime = StoreEditorControls.Label(paper, "Now", "", font, 87, 15, 406, 30, 20, TavernUiTheme.Ink);
        StoreEditorControls.Label(paper, "Label", "기상 시각", font, 87, 47, 113, 32, 18, TavernUiTheme.Ink);
        earlier = StoreEditorControls.Button(paper, "Earlier", "−1시간", font, 87, 85, 83, 38, () => changeHour(-1));
        wakeTime = StoreEditorControls.Label(paper, "Wake", "", font, 178, 85, 181, 38, 24, TavernUiTheme.Ink);
        wakeTime.alignment = TextAnchor.MiddleCenter;
        later = StoreEditorControls.Button(paper, "Later", "+1시간", font, 367, 85, 83, 38, () => changeHour(1));

        var resultFrame = StoreEditorControls.Rect(paper, "Result", 20, 137, 484, 76);
        TavernUiTheme.SkinSolidInset(resultFrame.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);
        sleepDuration = StoreEditorControls.Label(resultFrame, "Duration", "", font, 12, 5, 460, 32, 19, TavernUiTheme.Ink);
        outcome = StoreEditorControls.Label(resultFrame, "Outcome", "", font, 12, 36, 460, 31, 17, TavernUiTheme.Ink);
        note = StoreEditorControls.Label(paper, "Notice", "", font, 23, 214, 478, 42, 15, TavernUiTheme.Ink);
        sleepButton = StoreEditorControls.Button(paper, "Sleep", "자기", font, 94, 257, 336, 37, sleep);
        sleepButtonText = sleepButton.GetComponentInChildren<Text>();
        root.SetActive(false);
    }

    internal void Show() => root.SetActive(true);

    internal void Hide()
    {
        if (!root.activeSelf) return;
        var events = EventSystem.current;
        var selected = events?.currentSelectedGameObject;
        if (selected != null && selected.transform.IsChildOf(root.transform)) events.SetSelectedGameObject(null);
        root.SetActive(false);
    }

    internal void SetTime(string now, string wake, string duration, SleepFatigue fatigue, SleepFatigue current,
        bool closing, bool confirming, bool remaining, bool canDecrease, bool canIncrease)
    {
        currentTime.text = $"현재 {now}";
        wakeTime.text = wake;
        sleepDuration.text = $"수면 시간  {duration}";
        outcome.text = fatigue.IsActive
            ? $"피로  {StoreBedroom.FormatDuration(fatigue.RemainingMinutes)} 동안 {(GameplayTestSettings.UsesRestaurantProgression ? "이동·채집" : "채집")} 속도 -{fatigue.PenaltyPercent}%"
            : "피로 없이 일어나요.";
        outcome.color = fatigue.IsActive ? TavernUiTheme.WarningInk : TavernUiTheme.Ink;
        if (closing)
        {
            bool normal = StoreManager.Instance?.MayFinishFirstDinner() == true;
            string penalty = normal ? "첫 영업 정상 마감 · 평점 차감 없음" :
                $"조기 마감 시 평점 −{StoreRatingManager.EarlyCloseRatingCost:0.0}";
            note.text = remaining ? penalty + "\n남은 손님을 응대한 뒤 잘 수 있어요." : penalty;
            sleepButtonText.text = confirming ? (remaining ? "조기 마감" : "마감하고 자기") : "영업 마감 후 자기";
        }
        else
        {
            note.text = remaining ? "남은 손님을 응대한 뒤 잘 수 있어요."
                : current.IsActive ? $"현재 피로가 {StoreBedroom.FormatDuration(current.RemainingMinutes)} 남아 있어요." : "";
            sleepButtonText.text = "자기";
        }
        sleepButton.interactable = closing || !remaining;
        earlier.interactable = canDecrease;
        later.interactable = canIncrease;
    }
}
