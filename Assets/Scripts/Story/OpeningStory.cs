using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class OpeningStory : MonoBehaviour
{
    [Serializable]
    private class Shot
    {
        public string name;
        public GameObject props;
        public Vector2 cameraFrom;
        public Vector2 cameraTo;
        [Min(0f)] public float panSeconds = 8f;
        [Min(1f)] public float cameraSize = 4f;
        public Color tint = Color.clear;
        [TextArea(1, 3)] public string[] lines = new string[0];
    }

    [SerializeField] private bool playOnLaunch = true;
    [SerializeField] private bool playOnNewGame;
    [SerializeField] private Shot[] shots = new Shot[0];

    [Header("마지막 제목")]
    [SerializeField] private string title = "몬슐랭";
    [SerializeField] private string subtitle = "몬스터를 사냥하고, 재료를 모아 식당을 꾸려 보세요";

    [Header("연출")]
    [Min(1f)] [SerializeField] private float charactersPerSecond = 26f;
    [Min(0f)] [SerializeField] private float fadeSeconds = 0.4f;
    [Min(0.1f)] [SerializeField] private float skipHoldSeconds = 0.8f;

    private const float TopBar = 70f;
    private const float BottomBar = 170f;
    private static readonly Vector2 ReferenceSize = new Vector2(1280f, 800f);

    private readonly List<Canvas> hiddenCanvases = new List<Canvas>();
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private Canvas canvas;
    private Image cover, tint, topBar, bottomBar, emblem;
    private Text body, hint, titleLabel, subtitleLabel;
    private Manager lockOwner;
    private Camera view;
    private CameraFollow follow;
    private float previousTimeScale, previousSize, skipHeld;
    private Color previousBackground;
    private Vector3 previousCameraPosition;
    private EventSystem lockedEvents;
    private bool playing, skipping;

    private static bool shownThisRun;

    public bool IsPlaying => playing;
    internal bool PlaysOnNewGame => playOnNewGame && isActiveAndEnabled && shots.Length > 0;

    private static bool AdvancePressed
    {
        get
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame)) ||
                   (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }
    }

    private static bool AdvanceHeld
    {
        get
        {
            Keyboard keys = Keyboard.current;
            Mouse mouse = Mouse.current;
            return (keys != null && (keys.spaceKey.isPressed || keys.enterKey.isPressed)) ||
                   (mouse != null && mouse.leftButton.isPressed);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => shownThisRun = false;

    private void Awake()
    {
        ShowProps(null);
    }

    private IEnumerator Start()
    {
        GameSaveManager save = GameSaveManager.Instance;
        if (!playOnLaunch || shownThisRun || shots.Length == 0 || save == null || save.HasSession || save.IsBusy) yield break;
        shownThisRun = true;
        yield return PlayOpening();
    }

    internal IEnumerator PlayOpening()
    {
        if (!isActiveAndEnabled || shots.Length == 0 || canvas != null) yield break;
        skipping = false;
        skipHeld = 0f;

        // 메뉴와 HUD가 다 만들어진 뒤에 숨긴다.
        BuildUI();
        LockMenuKeys();

        // 새 게임에서는 GameSaveManager가 이 열거자를 실행한다. 연출은 오프닝 쪽에서
        // 실행해야 비활성화할 때 함께 중단하고, 호출자는 이번 화면이 닫히면 계속할 수 있다.
        Canvas openingCanvas = canvas;
        StartCoroutine(RunOpening());
        while (openingCanvas != null && canvas == openingCanvas) yield return null;
    }

    private IEnumerator RunOpening()
    {
        yield return null;
        if (Manager.Instance == null || Camera.main == null)
        {
            Close();
            yield break;
        }

        Begin();
        foreach (Shot shot in shots)
        {
            if (skipping) break;
            yield return Play(shot);
        }
        if (!skipping) yield return ShowTitle();

        yield return Fade(1f);
        SetTitleAlpha(0f);
        Restore();
        yield return Fade(0f);
        // 연타하던 키가 메뉴 버튼을 누르지 않게 한다.
        for (float idle = 0f; idle < 0.25f; idle = AdvanceHeld ? 0f : idle + Time.unscaledDeltaTime) yield return null;
        Close();
    }

    private void Update()
    {
        if (!playing || skipping) return;
        bool held = Keyboard.current != null && Keyboard.current.escapeKey.isPressed;
        skipHeld = held ? skipHeld + Time.unscaledDeltaTime : 0f;
        hint.color = WithAlpha(TavernUiTheme.Cream, held ? 1f : 0.55f);
        skipping = skipHeld >= skipHoldSeconds;
    }

    private void LateUpdate()
    {
        if (playing) HoldGame();
    }

    private void OnDisable()
    {
        // 컴포넌트만 꺼도 코루틴은 계속되므로 UI를 없애기 전에 페이드와 카메라 이동을 멈춘다.
        StopAllCoroutines();
        Restore();
        Close();
    }

    private void Close()
    {
        if (lockedEvents != null) lockedEvents.sendNavigationEvents = true;
        lockedEvents = null;
        if (canvas != null) Destroy(canvas.gameObject);
        canvas = null;
    }

    private void LockMenuKeys()
    {
        EventSystem events = EventSystem.current;
        if (events == null || !events.sendNavigationEvents) return;
        events.sendNavigationEvents = false;
        lockedEvents = events;
    }

    private void Begin()
    {
        playing = true;
        lockOwner = Manager.Instance;
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        HoldGame();

        view = Camera.main;
        follow = view.GetComponent<CameraFollow>();
        previousSize = view.orthographicSize;
        previousBackground = view.backgroundColor;
        previousCameraPosition = view.transform.position;
        if (follow != null) follow.enabled = false;
        view.backgroundColor = Color.black;

        foreach (Canvas other in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
        {
            if (other == canvas || !other.enabled || !other.isRootCanvas ||
                other.renderMode == RenderMode.WorldSpace || other.sortingOrder >= canvas.sortingOrder) continue;
            other.enabled = false;
            hiddenCanvases.Add(other);
        }

        foreach (TextMeshPro label in FindObjectsByType<TextMeshPro>(FindObjectsInactive.Exclude))
            HideRenderer(label.GetComponent<Renderer>());
        if (lockOwner.player != null)
            foreach (Renderer part in lockOwner.player.GetComponentsInChildren<Renderer>())
                HideRenderer(part);
    }

    private void Restore()
    {
        if (!playing) return;
        playing = false;
        ShowProps(null);

        foreach (Canvas other in hiddenCanvases)
            if (other != null) other.enabled = true;
        foreach (Renderer target in hiddenRenderers)
            if (target != null) target.enabled = true;
        hiddenCanvases.Clear();
        hiddenRenderers.Clear();

        if (view != null)
        {
            view.orthographicSize = previousSize;
            view.backgroundColor = previousBackground;
            view.transform.position = previousCameraPosition;
        }
        if (follow != null) follow.enabled = true;

        if (canvas != null)
        {
            tint.gameObject.SetActive(false);
            topBar.gameObject.SetActive(false);
            bottomBar.gameObject.SetActive(false);
        }

        NpcDialogueUI.BlockWorldInputThroughNextFrame();
        if (GameSaveManager.BlocksGameplayInput) return;
        Time.timeScale = previousTimeScale;
        if (lockOwner != null && lockOwner == Manager.Instance) lockOwner.isInteracting = false;
    }

    private void HoldGame()
    {
        Time.timeScale = 0f;
        if (lockOwner != null) lockOwner.isInteracting = true;
    }

    private void HideRenderer(Renderer target)
    {
        if (target == null || !target.enabled) return;
        target.enabled = false;
        hiddenRenderers.Add(target);
    }

    private void ShowProps(Shot current)
    {
        foreach (Shot shot in shots)
            if (shot.props != null) shot.props.SetActive(shot == current);
    }

    private IEnumerator Play(Shot shot)
    {
        ShowProps(shot);
        StoryActor[] actors = shot.props != null
            ? shot.props.GetComponentsInChildren<StoryActor>() : new StoryActor[0];

        view.orthographicSize = shot.cameraSize;
        tint.color = shot.tint;
        body.text = string.Empty;
        Coroutine pan = StartCoroutine(Pan(shot));
        yield return Fade(0f);

        for (int i = 0; i < shot.lines.Length && !skipping; i++)
        {
            foreach (StoryActor actor in actors) actor.OnLine(i);
            yield return Type(shot.lines[i]);
        }

        yield return Fade(1f);
        StopCoroutine(pan);
    }

    private IEnumerator Pan(Shot shot)
    {
        // 아래 글자 칸에 가려지는 만큼 화면 중심을 올린다.
        float offset = shot.cameraSize * (BottomBar - TopBar) / ReferenceSize.y;
        float elapsed = 0f;
        while (true)
        {
            float t = shot.panSeconds > 0f ? Mathf.Clamp01(elapsed / shot.panSeconds) : 1f;
            Vector2 point = Vector2.Lerp(shot.cameraFrom, shot.cameraTo, Mathf.SmoothStep(0f, 1f, t));
            view.transform.position = new Vector3(point.x, point.y - offset, previousCameraPosition.z);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private IEnumerator Type(string line)
    {
        int[] offsets = StringInfo.ParseCombiningCharacters(line);
        float shown = 0f;
        int typed = 0;
        yield return null;
        while (shown < offsets.Length && !skipping)
        {
            shown = AdvancePressed ? offsets.Length : shown + Time.unscaledDeltaTime * charactersPerSecond;
            int count = Mathf.FloorToInt(shown);
            if (count > typed && count < offsets.Length && !char.IsWhiteSpace(line[offsets[count - 1]])) Sfx.Play(SfxId.Typing);
            typed = count;
            int cut = count >= offsets.Length ? line.Length : offsets[count];
            // 남은 글자를 투명하게 깔아 줄바꿈이 흔들리지 않게 한다.
            body.text = line.Substring(0, cut) + "<color=#00000000>" + line.Substring(cut) + "</color>";
            yield return null;
        }

        body.text = line;
        while (!AdvancePressed && !skipping) yield return null;
    }

    private IEnumerator ShowTitle()
    {
        hint.text = string.Empty;
        for (float t = 0f; t < 1f && !skipping; t += Time.unscaledDeltaTime / 0.8f)
        {
            SetTitleAlpha(t);
            yield return null;
        }
        SetTitleAlpha(1f);
        for (float t = 0f; t < 3f && !skipping && !AdvancePressed; t += Time.unscaledDeltaTime) yield return null;
        for (float t = 1f; t > 0f && !skipping; t -= Time.unscaledDeltaTime / 0.5f)
        {
            SetTitleAlpha(t);
            yield return null;
        }
    }

    private void SetTitleAlpha(float alpha)
    {
        emblem.color = WithAlpha(Color.white, emblem.sprite != null ? alpha : 0f);
        titleLabel.color = WithAlpha(TavernUiTheme.Gold, alpha);
        subtitleLabel.color = WithAlpha(TavernUiTheme.Cream, alpha);
    }

    private IEnumerator Fade(float to)
    {
        float from = cover.color.a;
        for (float t = 0f; t < fadeSeconds && !Mathf.Approximately(from, to); t += Time.unscaledDeltaTime)
        {
            cover.color = WithAlpha(Color.black, Mathf.Lerp(from, to, t / fadeSeconds));
            yield return null;
        }
        cover.color = WithAlpha(Color.black, to);
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private void BuildUI()
    {
        var root = new GameObject("OpeningStoryCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceSize;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        tint = Panel("Tint", Vector2.zero, Vector2.one, 0f, Color.clear);
        topBar = Panel("TopBar", Vector2.up, Vector2.one, TopBar, Color.black);
        bottomBar = Panel("BottomBar", Vector2.zero, Vector2.right, BottomBar, Color.black);
        body = Label("Body", bottomBar.transform, 28, new Vector2(1060f, 110f), new Vector2(0f, 8f), TextAnchor.MiddleCenter);
        hint = Label("Hint", bottomBar.transform, 15, new Vector2(1200f, 24f), new Vector2(0f, -66f), TextAnchor.MiddleRight);
        hint.text = "Space / 클릭: 계속   ·   Esc 길게: 건너뛰기";
        cover = Panel("Cover", Vector2.zero, Vector2.one, 0f, Color.black);

        emblem = new GameObject("Emblem", typeof(Image)).GetComponent<Image>();
        emblem.transform.SetParent(root.transform, false);
        emblem.rectTransform.sizeDelta = new Vector2(120f, 120f);
        emblem.rectTransform.anchoredPosition = new Vector2(0f, 120f);
        emblem.sprite = TavernUiTheme.Emblem;
        emblem.preserveAspect = true;
        emblem.raycastTarget = false;
        titleLabel = Label("Title", root.transform, 64, new Vector2(900f, 90f), new Vector2(0f, 20f), TextAnchor.MiddleCenter);
        titleLabel.text = title;
        subtitleLabel = Label("Subtitle", root.transform, 22, new Vector2(1000f, 40f), new Vector2(0f, -50f), TextAnchor.MiddleCenter);
        subtitleLabel.text = subtitle;
        SetTitleAlpha(0f);
    }

    private Image Panel(string panelName, Vector2 anchorMin, Vector2 anchorMax, float height, Color color)
    {
        var image = new GameObject(panelName, typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(canvas.transform, false);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, anchorMin.y);
        rect.sizeDelta = new Vector2(0f, height);
        rect.anchoredPosition = Vector2.zero;
        image.color = color;
        return image;
    }

    private static Text Label(string labelName, Transform parent, int size, Vector2 area, Vector2 position, TextAnchor anchor)
    {
        var label = new GameObject(labelName, typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(parent, false);
        label.rectTransform.sizeDelta = area;
        label.rectTransform.anchoredPosition = position;
        label.font = GameFonts.Regular;
        label.fontSize = size;
        label.lineSpacing = 1.25f;
        label.alignment = anchor;
        label.color = TavernUiTheme.Cream;
        label.raycastTarget = false;
        return label;
    }
}
