using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DefaultExecutionOrder(-500)]
public sealed partial class NpcDialogueUI : MonoBehaviour
{
    public static NpcDialogueUI Instance { get; private set; }
    private static int blockedUntilFrame = -1;
    public static bool BlocksWorldInput => (Instance != null && Instance.IsOpen) || Time.frameCount <= blockedUntilFrame;
    public bool IsOpen { get; private set; }
    internal static void BlockWorldInputThroughNextFrame() => blockedUntilFrame = Mathf.Max(blockedUntilFrame, Time.frameCount + 1);
    public bool IsTyping => IsOpen && visibleCharacters < characterOffsets.Length;
    public int CurrentNodeIndex { get; private set; } = -1;
    public int SelectedChoiceIndex { get; private set; }
    public int VisibleChoiceCount => IsOpen && !IsTyping ? CurrentNode.choices?.Length ?? 0 : 0;

    private NpcTalker source;
    private NpcConversation conversation;
    private Manager lockOwner;
    private float previousTimeScale;
    private bool previousInteraction;
    private GameObject canvasRoot;
    private RectTransform frame, choicesRoot, portraitFrame, nameplate;
    private Image portrait;
    private Text nameLabel, bodyLabel, hintLabel;
    private readonly Button[] choiceButtons = new Button[4];
    private readonly Text[] choiceLabels = new Text[4];
    private Font font;
    private string fullText = string.Empty;
    private int[] characterOffsets = new int[0];
    private int visibleCharacters;
    private float revealProgress, acceptInputAfter;
    private const float CharactersPerSecond = 38f;
    private NpcDialogueNode CurrentNode => conversation.nodes[CurrentNodeIndex];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; blockedUntilFrame = -1; }

    public static NpcDialogueUI GetOrCreate()
    {
        if (Instance != null) return Instance;
        return new GameObject("NpcDialogueSystem").AddComponent<NpcDialogueUI>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    public bool Begin(NpcTalker npc)
    {
        var manager = Manager.Instance;
        if (IsOpen || npc == null || !npc.isActiveAndEnabled || npc.Conversation == null || !npc.Conversation.IsValid() ||
            manager == null || !manager.CanAct || Time.timeScale <= 0f || GameSaveManager.BlocksGameplayInput || !npc.IsPlayerCloseEnough()) return false;
        BuildPresentation(npc);
        source = npc;
        conversation = npc.Conversation;
        lockOwner = manager;
        previousTimeScale = Time.timeScale;
        previousInteraction = manager.isInteracting;
        manager.player.GetComponentInChildren<PlayerAttack>()?.CancelAttack();
        manager.player.GetComponentInChildren<KnifeShoot>()?.CancelAim();
        var body = manager.player.GetComponent<Rigidbody2D>();
        if (body != null) body.linearVelocity = Vector2.zero;
        IsOpen = true;
        manager.isInteracting = true;
        Time.timeScale = 0f;
        canvasRoot.SetActive(true);
        nameLabel.text = conversation.speakerName;
        portrait.sprite = conversation.portrait != null ? conversation.portrait : npc.GetComponent<SpriteRenderer>()?.sprite;
        portrait.enabled = portrait.sprite != null;
        if (activePresentation == NpcDialoguePresentation.Counter) UpdateCounter(npc);
        acceptInputAfter = Time.unscaledTime + 0.12f;
        EventSystem.current?.SetSelectedGameObject(null);
        ShowNode(0);
        Fit();
        return true;
    }

    private void Update()
    {
        if (!IsOpen) return;
        if (source == null || !source.isActiveAndEnabled || lockOwner == null || lockOwner != Manager.Instance)
        { Close(); return; }
        if (IsTyping)
        {
            revealProgress += Time.unscaledDeltaTime * CharactersPerSecond;
            int next = Mathf.Min(characterOffsets.Length, Mathf.FloorToInt(revealProgress));
            if (next != visibleCharacters)
            {
                visibleCharacters = next;
                RenderText();
                if (!char.IsWhiteSpace(fullText[characterOffsets[next - 1]])) Sfx.Play(SfxId.Typing);
                if (!IsTyping) ShowChoices();
            }
        }
        var keys = Keyboard.current;
        if (keys == null || Time.unscaledTime < acceptInputAfter) return;
        if (keys.escapeKey.wasPressedThisFrame) { Close(); return; }
        if (!IsTyping && VisibleChoiceCount > 0)
        {
            if (keys.upArrowKey.wasPressedThisFrame || (activePresentation == NpcDialoguePresentation.Counter && keys.leftArrowKey.wasPressedThisFrame)) SelectChoice((SelectedChoiceIndex + VisibleChoiceCount - 1) % VisibleChoiceCount);
            else if (keys.downArrowKey.wasPressedThisFrame || (activePresentation == NpcDialoguePresentation.Counter && keys.rightArrowKey.wasPressedThisFrame)) SelectChoice((SelectedChoiceIndex + 1) % VisibleChoiceCount);
        }
        if (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame) Advance();
    }

    private void LateUpdate()
    {
        if (!IsOpen) return;
        Time.timeScale = 0f;
        if (lockOwner != null) lockOwner.isInteracting = true;
        Fit();
    }

    private void ShowNode(int index)
    {
        if (conversation == null || index < 0 || index >= conversation.nodes.Length) { Close(); return; }
        CurrentNodeIndex = index;
        fullText = CurrentNode.text ?? string.Empty;
        characterOffsets = StringInfo.ParseCombiningCharacters(fullText);
        visibleCharacters = 0;
        revealProgress = 0;
        SelectedChoiceIndex = 0;
        foreach (var button in choiceButtons) button.gameObject.SetActive(false);
        choicesRoot.gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
        RenderText();
        if (!IsTyping) ShowChoices();
    }

    private void RenderText()
    {
        bodyLabel.text = visibleCharacters >= characterOffsets.Length ? fullText : fullText.Substring(0, characterOffsets[visibleCharacters]);
        hintLabel.text = IsTyping ? "Space / 클릭: 문장 표시   ·   Esc: 닫기" : "▼  Space / 클릭: 계속   ·   Esc: 닫기";
    }

    public void Advance()
    {
        if (!IsOpen || Time.unscaledTime < acceptInputAfter) return;
        if (IsTyping)
        {
            visibleCharacters = characterOffsets.Length;
            RenderText();
            ShowChoices();
            return;
        }
        if (VisibleChoiceCount > 0) Choose(SelectedChoiceIndex);
        else if (CurrentNode.nextNode >= 0) ShowNode(CurrentNode.nextNode);
        else Close();
    }

    private void ShowChoices()
    {
        int count = CurrentNode.choices?.Length ?? 0;
        choicesRoot.gameObject.SetActive(count > 0);
        for (int i = 0; i < choiceButtons.Length; i++) choiceButtons[i].gameObject.SetActive(i < count);
        if (count > 0)
        {
            choicesRoot.sizeDelta = new Vector2(choicesRoot.sizeDelta.x, count * 50f);
            SelectChoice(0);
            hintLabel.text = activePresentation == NpcDialoguePresentation.Counter
                ? "←→ 선택   ·   Space / Enter / 클릭: 결정   ·   Esc: 닫기"
                : "↑↓ 선택   ·   Space / 클릭: 결정   ·   Esc: 닫기";
        }
    }

    public void SelectChoice(int index)
    {
        if (!IsOpen || IsTyping || index < 0 || index >= VisibleChoiceCount) return;
        SelectedChoiceIndex = index;
        for (int i = 0; i < VisibleChoiceCount; i++)
        {
            choiceLabels[i].text = (i == index ? ">  " : "    ") + CurrentNode.choices[i].label;
            choiceButtons[i].image.color = i == index ? Color.white : new Color32(215, 186, 148, 255);
            if (activePresentation == NpcDialoguePresentation.LedgerOrder) StyleLedgerChoice(i, i == index);
        }
    }

    public void Choose(int index)
    {
        if (!IsOpen || IsTyping || Time.unscaledTime < acceptInputAfter || index < 0 || index >= VisibleChoiceCount) return;
        var choice = CurrentNode.choices[index];
        if (choice.action == NpcDialogueAction.Close) { Close(); return; }
        if (choice.action == NpcDialogueAction.OpenStoreInterior)
        {
            var npc = source;
            var editor = StoreExpansionManager.Instance?.PlacementMode;
            if (editor == null)
            {
                hintLabel.text = "가게 배치 화면을 찾을 수 없습니다.";
                return;
            }
            if (!editor.CanOpenFromManagement(out string reason))
            {
                hintLabel.text = reason;
                return;
            }
            Close();
            System.Action back = () =>
            {
                BlockWorldInputThroughNextFrame();
                StartCoroutine(ReturnToStoreCounter(npc));
            };
            if (!editor.OpenFromManagement(back)) back();
            return;
        }
        if (choice.action == NpcDialogueAction.OpenManagement || choice.action == NpcDialogueAction.OpenStoreSupplies)
        {
            var management = source.ManagementUI;
            Close();
            if (management != null)
            {
                if (choice.action == NpcDialogueAction.OpenStoreSupplies) management.OpenSupplies();
                else management.Open();
            }
            return;
        }
        if (choice.action == NpcDialogueAction.OpenToolUpgrade)
        {
            var upgrade = source.UpgradeUI;
            Close();
            if (upgrade != null) upgrade.Open();
            return;
        }
        if (choice.action == NpcDialogueAction.OpenBlacksmith)
        {
            var blacksmith = source.GetComponent<BlacksmithUI>();
            var dialogueFont = source.DialogueFont;
            Close();
            if (blacksmith != null) blacksmith.Open(dialogueFont);
            return;
        }
        ShowNode(choice.targetNode);
    }

    private System.Collections.IEnumerator ReturnToStoreCounter(NpcTalker npc)
    {
        yield return null;
        yield return null;
        Begin(npc);
    }

    public void CloseIfSource(NpcTalker npc) { if (source == npc) Close(); }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        blockedUntilFrame = Time.frameCount + 1;
        if (canvasRoot != null) canvasRoot.SetActive(false);
        if (!GameSaveManager.BlocksGameplayInput)
        {
            Time.timeScale = previousTimeScale;
            if (lockOwner != null && lockOwner == Manager.Instance) lockOwner.isInteracting = previousInteraction;
        }
        EventSystem.current?.SetSelectedGameObject(null);
        source = null;
        conversation = null;
        lockOwner = null;
        CurrentNodeIndex = -1;
    }

    private void OnDisable() => Close();
    private void OnDestroy()
    {
        Close();
        if (Instance == this) Instance = null;
    }

    private void BuildUI(Font suppliedFont)
    {
        font = GameFonts.Resolve(suppliedFont);
        canvasRoot = new GameObject("DialogueCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasRoot.transform.SetParent(transform, false);
        var canvas = canvasRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        TavernUiTheme.ConfigureCanvas(canvasRoot.GetComponent<CanvasScaler>());
        var shade = ImageBox(canvasRoot.transform, "DialogueShade", Vector2.zero, Vector2.zero);
        shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = Vector2.one;
        shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
        TavernUiTheme.SkinModalBackdrop(shade, new Color(0.08f, 0.045f, 0.025f, 0.32f));
        var panel = ImageBox(canvasRoot.transform, "DialogueFrame", new Vector2(1100, 220), new Vector2(0, 28));
        frame = panel.rectTransform;
        frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0f); frame.pivot = new Vector2(0.5f, 0f);
        TavernUiTheme.SkinDark(panel);
        var paper = ImageBox(frame, "DialogueParchment", Vector2.zero, Vector2.zero);
        paper.rectTransform.anchorMin = Vector2.zero; paper.rectTransform.anchorMax = Vector2.one;
        paper.rectTransform.offsetMin = new Vector2(12, 12); paper.rectTransform.offsetMax = new Vector2(-12, -12);
        paper.sprite = Resources.Load<Sprite>("Dialogue/Panel");
        paper.type = Image.Type.Sliced; paper.raycastTarget = false;
        var grain = ImageBox(paper.transform, "ParchmentGrain", Vector2.zero, Vector2.zero);
        grain.rectTransform.anchorMin = Vector2.zero; grain.rectTransform.anchorMax = Vector2.one;
        grain.rectTransform.offsetMin = new Vector2(6, 6); grain.rectTransform.offsetMax = new Vector2(-6, -6);
        TavernUiTheme.SkinLedgerPaper(grain);
        grain.color = new Color(1f, 1f, 1f, 0.28f); grain.raycastTarget = false;
        var advance = panel.gameObject.AddComponent<Button>();
        advance.transition = Selectable.Transition.None;
        advance.onClick.AddListener(Advance);
        var portraitBox = ImageBox(frame, "PortraitFrame", new Vector2(164, 164), new Vector2(28, 28));
        portraitFrame = portraitBox.rectTransform;
        BottomLeft(portraitFrame);
        TavernUiTheme.SkinInset(portraitBox);
        var portraitImage = ImageBox(portraitFrame, "Portrait", new Vector2(148, 148), new Vector2(8, 8));
        portrait = portraitImage;
        BottomLeft(portrait.rectTransform);
        portrait.preserveAspect = true; portrait.raycastTarget = false;
        var nameBox = ImageBox(frame, "SpeakerNameplate", new Vector2(260, 40), new Vector2(214, 162));
        nameplate = nameBox.rectTransform; BottomLeft(nameplate);
        TavernUiTheme.SkinDark(nameBox); nameBox.raycastTarget = false;
        nameLabel = Label(nameplate, "SpeakerName", new Vector2(236, 36), new Vector2(12, 2), 23, TavernUiTheme.Cream);
        bodyLabel = Label(frame, "DialogueText", new Vector2(830, 100), new Vector2(214, 50), 26, TavernUiTheme.Ink);
        bodyLabel.alignment = TextAnchor.UpperLeft;
        bodyLabel.supportRichText = false;
        hintLabel = Label(frame, "DialogueHint", new Vector2(830, 28), new Vector2(214, 14), 17, TavernUiTheme.MutedInk);
        hintLabel.alignment = TextAnchor.MiddleRight;
        var close = ImageBox(frame, "CloseDialogue", new Vector2(66, 34), new Vector2(-22, -16));
        close.rectTransform.anchorMin = close.rectTransform.anchorMax = Vector2.one;
        close.rectTransform.pivot = Vector2.one;
        var closeButton = close.gameObject.AddComponent<Button>();
        closeButton.onClick.AddListener(Close); TavernUiTheme.SkinButton(closeButton);
        var closeText = Label(close.transform, "Label", new Vector2(66, 34), Vector2.zero, 18, TavernUiTheme.Ink);
        closeText.alignment = TextAnchor.MiddleCenter; closeText.text = "닫기";
        var choiceObject = new GameObject("DialogueChoices", typeof(RectTransform));
        choicesRoot = choiceObject.GetComponent<RectTransform>(); choicesRoot.SetParent(canvasRoot.transform, false);
        choicesRoot.anchorMin = choicesRoot.anchorMax = new Vector2(0.5f, 0f);
        choicesRoot.pivot = new Vector2(1f, 0f);
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            int index = i;
            var image = ImageBox(choicesRoot, "DialogueChoice" + i, new Vector2(480, 44), new Vector2(0, -i * 50));
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.up;
            image.rectTransform.pivot = Vector2.up;
            var button = image.gameObject.AddComponent<Button>();
            button.onClick.AddListener(() => Choose(index)); TavernUiTheme.SkinButton(button);
            choiceButtons[i] = button;
            choiceLabels[i] = Label(button.transform, "Label", new Vector2(450, 44), new Vector2(14, 0), 21, TavernUiTheme.Ink);
            var hover = image.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => SelectChoice(index)); hover.triggers.Add(enter);
        }
        canvasRoot.SetActive(false);
    }

    private void Fit()
    {
        if (canvasRoot == null) return;
        if (activePresentation == NpcDialoguePresentation.LedgerOrder) { FitLedger(); return; }
        if (activePresentation == NpcDialoguePresentation.Counter) { FitCounter(); return; }
        var canvasRect = canvasRoot.transform as RectTransform;
        float width = Mathf.Min(1100f, canvasRect.rect.width - 48f);
        if (width <= 0f) return;
        frame.sizeDelta = new Vector2(width, 220f);
        bodyLabel.rectTransform.sizeDelta = new Vector2(Mathf.Max(150f, width - 248f), 100f);
        bodyLabel.fontSize = Mathf.RoundToInt(Mathf.Clamp((width - 248f) / 27f, 19f, 26f));
        hintLabel.rectTransform.sizeDelta = new Vector2(Mathf.Max(150f, width - 248f), 28f);
        nameplate.sizeDelta = new Vector2(Mathf.Min(260f, width - 310f), 40f);
        nameLabel.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, nameplate.sizeDelta.x - 24f), 36f);
        float choicesWidth = Mathf.Min(520f, width - 64f);
        choicesRoot.anchoredPosition = new Vector2(width * 0.5f, 264f);
        choicesRoot.sizeDelta = new Vector2(choicesWidth, choicesRoot.sizeDelta.y);
        for (int i = 0; i < choiceButtons.Length; i++)
        {
            ((RectTransform)choiceButtons[i].transform).sizeDelta = new Vector2(choicesWidth, 44f);
            choiceLabels[i].rectTransform.sizeDelta = new Vector2(choicesWidth - 28f, 44f);
        }
    }

    private static void BottomLeft(RectTransform rect)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
    }

    private static Image ImageBox(Transform parent, string name, Vector2 size, Vector2 position)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false);
        rect.sizeDelta = size; rect.anchoredPosition = position;
        return obj.GetComponent<Image>();
    }

    private Text Label(Transform parent, string name, Vector2 size, Vector2 position, int fontSize, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = obj.GetComponent<RectTransform>(); rect.SetParent(parent, false); BottomLeft(rect);
        rect.sizeDelta = size; rect.anchoredPosition = position;
        var label = obj.GetComponent<Text>(); label.font = font; label.fontSize = fontSize;
        label.color = color; label.raycastTarget = false; label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }
}
