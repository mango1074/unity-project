using UnityEngine;
using UnityEngine.UI;

public sealed partial class NpcDialogueUI
{
    private NpcDialoguePresentation activePresentation;
    private Text ledgerHeading, ledgerSubheading, ledgerSection, ledgerPrompt;
    private RectTransform ledgerRule, ledgerClip, ledgerStamp;

    private void BuildPresentation(NpcTalker npc)
    {
        var presentation = npc.Conversation.presentation;
        if (canvasRoot != null && activePresentation == presentation) return;
        if (canvasRoot != null)
        {
            canvasRoot.SetActive(false);
            Destroy(canvasRoot);
        }
        activePresentation = presentation;
        BuildUI(npc.DialogueFont);
        if (activePresentation == NpcDialoguePresentation.LedgerOrder) ConfigureLedger();
        else if (activePresentation == NpcDialoguePresentation.Counter) ConfigureCounter();
    }

    private void ConfigureLedger()
    {
        frame.name = "LedgerDialogueFrame";
        var paper = frame.Find("DialogueParchment").GetComponent<Image>();
        paper.sprite = Resources.Load<Sprite>("Dialogue/LedgerPaper");
        paper.type = Image.Type.Sliced;
        var grain = paper.transform.Find("ParchmentGrain").GetComponent<Image>();
        grain.color = new Color(1f, 1f, 1f, 0.12f);
        nameplate.GetComponent<Image>().enabled = false;
        nameLabel.color = TavernUiTheme.Ink;
        nameLabel.fontSize = 22;
        var clip = ImageBox(frame, "LedgerClip", new Vector2(100, 50), Vector2.zero);
        clip.sprite = Resources.Load<Sprite>("Dialogue/LedgerClip");
        clip.preserveAspect = true; clip.raycastTarget = false;
        ledgerClip = clip.rectTransform;
        var stamp = ImageBox(frame, "CookingStamp", new Vector2(56, 56), Vector2.zero);
        stamp.sprite = Resources.Load<Sprite>("Dialogue/LedgerStamp");
        stamp.preserveAspect = true; stamp.raycastTarget = false;
        stamp.color = new Color(1f, 1f, 1f, 0.65f);
        ledgerStamp = stamp.rectTransform;
        ledgerHeading = Label(frame, "LedgerHeading", new Vector2(450, 42), Vector2.zero, 28, TavernUiTheme.Ink);
        ledgerHeading.text = "마을 상담 주문서";
        ledgerSubheading = Label(frame, "LedgerSubheading", new Vector2(450, 26), Vector2.zero, 16, new Color32(138, 96, 58, 255));
        ledgerSubheading.text = "TAVERN  ·  마을 안내 기록";
        ledgerSection = Label(frame, "LedgerSection", new Vector2(400, 24), Vector2.zero, 16, new Color32(138, 96, 58, 255));
        ledgerSection.text = "상담 내용";
        ledgerPrompt = Label(frame, "LedgerPrompt", new Vector2(500, 24), Vector2.zero, 16, new Color32(138, 96, 58, 255));
        var rule = ImageBox(frame, "LedgerRule", new Vector2(690, 2), Vector2.zero);
        rule.color = new Color(0.55f, 0.37f, 0.2f, 0.35f); rule.raycastTarget = false;
        ledgerRule = rule.rectTransform;
        choicesRoot.SetParent(frame, false);
        var choiceSprite = Resources.Load<Sprite>("Dialogue/LedgerChoice");
        foreach (var button in choiceButtons)
        {
            button.image.sprite = choiceSprite;
            button.image.type = Image.Type.Sliced;
            button.transition = Selectable.Transition.None;
        }
        foreach (var label in choiceLabels) label.fontSize = 21;
    }

    private void FitLedger()
    {
        var canvasRect = canvasRoot.transform as RectTransform;
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
        frame.sizeDelta = new Vector2(760, 660);
        float scale = Mathf.Min(1f, (canvasRect.rect.width - 48f) / 760f, (canvasRect.rect.height - 72f) / 660f);
        frame.localScale = Vector3.one * Mathf.Max(0.1f, scale);
        float maxOffset = Mathf.Max(0f, (canvasRect.rect.width - 760f * scale) * 0.5f - 24f);
        frame.anchoredPosition = new Vector2(Mathf.Min(110f, maxOffset), 0f);
        TopLeft(portraitFrame, 34, -54, 90, 112);
        BottomLeft(portrait.rectTransform);
        portrait.rectTransform.anchoredPosition = new Vector2(9, 10);
        portrait.rectTransform.sizeDelta = new Vector2(72, 92);
        TopLeft(ledgerHeading.rectTransform, 154, -54, 500, 42);
        TopLeft(ledgerSubheading.rectTransform, 154, -97, 500, 26);
        TopLeft(nameplate, 154, -128, 500, 32);
        nameLabel.rectTransform.anchoredPosition = Vector2.zero;
        nameLabel.rectTransform.sizeDelta = new Vector2(500, 32);
        TopLeft(ledgerRule, 34, -180, 692, 2);
        TopLeft(ledgerSection.rectTransform, 40, -188, 650, 24);
        TopLeft(bodyLabel.rectTransform, 40, -218, 680, 104);
        bodyLabel.fontSize = 23;
        TopLeft(ledgerPrompt.rectTransform, 40, -336, 650, 24);
        ledgerPrompt.text = IsTyping ? "기록 중…" : VisibleChoiceCount > 0 ? "아래 항목에서 답변을 골라 주세요" : "Space / 클릭으로 이야기를 이어갑니다";
        TopLeft(choicesRoot, 40, -369, 680, (CurrentNode.choices?.Length ?? 0) * 50f);
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            TopLeft(choiceButtons[i].transform as RectTransform, 0, -i * 50f, 680, 44);
            choiceLabels[i].rectTransform.anchoredPosition = new Vector2(16, 0);
            choiceLabels[i].rectTransform.sizeDelta = new Vector2(648, 44);
        }
        BottomLeft(hintLabel.rectTransform);
        hintLabel.rectTransform.anchoredPosition = new Vector2(40, 28);
        hintLabel.rectTransform.sizeDelta = new Vector2(590, 28);
        hintLabel.alignment = TextAnchor.MiddleLeft; hintLabel.fontSize = 16;
        ledgerClip.anchorMin = ledgerClip.anchorMax = new Vector2(0.5f, 1f);
        ledgerClip.pivot = new Vector2(0.5f, 1f); ledgerClip.anchoredPosition = new Vector2(0, 8);
        ledgerStamp.anchorMin = ledgerStamp.anchorMax = new Vector2(1f, 0f);
        ledgerStamp.pivot = new Vector2(1f, 0f); ledgerStamp.anchoredPosition = new Vector2(-34, 30);
    }

    private void StyleLedgerChoice(int index, bool selected)
    {
        choiceLabels[index].text = (selected ? "> " : "  ") + (index + 1).ToString("00") + "   " + CurrentNode.choices[index].label;
        choiceButtons[index].image.color = selected ? new Color32(255, 245, 210, 255) : new Color32(238, 219, 183, 255);
    }

    private static void TopLeft(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = Vector2.up;
        rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
