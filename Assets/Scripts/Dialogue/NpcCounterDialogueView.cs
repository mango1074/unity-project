using UnityEngine;
using UnityEngine.UI;

public sealed partial class NpcDialogueUI
{
    private RectTransform counterStage;
    private Image counterProps;
    private Text counterHeading, counterSign, counterMoney;

    private void ConfigureCounter()
    {
        frame.name = "CounterDialogueFrame";
        var shade = canvasRoot.transform.Find("DialogueShade").GetComponent<Image>();
        TavernUiTheme.SkinJournalBackdrop(shade);
        var paper = frame.Find("DialogueParchment").GetComponent<Image>();
        TavernUiTheme.SkinLedgerPaper(paper);
        paper.transform.Find("ParchmentGrain").gameObject.SetActive(false);

        var header = ImageBox(frame, "CounterHeader", new Vector2(980, 58), Vector2.zero);
        TavernUiTheme.SkinDark(header); header.raycastTarget = false;
        TopLeft(header.rectTransform, 14, -14, 980, 58);
        counterHeading = Label(header.transform, "CounterHeading", new Vector2(820, 58), Vector2.zero, 28, TavernUiTheme.Cream);
        TopLeft(counterHeading.rectTransform, 18, 0, 820, 58);

        var stage = ImageBox(frame, "CounterStage", new Vector2(960, 240), Vector2.zero);
        counterStage = stage.rectTransform;
        TavernUiTheme.SkinLedgerPaper(stage);
        stage.color = new Color32(208, 187, 148, 255); stage.raycastTarget = false;
        TopLeft(counterStage, 24, -84, 960, 240);
        var sign = ImageBox(counterStage, "CounterSignboard", new Vector2(280, 72), Vector2.zero);
        TavernUiTheme.SkinDark(sign); sign.raycastTarget = false;
        TopLeft(sign.rectTransform, 40, -14, 280, 72);
        counterSign = Label(sign.transform, "CounterSign", new Vector2(256, 32), Vector2.zero, 22, TavernUiTheme.Cream);
        TopLeft(counterSign.rectTransform, 12, -5, 256, 32);
        counterMoney = Label(sign.transform, "CounterMoney", new Vector2(256, 25), Vector2.zero, 17, TavernUiTheme.Gold);
        TopLeft(counterMoney.rectTransform, 12, -39, 256, 25);

        portraitFrame.SetParent(counterStage, false);
        portraitFrame.GetComponent<Image>().enabled = false;
        // Native NPC pixels are enlarged four times; the counter covers only the feet.
        portrait.type = Image.Type.Simple;
        portrait.preserveAspect = false;
        var front = ImageBox(counterStage, "WoodenCounter", new Vector2(960, 160), Vector2.zero);
        front.sprite = Resources.Load<Sprite>("Dialogue/Counter/CounterFront");
        front.type = Image.Type.Simple; front.raycastTarget = false;
        TopLeft(front.rectTransform, 0, -80, 960, 160);
        counterProps = ImageBox(counterStage, "CounterTools", new Vector2(144, 96), Vector2.zero);
        counterProps.type = Image.Type.Simple; counterProps.preserveAspect = true; counterProps.raycastTarget = false;
        TopLeft(counterProps.rectTransform, 664, -8, 144, 96);

        choicesRoot.SetParent(frame, false);
        foreach (var button in choiceButtons) button.transition = Selectable.Transition.None;
        var close = frame.Find("CloseDialogue");
        if (close != null) close.SetAsLastSibling();
        bodyLabel.fontSize = 23;
    }

    private void UpdateCounter(NpcTalker npc)
    {
        var (heading, sign, props) = npc.Conversation.counterRole switch
        {
            NpcCounterRole.StoreBuilder => ("가게 증축 상담소", "증축 · 테이블 · 설비", "BuilderProps"),
            NpcCounterRole.Blacksmith => ("마을 대장간", "모자 · 작업복 · 장비", "ForgeProps"),
            _ => ("조리 도구 공방", "손질 · 가열 · 조리", "KitchenProps")
        };
        counterHeading.text = heading;
        counterSign.text = sign;
        counterMoney.text = MoneyManager.Instance != null ? $"소지금 {MoneyManager.Instance.CurrentMoney:N0}원" : "어서 오세요";
        counterProps.sprite = Resources.Load<Sprite>("Dialogue/Counter/" + props);
        // Use the same full-body sprite as the NPC in the world.
        var renderer = npc.GetComponent<SpriteRenderer>();
        if (renderer != null && renderer.sprite != null) portrait.sprite = renderer.sprite;
        portrait.enabled = portrait.sprite != null;
    }

    private void FitCounter()
    {
        var canvas = (RectTransform)canvasRoot.transform;
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
        frame.sizeDelta = new Vector2(1008, 624);
        frame.localScale = Vector3.one * Mathf.Max(0.1f, Mathf.Min(1f, (canvas.rect.width - 48) / 1008f, (canvas.rect.height - 48) / 624f));
        frame.anchoredPosition = Vector2.zero;
        float width = portrait.sprite != null ? portrait.sprite.rect.width * 4 : 64;
        float height = portrait.sprite != null ? portrait.sprite.rect.height * 4 : 64;
        TopLeft(portraitFrame, (960 - width) * 0.5f, -(104 - height), width, height);
        TopLeft(portrait.rectTransform, 0, 0, width, height);
        TopLeft(nameplate, 36, -340, 360, 38);
        TopLeft(nameLabel.rectTransform, 12, 0, 336, 38);
        TopLeft(bodyLabel.rectTransform, 40, -394, 928, 92);
        TopLeft(choicesRoot, 36, -504, 936, 48);
        int count = Mathf.Max(1, CurrentNode.choices?.Length ?? 0);
        float choiceWidth = (936 - (count - 1) * 12) / count;
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            TopLeft((RectTransform)choiceButtons[i].transform, i * (choiceWidth + 12), 0, choiceWidth, 48);
            TopLeft(choiceLabels[i].rectTransform, 10, 0, choiceWidth - 20, 48);
            choiceLabels[i].fontSize = 21;
        }
        TopLeft(hintLabel.rectTransform, 40, -579, 928, 27);
        hintLabel.fontSize = 17; hintLabel.alignment = TextAnchor.MiddleLeft;
    }
}
