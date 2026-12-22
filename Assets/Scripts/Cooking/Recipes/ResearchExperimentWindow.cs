using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class ResearchExperimentWindow
{
    private const float GaugeStart = 32f;
    private const float GaugeWidth = 480f;
    private static readonly Color HeatFill = new Color32(252, 140, 73, 255);
    private static readonly Color SoakFill = new Color32(104, 195, 238, 255);
    private static readonly Color NoteFill = new Color32(234, 181, 107, 255);
    private static readonly Color CompleteFill = new Color32(157, 229, 122, 255);
    private static readonly Color TutorialBlinkColor = new Color32(95, 245, 120, 255);
    private static readonly string[] Sections = { "표면", "경계", "안쪽" };
    private readonly RectTransform frame, target, needle;
    private readonly Image fill;
    private readonly ResearchWorkbenchView workbench;
    private readonly Text title, instruction, progress, feedback;
    private readonly Button[] actions = new Button[3];
    private readonly ResearchHoldButton hold;
    private readonly Action backToNotebook;

    private bool guidedSample;
    private int missedAttempts;
    private RecipeResearch.Test originalTest;

    private void AdjustPracticeRange()
    {
        if (!guidedSample) return;
        bool first = RecipeBookManager.Instance.ResearchObservations(sampleForPractice) == 0;
        float scale = missedAttempts >= 3 ? 2f : first ? 1.5f : 1.25f;
        float width = Mathf.Min(1f, (originalTest.Maximum - originalTest.Minimum) * scale);
        float start = Mathf.Clamp((originalTest.Minimum + originalTest.Maximum - width) * .5f, 0, 1 - width);
        test = new RecipeResearch.Test(originalTest.Mode, originalTest.Name, originalTest.Result, start, start + width);
    }

    private Item sampleForPractice;
    private void MissedAttempt()
    {
        if (!guidedSample || ++missedAttempts != 3) return;
        AdjustPracticeRange();
        feedback.text = "연습을 위해 초록 구간을 넓혔어요.";
    }

    private RecipeResearch.Test test;
    private ResearchMaterialReaction reaction;
    private Action record, nextExperiment, trackTrial;
    private string nextExperimentLabel;
    private bool recorded;
    private float value, steady;
    private bool immersed, finished;
    private int round, pinches, mixing, locations;

    internal bool IsOpen => frame.gameObject.activeSelf;

    internal ResearchExperimentWindow(Transform parent, Font font, Action close)
    {
        backToNotebook = close;
        frame = StoreEditorControls.Rect(parent, "ResearchExperiment", 0, 0, 740, 522);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
        frame.anchoredPosition = Vector2.zero;
        TavernUiTheme.SkinDark(frame.gameObject.AddComponent<Image>());
        var paper = StoreEditorControls.Rect(frame, "Paper", 11, 55, 718, 455);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
        title = StoreEditorControls.Label(frame, "Title", "", font, 23, 7, 608, 40, 24, TavernUiTheme.Cream);
        StoreEditorControls.Button(frame, "Back", "노트로", font, 650, 11, 70, 31, close);
        instruction = StoreEditorControls.Label(paper, "Instructions", "", font, 25, 10, 662, 48, 19, TavernUiTheme.Ink);
        workbench = new ResearchWorkbenchView(paper, 103, 61);
        var rail = GaugePart(paper, "Gauge", "Track", 87, 218, 544, 60).rectTransform;
        target = GaugePart(rail, "Target", "Target", GaugeStart, 16, 0, 12).rectTransform;
        fill = GaugePart(rail, "Fill", "Fill", GaugeStart, 28, GaugeWidth, 16);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        needle = GaugePart(rail, "Needle", "Needle", GaugeStart - 10, 4, 20, 48).rectTransform;
        progress = StoreEditorControls.Label(paper, "Progress", "", font, 31, 279, 654, 26, 17, TavernUiTheme.Ink);
        progress.alignment = TextAnchor.MiddleCenter;
        feedback = StoreEditorControls.Label(paper, "Observation", "", font, 41, 304, 635, 67, 18, TavernUiTheme.Ink);
        feedback.alignment = TextAnchor.MiddleCenter;
        feedback.resizeTextForBestFit = true;
        feedback.resizeTextMinSize = 14;
        feedback.resizeTextMaxSize = 18;
        for (int i = 0; i < actions.Length; i++)
        {
            int index = i;
            actions[i] = StoreEditorControls.Button(paper, "Action" + i, "", font, 41 + i * 214, 373, 205, 48, () => Use(index));
        }
        hold = actions[0].gameObject.AddComponent<ResearchHoldButton>();
        frame.gameObject.SetActive(false);
    }

    private static Image GaugePart(Transform parent, string name, string asset, float x, float y, float width, float height)
    {
        var image = StoreEditorControls.Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.sprite = Resources.Load<Sprite>("StoreFurniture/ResearchGauge" + asset);
        image.raycastTarget = false;
        return image;
    }

    internal void Begin(Item sample, RecipeResearch.Test experiment, Action onRecord)
    {
        originalTest = test = experiment;
        missedAttempts = 0;
        sampleForPractice = sample;
        guidedSample = FirstDayTutorial.Guided && sample.itemId == RecipeResearch.Nightcap &&
            !RecipeBookManager.Instance.IsMaterialResearched(sample);
        AdjustPracticeRange();
        record = onRecord;
        nextExperiment = trackTrial = null;
        nextExperimentLabel = null;
        recorded = false;
        reaction = RecipeResearch.Reaction(sample);
        value = steady = 0;
        round = pinches = mixing = locations = 0;
        immersed = finished = false;
        workbench.Show(test.Mode, sample.icon, reaction);
        title.text = sample.itemName + " · " + test.Name;
        feedback.text = "";
        instruction.text = test.Mode switch
        {
            ResearchExperimentMode.Heat => "불 버튼 또는 Space를 누르면 온도가 올라가요. 초록 구간에서 온도를 잠시 유지하세요.",
            ResearchExperimentMode.Soak => "시료를 물에 담근 뒤 반응이 초록 구간에 들어오면 꺼내세요.",
            ResearchExperimentMode.Blend => "첫 시료에 한 번, 두 번째 시료에 두 번 넣으세요. 각각 두 번 저어 비교해요.",
            _ => "돋보기로 표면, 경계, 안쪽을 차례로 살펴보고 차이를 확인하세요."
        };
        frame.gameObject.SetActive(true);
        Refresh();
    }

    internal void Hide()
    {
        record = nextExperiment = trackTrial = null;
        for (int i = 0; i < actions.Length; i++) actions[i].image.color = Color.white;
        frame.gameObject.SetActive(false);
    }

    internal void ShowRecorded(string message, string nextName, Action next, Action trial)
    {
        recorded = true;
        record = null;
        nextExperiment = next;
        trackTrial = trial;
        nextExperimentLabel = nextName;
        feedback.text = message;
        Refresh();
    }

    internal void Tick(float dt)
    {
        if (!IsOpen || test == null) return;
        if (!finished) TickExperiment(dt);
        UpdateWorkbench(dt);
        UpdateTutorialHighlight();
    }

    private void TickExperiment(float dt)
    {
        switch (test.Mode)
        {
            case ResearchExperimentMode.Heat:
                bool heating = hold.IsHeld || Keyboard.current?.spaceKey.isPressed == true;
                value = Mathf.Clamp01(value + dt * (heating ? .34f : -.24f));
                if (InTarget) steady += dt;
                else
                {
                    if (steady > 0) MissedAttempt();
                    steady = 0;
                }
                if (steady >= 1.65f) { Finish(); return; }
                if (heating && value > test.Maximum + .055f)
                    feedback.text = RecipeResearch.HeatFailure(reaction);
                if (InTarget) feedback.text = RecipeResearch.HeatResponse(reaction);
                RefreshGauge();
                break;
            case ResearchExperimentMode.Soak when immersed:
                value += dt / 6.1f;
                if (value > test.Maximum)
                {
                    immersed = false;
                    value = 0;
                    feedback.text = RecipeResearch.SoakFailure(reaction, late: true);
                    MissedAttempt();
                    Refresh();
                }
                else RefreshGauge();
                break;
        }
    }

    private bool InTarget => value >= test.Minimum && value <= test.Maximum;

    private void UpdateWorkbench(float dt) =>
        workbench.Render(dt, value, immersed && !finished, InTarget, value > test.Maximum + .055f, pinches, locations);

    private void Use(int action)
    {
        if (finished)
        {
            if (!recorded)
            {
                if (action == 0) record?.Invoke();
                return;
            }
            if (action == 0) backToNotebook();
            else if (action == 1) nextExperiment?.Invoke();
            else if (action == 2) trackTrial?.Invoke();
            return;
        }

        switch (test.Mode)
        {
            case ResearchExperimentMode.Soak:
                if (action != 0) break;
                if (!immersed)
                {
                    immersed = true;
                    value = 0;
                    feedback.text = "시료에서 색과 향이 물로 퍼져요.";
                }
                else if (InTarget) Finish();
                else
                {
                    immersed = false;
                    value = 0;
                    feedback.text = RecipeResearch.SoakFailure(reaction, late: false);
                    MissedAttempt();
                }
                break;
            case ResearchExperimentMode.Blend:
                Blend(action);
                break;
            case ResearchExperimentMode.Inspect:
                int location = 1 << action;
                if ((locations & location) != 0) break;
                locations |= location;
                feedback.text = Sections[action] + " 기록 완료. 남은 곳을 살펴보세요.";
                if (locations == 7) Finish();
                break;
        }
        Refresh();
    }

    private void Blend(int action)
    {
        int needed = round + 1;
        if (action == 0)
        {
            if (pinches >= needed)
            {
                pinches = mixing = 0;
                workbench.ResetMixture();
                feedback.text = "양이 많아 새 비교 시료로 바꿨어요. 정해진 양을 넣으세요.";
            }
            else
            {
                pinches++;
                workbench.AddSpoonful();
                feedback.text = $"{pinches}번 넣었어요. 목표는 {needed}번이에요.";
            }
        }
        else if (action == 1)
        {
            if (pinches < needed)
            {
                feedback.text = $"{needed}번 넣고 저어 보세요.";
                return;
            }
            mixing++;
            workbench.Stir(pinches);
            if (mixing < 2) feedback.text = reaction == ResearchMaterialReaction.Honey
                ? "윤기가 돌기 시작해요. 한 번 더 저어 고르게 섞으세요."
                : "한 번 더 저으면 시료가 고르게 섞여요.";
            else if (round == 0)
            {
                round = 1;
                pinches = mixing = 0;
                feedback.text = "첫 시료에서는 재료 맛이 남아요. 두 번째 시료는 양을 늘려 비교하세요.";
            }
            else Finish();
        }
        else
        {
            pinches = mixing = 0;
            workbench.ResetMixture();
            feedback.text = "비교 시료를 다시 준비했어요.";
        }
    }

    private void Finish()
    {
        finished = true;
        feedback.text = test.Result;
        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; i < actions.Length; i++)
        {
            bool show = i == 0 || (finished
                ? recorded && (i == 1 ? nextExperiment != null : trackTrial != null)
                : test.Mode == ResearchExperimentMode.Blend || test.Mode == ResearchExperimentMode.Inspect);
            actions[i].gameObject.SetActive(show);
            actions[i].interactable = test.Mode != ResearchExperimentMode.Inspect || (locations & (1 << i)) == 0 || finished;
        }
        SetLabel(0, finished ? (recorded ? "노트로" : "연구 노트에 기록") : test.Mode switch
        {
            ResearchExperimentMode.Heat => "불 누르고 있기",
            ResearchExperimentMode.Soak => immersed ? "물에서 꺼내기" : "물에 넣기",
            ResearchExperimentMode.Blend => "한 번 넣기",
            _ => Sections[0]
        });
        SetLabel(1, recorded ? "다음 · " + nextExperimentLabel :
            test.Mode == ResearchExperimentMode.Blend ? "휘젓기" : Sections[1]);
        SetLabel(2, recorded ? "시험 조리 추적" :
            test.Mode == ResearchExperimentMode.Blend ? "시료 다시 준비" : Sections[2]);
        RefreshGauge();
        UpdateWorkbench(0);
        UpdateTutorialHighlight();
    }

    private void UpdateTutorialHighlight()
    {
        int highlightIndex = -1;
        if (finished && FirstDayTutorial.Researching && sampleForPractice == FirstDayTutorial.ResearchTarget)
        {
            if (!recorded) highlightIndex = 0;
            else if (trackTrial != null) highlightIndex = 2;
            else if (nextExperiment != null) highlightIndex = 1;
        }
        Color blink = Color.Lerp(Color.white, TutorialBlinkColor, 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 5f));
        for (int i = 0; i < actions.Length; i++)
            actions[i].image.color = i == highlightIndex && actions[i].gameObject.activeSelf && actions[i].interactable ? blink : Color.white;
    }

    private void SetLabel(int index, string label) => actions[index].GetComponentInChildren<Text>().text = label;

    private void RefreshGauge()
    {
        bool showTarget = !finished && (test.Mode == ResearchExperimentMode.Heat || test.Mode == ResearchExperimentMode.Soak);
        target.gameObject.SetActive(showTarget);
        target.anchoredPosition = new Vector2(GaugeStart + test.Minimum * GaugeWidth, -16);
        target.sizeDelta = new Vector2((test.Maximum - test.Minimum) * GaugeWidth, 12);
        needle.gameObject.SetActive(showTarget);
        needle.anchoredPosition = new Vector2(GaugeStart + Mathf.Clamp01(value) * GaugeWidth - 10, -4);
        int examined = ((locations & 1) != 0 ? 1 : 0) + ((locations & 2) != 0 ? 1 : 0) + ((locations & 4) != 0 ? 1 : 0);
        float meter = test.Mode == ResearchExperimentMode.Blend ? (round + (float)mixing / 2f) / 2f :
            test.Mode == ResearchExperimentMode.Inspect ? examined / 3f : value;
        fill.fillAmount = finished ? 1f : Mathf.Clamp01(meter);
        fill.color = finished ? CompleteFill : test.Mode switch
        {
            ResearchExperimentMode.Heat => HeatFill,
            ResearchExperimentMode.Soak => SoakFill,
            _ => NoteFill
        };
        progress.text = finished ? (recorded ? "관찰 기록 완료" : "실험 완료") : test.Mode switch
        {
            ResearchExperimentMode.Heat => $"온도 {value:P0} · 목표 구간 유지 {Mathf.Clamp01(steady / 1.65f):P0}",
            ResearchExperimentMode.Soak => immersed ? $"물 반응 {value:P0}" : "준비된 시료",
            ResearchExperimentMode.Blend => $"시료 {round + 1}/2 · 넣은 횟수 {pinches}/{round + 1} · 저은 횟수 {mixing}/2",
            _ => $"관찰한 부분 {examined}/3"
        };
    }
}

internal sealed class ResearchHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    internal bool IsHeld { get; private set; }
    public void OnPointerDown(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) IsHeld = true; }
    public void OnPointerUp(PointerEventData e) => IsHeld = false;
    public void OnPointerExit(PointerEventData e) => IsHeld = false;
    private void OnDisable() => IsHeld = false;
}
