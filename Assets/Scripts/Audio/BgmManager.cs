using UnityEngine;

[DisallowMultipleComponent]
public class BgmManager : MonoBehaviour
{
    [System.Serializable]
    private class ClipStart
    {
        public AudioClip clip;
        [Min(0f)] public float seconds;
    }

    public static BgmManager Instance { get; private set; }

    [Header("음악")]
    [SerializeField] private AudioClip titleClip;
    [SerializeField] private AudioClip openingClip;
    [Tooltip("어느 영역에도 속하지 않을 때 틉니다.")]
    [SerializeField] private AudioClip defaultClip;
    [SerializeField] private AudioClip defaultNightClip;
    [SerializeField] private AudioClip bossClip;
    [Tooltip("새로 틀 때 이 위치부터 재생합니다. 반복될 때는 처음부터 이어집니다.")]
    [SerializeField] private ClipStart[] clipStarts = new ClipStart[0];

    [Header("재생")]
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.5f;
    [Tooltip("이전 곡이 완전히 줄어든 뒤에 새 곡을 키웁니다.")]
    [Min(0f)]
    [SerializeField] private float fadeOutSeconds = 1f;
    [Min(0f)]
    [SerializeField] private float silenceSeconds = 0.3f;
    [Min(0f)]
    [SerializeField] private float fadeInSeconds = 1.5f;
    [Min(0.05f)]
    [SerializeField] private float checkInterval = 0.25f;
    [Range(0, 23)]
    [SerializeField] private int nightStartHour = 20;
    [Range(0, 23)]
    [SerializeField] private int nightEndHour = 6;

    private AudioSource[] sources;
    private readonly float[] levels = new float[2];
    private int current;
    private float silenceLeft;
    private float nextCheck;
    private OpeningStory opening;
    private CanvasGroup bossHud;
    private bool ready;

    public AudioClip CurrentClip => sources != null ? sources[current].clip : null;

    public float Volume
    {
        get => volume;
        set => volume = Mathf.Clamp01(value);
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;

        sources = new AudioSource[2];
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.volume = 0f;
            source.ignoreListenerPause = true;
            sources[i] = source;
        }
    }

    private System.Collections.IEnumerator Start()
    {
        opening = FindFirstObjectByType<OpeningStory>();
        BossHealthHUD hud = FindFirstObjectByType<BossHealthHUD>(FindObjectsInactive.Include);
        if (hud != null) bossHud = hud.GetComponent<CanvasGroup>();

        // 오프닝이 몇 프레임 뒤에 시작되므로 그 전에 타이틀 곡을 틀지 않는다.
        for (int i = 0; i < 3; i++) yield return null;
        SwitchTo(PickClip(), true);
        ready = true;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (!ready) return;
        if (Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + checkInterval;
            SwitchTo(PickClip(), false);
        }

        float delta = Time.unscaledDeltaTime;
        int previous = 1 - current;
        AudioSource outgoing = sources[previous];
        AudioSource incoming = sources[current];

        if (outgoing.isPlaying)
        {
            levels[previous] = Step(levels[previous], 0f, fadeOutSeconds, delta);
            if (levels[previous] <= 0f)
            {
                outgoing.Stop();
                if (!incoming.isPlaying) silenceLeft = silenceSeconds;
            }
        }
        else if (silenceLeft > 0f)
        {
            silenceLeft -= delta;
        }
        else if (incoming.clip != null)
        {
            if (!incoming.isPlaying) PlayFromStart(incoming);
            levels[current] = Step(levels[current], 1f, fadeInSeconds, delta);
        }

        for (int i = 0; i < sources.Length; i++)
            sources[i].volume = volume * levels[i] * levels[i];
    }

    private void PlayFromStart(AudioSource source)
    {
        source.Play();
        foreach (ClipStart start in clipStarts)
        {
            if (start == null || start.clip != source.clip) continue;
            if (start.seconds < source.clip.length) source.time = start.seconds;
            break;
        }
    }

    private static float Step(float level, float target, float seconds, float delta) =>
        seconds > 0f ? Mathf.MoveTowards(level, target, delta / seconds) : target;

    private AudioClip PickClip()
    {
        if (opening != null && opening.IsPlaying) return openingClip != null ? openingClip : titleClip;

        GameSaveManager save = GameSaveManager.Instance;
        if (save != null && !save.HasSession) return titleClip;

        bool night = IsNight();
        Manager manager = Manager.Instance;
        if (manager != null && manager.player != null)
        {
            BgmZone zone = FindZone(manager.player.transform.position);
            if (zone != null && zone.Combat && bossClip != null && IsBossFight()) return bossClip;
            if (zone != null) return zone.GetClip(night);
        }
        return night && defaultNightClip != null ? defaultNightClip : defaultClip;
    }

    private bool IsBossFight() => bossHud != null && bossHud.isActiveAndEnabled && bossHud.alpha > 0f;

    private bool IsNight()
    {
        TimeManager time = TimeManager.Instance;
        if (time == null) return false;
        int hour = time.CurrentHour;
        return nightStartHour > nightEndHour
            ? hour >= nightStartHour || hour < nightEndHour
            : hour >= nightStartHour && hour < nightEndHour;
    }

    public static BgmZone FindZone(Vector2 point)
    {
        BgmZone best = null;
        foreach (BgmZone zone in BgmZone.All)
        {
            if (!zone.Contains(point)) continue;
            if (best == null || zone.Priority > best.Priority ||
                (zone.Priority == best.Priority && zone.Area < best.Area))
            {
                best = zone;
            }
        }
        return best;
    }

    private void SwitchTo(AudioClip clip, bool immediate)
    {
        AudioSource active = sources[current];
        AudioSource other = sources[1 - current];
        if (active.clip == clip) return;

        if (immediate)
        {
            other.Stop();
            levels[1 - current] = 0f;
            active.Stop();
            active.clip = clip;
            levels[current] = clip != null ? 1f : 0f;
            if (clip != null) PlayFromStart(active);
            silenceLeft = 0f;
            return;
        }

        // 줄어들던 곡으로 돌아오면 처음부터 다시 틀지 않고 그 자리에서 다시 키운다.
        if (other.clip == clip && other.isPlaying)
        {
            current = 1 - current;
            silenceLeft = 0f;
            return;
        }

        // 새 곡이 아직 시작 전이면 곡만 바꾼다.
        if (!active.isPlaying)
        {
            active.clip = clip;
            levels[current] = 0f;
            return;
        }

        if (other.isPlaying) other.Stop();
        levels[1 - current] = 0f;
        current = 1 - current;
        AudioSource next = sources[current];
        next.clip = clip;
        levels[current] = 0f;
    }
}
