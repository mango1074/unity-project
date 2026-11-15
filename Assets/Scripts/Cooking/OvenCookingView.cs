using UnityEngine;
using UnityEngine.UI;

internal sealed class OvenCookingView
{
    private readonly Image fill;
    private readonly RectTransform targetZone;
    private readonly Text barLabel;
    private readonly Text closeHint;

    internal static OvenCookingView Attach(Slider slider, Image fill, Text status)
    {
        if (slider == null || fill == null || status == null || slider.fillRect == null) return null;
        var card = slider.transform.parent as RectTransform;
        var title = card?.Find("TitleText")?.GetComponent<Text>();
        var stage = card?.Find("VisualStage") as RectTransform;
        var track = slider.transform.Find("Background")?.GetComponent<Image>();
        if (title == null || stage == null || track == null) return null;

        return new OvenCookingView(card, title, stage, slider, track, fill, status);
    }

    private OvenCookingView(RectTransform card, Text title, RectTransform stage, Slider slider, Image track,
        Image fill, Text status)
    {
        this.fill = fill;
        TavernUiTheme.SkinLedger(card);
        card.Find("Accent")?.gameObject.SetActive(false);
        card.Find("HintText")?.gameObject.SetActive(false);
        stage.Find("StageBackdrop")?.gameObject.SetActive(false);
        stage.Find("CounterSurface")?.gameObject.SetActive(false);

        var header = AddImage(card, "OvenHeader");
        Place(header.rectTransform, 0, 270, 712, 76);
        header.transform.SetSiblingIndex(title.transform.GetSiblingIndex());
        TavernUiTheme.SkinDark(header);

        var icon = AddImage(header.transform, "Flame");
        icon.sprite = Resources.Load<Sprite>("TavernUI/OvenHeaderFlame");
        icon.enabled = icon.sprite != null;
        icon.preserveAspect = true;
        Place(icon.rectTransform, -310, 0, 38, 38);

        title.color = TavernUiTheme.Cream;
        title.fontStyle = FontStyle.Bold;
        title.fontSize = 34;
        title.alignment = TextAnchor.MiddleLeft;
        Place(title.rectTransform, 26, 270, 600, 60);

        var worktop = AddImage(card, "OvenWorktop");
        Place(worktop.rectTransform, 0, 6, 622, 410);
        worktop.transform.SetSiblingIndex(stage.GetSiblingIndex());
        TavernUiTheme.SkinSolidInset(worktop, TavernUiTheme.PanelPaper);

        Place((RectTransform)slider.transform, 0, -166, 500, 42);
        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        TavernUiTheme.SkinSolidInset(track, new Color32(61, 38, 34, 255));
        fill.sprite = null;
        fill.overrideSprite = null;
        fill.type = Image.Type.Simple;

        var target = AddImage(slider.fillRect.parent, "TargetZone");
        target.color = new Color32(160, 212, 121, 255);
        targetZone = target.rectTransform;

        var label = new GameObject("OvenProgressLabel", typeof(RectTransform), typeof(Text), typeof(Shadow));
        barLabel = label.GetComponent<Text>();
        barLabel.transform.SetParent(slider.transform, false);
        barLabel.font = title.font;
        barLabel.fontSize = 21;
        barLabel.fontStyle = FontStyle.Bold;
        barLabel.color = TavernUiTheme.Cream;
        barLabel.alignment = TextAnchor.MiddleCenter;
        barLabel.raycastTarget = false;
        barLabel.rectTransform.anchorMin = Vector2.zero;
        barLabel.rectTransform.anchorMax = Vector2.one;
        barLabel.rectTransform.offsetMin = new Vector2(4, 0);
        barLabel.rectTransform.offsetMax = new Vector2(-4, -4);

        status.color = TavernUiTheme.Ink;
        Place(status.rectTransform, 0, -232, 660, 58);
        closeHint = card.Find("CloseHintText")?.GetComponent<Text>();
        if (closeHint != null) Place(closeHint.rectTransform, 0, -285, 630, 32);
    }

    internal void Refresh(CookingStationPhase phase, bool cooking, float targetStart, float targetEnd)
    {
        targetZone.gameObject.SetActive(cooking);
        targetZone.anchorMin = new Vector2(targetStart, 1);
        targetZone.anchorMax = new Vector2(targetEnd, 1);
        targetZone.offsetMin = new Vector2(0, -6);
        targetZone.offsetMax = Vector2.zero;

        if (closeHint != null)
            closeHint.text = cooking ? "Esc 자리 비우기 · X 굽기 취소" : "Esc 닫기";

        barLabel.text = phase switch
        {
            CookingStationPhase.Baking => "굽는 중",
            CookingStationPhase.ReadySoon => "곧 적정 구간",
            CookingStationPhase.Ready => "적정 구간",
            CookingStationPhase.Late => "적정 구간 지남",
            CookingStationPhase.Complete => "굽기 완료",
            CookingStationPhase.LowerGrade => "굽기 완료 · 늦게 꺼냄",
            CookingStationPhase.Failed => "굽기 실패",
            _ => "굽기 대기"
        };
        fill.color = CookingStationIndicator.PhaseColor(phase);
    }

    private static Image AddImage(Transform parent, string name)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        return image;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
