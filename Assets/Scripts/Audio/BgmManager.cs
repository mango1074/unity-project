using UnityEngine;

[DisallowMultipleComponent]
public class BgmManager : MonoBehaviour
{
    public static BgmManager Instance { get; private set; }

    [Header("음악")]
    [SerializeField] private AudioClip titleClip;
    [SerializeField] private AudioClip openingClip;
    [Tooltip("어느 영역에도 속하지 않을 때 틉니다.")]
    [SerializeField] private AudioClip defaultClip;
    [SerializeField] private AudioClip defaultNightClip;
    [SerializeField] private AudioClip bossClip;

    [Header("재생")]
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.5f;
    [Min(0f)]
    [SerializeField] private float crossfadeSeconds = 1.5f;
    [Min(0.05f)]
    [SerializeField] private float checkInterval = 0.25f;
    [Range(0, 23)]
    [SerializeField] private int nightStartHour = 20;
    [Range(0, 23)]
    [SerializeField] private int nightEndHour = 6;

    private AudioSource[] sources;
    private int current;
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

        float step = crossfadeSeconds > 0f ? volume * Time.unscaledDeltaTime / crossfadeSeconds : volume;
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            float target = i == current && source.clip != null ? volume : 0f;
            source.volume = Mathf.MoveTowards(source.volume, target, step);
            if (i != current && source.isPlaying && source.volume <= 0f) source.Stop();
        }
    }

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

    private static BgmZone FindZone(Vector2 point)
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
        if (sources[current].clip == clip) return;

        current = 1 - current;
        AudioSource next = sources[current];
        next.Stop();
        next.clip = clip;
        next.volume = immediate ? volume : 0f;
        if (clip != null) next.Play();

        if (immediate)
        {
            AudioSource previous = sources[1 - current];
            previous.Stop();
            previous.volume = 0f;
        }
    }
}
