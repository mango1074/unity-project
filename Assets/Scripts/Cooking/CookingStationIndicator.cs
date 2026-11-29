using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

internal enum CookingStationPhase
{
    Waiting, Preparing, Paused, Baking, ReadySoon, Ready, Late, Complete, LowerGrade, Failed
}

internal sealed class CookingStationIndicator
{
    internal const float PickupGraceSeconds = 2f;
    private const float TimingTrackWidth = 1.36f;
    private const float TimingTrackLeft = -TimingTrackWidth / 2f;

    private static Sprite pixel;
    private static Dictionary<string, Sprite> art;
    private static AudioClip readyChime;
    private static readonly List<CookingStationIndicator> busy = new List<CookingStationIndicator>();

    internal static bool UseWorldControls =>
        SceneManager.GetActiveScene().path == "Assets/Scenes/정은기.unity" ||
        SceneManager.GetActiveScene().path == "Assets/Scenes/김민규.unity";

    internal static bool CanUseWorldControls => Time.timeScale > 0f && Manager.Instance?.CanAct == true &&
        !NpcServicePause.BlocksWorldInput && StoreExpansionManager.Instance?.PlacementMode?.IsOpen != true &&
        DailyReportManager.Instance?.IsClosingOrShowing != true;

    internal static bool WantsCancel(Component station) => CanUseWorldControls &&
        Keyboard.current?.xKey.wasPressedThisFrame == true && ClickInteractor.IsPointingAt(station);

    internal string StationName { get; }
    internal CookingStationPhase Phase { get; private set; }
    internal float Progress { get; private set; }

    internal static void ReadActive(List<CookingStationIndicator> destination)
    {
        destination.Clear();
        busy.RemoveAll(indicator => indicator.root == null);
        foreach (var indicator in busy)
            if (indicator.root.gameObject.activeInHierarchy) destination.Add(indicator);
    }

    private readonly bool worldControls;
    private readonly Transform root;
    private readonly Transform detail;
    private readonly SpriteRenderer lamp;
    private readonly SpriteRenderer progressBar;
    private readonly SpriteRenderer timingBand;
    private readonly SpriteRenderer alert;
    private readonly TextMesh countLabel;
    private readonly TextMesh messageLabel;
    private readonly SpriteRenderer messageBackdrop;
    private AudioSource sound;
    private bool nearby;
    private float messageUntil;
    private float lastChime = float.NegativeInfinity;

    internal CookingStationIndicator(Component station, Font font = null)
    {
        worldControls = UseWorldControls;
        StationName = station is ICookingJobStation job ? RecipeBookUI.GetProcessName(job.JobProcess) : station.name;
        var owner = station.GetComponent<SpriteRenderer>();
        if (owner == null) owner = station.GetComponentInChildren<SpriteRenderer>(true);

        root = new GameObject("CookingTimingIndicator").transform;
        root.SetParent(station.transform, false);
        // Inactive renderers can report empty bounds during save restoration.
        root.localPosition = Vector3.up * (worldControls ? 1.12f : 1.35f);
        if (!worldControls && owner != null && owner.bounds.size.y > 0f)
            root.position = new Vector3(owner.bounds.center.x, owner.bounds.max.y + 0.32f, station.transform.position.z);
        var parentScale = station.transform.lossyScale;
        root.localScale = new Vector3(1f / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)),
            1f / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)), 1);

        if (pixel == null)
            pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
        detail = new GameObject("Detail").transform;
        detail.SetParent(root, false);
        int layer = owner != null ? owner.sortingLayerID : 0;
        int order = owner != null ? owner.sortingOrder + 15 : 15;
        var frameSprite = worldControls ? GetArt("TimingFrame") : null;
        var frame = AddSprite(detail, "Frame", frameSprite ?? pixel, layer, order);
        frame.color = frameSprite != null ? Color.white : new Color32(53, 31, 27, 255);
        frame.transform.localScale = frameSprite != null ? new Vector3(0.78f, 0.75f, 1f)
            : new Vector3(worldControls ? 1.56f : 1.18f, worldControls ? 0.375f : 0.28f, 1f);
        var track = AddSprite(detail, "Track", pixel, layer, order + 1);
        track.color = new Color32(91, 60, 52, 255);
        track.transform.localPosition = new Vector3(worldControls ? 0f : 0.1f, 0, 0);
        track.transform.localScale = new Vector3(worldControls ? TimingTrackWidth : 0.84f, worldControls ? 0.16f : 0.13f, 1);
        progressBar = AddSprite(detail, "Progress", pixel, layer, order + 3);
        if (worldControls)
        {
            timingBand = AddSprite(detail, "TimingBand", pixel, layer, order + 2);
            timingBand.color = new Color32(100, 185, 104, 255);
            alert = AddSprite(root, "CookingAlert", null, layer, order + 4);
            alert.transform.localScale = new Vector3(0.78f, 0.78f, 1f);
            countLabel = AddText(detail, "ActionCount", font, layer, order + 4);
            countLabel.transform.localPosition = Vector3.down * 0.32f;
            messageBackdrop = AddSprite(root, "MessageBackdrop", pixel, layer, order + 5);
            messageBackdrop.color = new Color32(49, 32, 32, 244);
            messageLabel = AddText(root, "CookingMessage", font, layer, order + 6);
        }
        else
        {
            lamp = AddSprite(detail, "Phase", pixel, layer, order + 1);
            lamp.transform.localPosition = new Vector3(-0.43f, 0, 0);
            lamp.transform.localScale = new Vector3(0.19f, 0.18f, 1);
        }
        root.gameObject.SetActive(false);
    }

    internal void Show(CookingStationPhase phase, float progress, Vector2? timingWindow = null,
        bool flipping = false, int completedActions = 0, int requiredActions = 0)
    {
        var previous = Phase;
        if (previous != phase)
        {
            if (previous == CookingStationPhase.Waiting) busy.Add(this);
            else if (phase == CookingStationPhase.Waiting) busy.Remove(this);
            Phase = phase;
        }

        Progress = Mathf.Clamp01(progress);
        Color color = Color.Lerp(PhaseColor(phase), Color.white, 0.25f);
        if (!worldControls)
        {
            root.gameObject.SetActive(phase != CookingStationPhase.Waiting);
            if (phase == CookingStationPhase.Waiting) return;
            lamp.color = color;
            progressBar.color = color;
            DrawBar(progressBar, -0.32f, 0.84f * (IsResult(phase) ? 1f : Progress), 0.13f);
            return;
        }

        if (timingWindow is Vector2 range)
        {
            timingBand.color = flipping ? new Color32(224, 180, 87, 255) : new Color32(100, 185, 104, 255);
            DrawBar(timingBand, TimingTrackLeft + TimingTrackWidth * range.x, TimingTrackWidth * Mathf.Max(0f, range.y - range.x), 0.16f);
            DrawBar(progressBar, TimingTrackLeft + TimingTrackWidth * Progress - 0.025f, 0.05f, 0.26f);
            progressBar.color = TavernUiTheme.Cream;
        }
        else
        {
            DrawBar(progressBar, TimingTrackLeft, TimingTrackWidth * Progress, 0.16f);
            progressBar.color = color;
        }
        timingBand.enabled = timingWindow.HasValue;
        if (requiredActions > 0)
        {
            string count = $"{completedActions} / {requiredActions}";
            if (countLabel.text != count) countLabel.text = count;
        }
        countLabel.gameObject.SetActive(requiredActions > 0);
        alert.sprite = phase == CookingStationPhase.Ready && flipping ? GetArt("FlipCue")
            : phase is CookingStationPhase.Late or CookingStationPhase.LowerGrade or CookingStationPhase.Failed
                ? GetArt("WarningCue") : GetArt("DishCue");
        UpdateVisibility();
        if (previous != phase && (phase == CookingStationPhase.Ready || IsResult(phase) && previous != CookingStationPhase.Ready))
            PlayChime();
    }

    internal void SetNearby(bool value)
    {
        if (!worldControls || nearby == value && !(messageBackdrop.enabled && Time.unscaledTime >= messageUntil)) return;
        nearby = value;
        UpdateVisibility();
    }

    internal void ShowMessage(string message)
    {
        if (!worldControls || string.IsNullOrWhiteSpace(message)) return;
        messageLabel.text = message;
        messageUntil = Time.unscaledTime + 2f;
        UpdateVisibility();
        float width = Mathf.Max(1.35f, messageLabel.GetComponent<Renderer>().bounds.size.x + 0.24f);
        messageBackdrop.transform.localScale = new Vector3(width, 0.37f, 1f);
    }

    private void UpdateVisibility()
    {
        bool hasWork = Phase != CookingStationPhase.Waiting;
        bool showMessage = nearby && Time.unscaledTime < messageUntil;
        bool showDetail = hasWork && !IsResult(Phase);
        bool showAlert = Phase == CookingStationPhase.Ready || IsResult(Phase) ||
            (nearby && Phase == CookingStationPhase.Late);
        root.gameObject.SetActive(hasWork || showMessage);
        detail.gameObject.SetActive(showDetail);
        alert.enabled = showAlert;
        alert.transform.localPosition = Vector3.up * (showDetail ? 0.45f : 0f);
        float messageHeight = showAlert && showDetail ? 0.88f : showAlert || showDetail ? 0.48f : 0f;
        messageLabel.transform.localPosition = messageBackdrop.transform.localPosition = Vector3.up * messageHeight;
        messageLabel.gameObject.SetActive(showMessage);
        messageBackdrop.enabled = showMessage;
    }

    private void PlayChime()
    {
        if (Time.unscaledTime - lastChime < 0.35f) return;
        readyChime ??= Resources.Load<AudioClip>("CookingMotion/ReadyChime");
        if (readyChime == null) return;
        if (sound == null)
        {
            sound = root.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            sound.volume = 0.28f;
        }
        lastChime = Time.unscaledTime;
        sound.PlayOneShot(readyChime);
    }

    private static bool IsResult(CookingStationPhase phase) =>
        phase is CookingStationPhase.Complete or CookingStationPhase.LowerGrade or CookingStationPhase.Failed;

    internal static Color PhaseColor(CookingStationPhase phase) => phase switch
    {
        CookingStationPhase.Ready or CookingStationPhase.Complete => new Color32(68, 110, 65, 255),
        CookingStationPhase.ReadySoon or CookingStationPhase.LowerGrade => new Color32(170, 120, 36, 255),
        CookingStationPhase.Late or CookingStationPhase.Failed => new Color32(133, 47, 42, 255),
        CookingStationPhase.Preparing or CookingStationPhase.Paused => new Color32(67, 112, 146, 255),
        _ => new Color32(172, 76, 40, 255)
    };

    private static Sprite GetArt(string name)
    {
        if (art == null)
        {
            art = new Dictionary<string, Sprite>();
            foreach (var sprite in Resources.LoadAll<Sprite>("CookingMotion/StationSignals"))
                art.Add(sprite.name, sprite);
        }
        return art.TryGetValue(name, out var result) ? result : null;
    }

    private static void DrawBar(SpriteRenderer sprite, float left, float width, float height)
    {
        sprite.transform.localScale = new Vector3(width, height, 1);
        sprite.transform.localPosition = new Vector3(left + width * 0.5f, 0, 0);
    }

    private static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite, int layer, int order)
    {
        var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.transform.SetParent(parent, false);
        renderer.sprite = sprite;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        return renderer;
    }

    private static TextMesh AddText(Transform parent, string name, Font font, int layer, int order)
    {
        var label = new GameObject(name, typeof(TextMesh)).GetComponent<TextMesh>();
        label.transform.SetParent(parent, false);
        label.font = GameFonts.Resolve(font);
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 32;
        label.characterSize = 0.075f;
        label.color = TavernUiTheme.Cream;
        label.richText = false;
        var renderer = label.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = label.font.material;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        return label;
    }
}
