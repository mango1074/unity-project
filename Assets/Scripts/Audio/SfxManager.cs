using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class SfxManager : MonoBehaviour
{
    [System.Serializable]
    private class Entry
    {
        public SfxId id;
        [Tooltip("여러 개면 무작위로 하나를 틉니다.")]
        public AudioClip[] clips = new AudioClip[0];
        [Range(0f, 1f)] public float volume = 0.7f;
        [Range(0.5f, 2f)] public float pitch = 1f;
        [Range(0f, 0.3f)] public float pitchVariation = 0.05f;
        [Tooltip("이 간격 안에 다시 불리면 무시합니다.")]
        [Min(0f)] public float minInterval = 0.05f;
    }

    public static SfxManager Instance { get; private set; }

    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.8f;
    [Min(1)]
    [SerializeField] private int voices = 8;
    [SerializeField] private bool clickSoundForButtons = true;
    [SerializeField] private Entry[] entries = new Entry[0];

    private readonly Dictionary<SfxId, Entry> lookup = new Dictionary<SfxId, Entry>();
    private readonly Dictionary<SfxId, float> lastPlayed = new Dictionary<SfxId, float>();
    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private AudioSource[] pool;
    private int nextVoice;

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

        pool = new AudioSource[voices];
        for (int i = 0; i < voices; i++)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;
            pool[i] = source;
        }
        foreach (Entry entry in entries)
            if (entry != null) lookup[entry.id] = entry;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        // 버튼이 클릭 처리 중에 창을 닫으면 뗄 때는 이미 사라져 있으므로 누를 때 낸다.
        if (clickSoundForButtons && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && IsOverClickable())
            Play(SfxId.UiClick);
    }

    public void Play(SfxId id)
    {
        if (!lookup.TryGetValue(id, out Entry entry) || entry.clips.Length == 0) return;
        float now = Time.unscaledTime;
        if (lastPlayed.TryGetValue(id, out float last) && now - last < entry.minInterval) return;
        AudioClip clip = entry.clips[Random.Range(0, entry.clips.Length)];
        if (clip == null) return;
        lastPlayed[id] = now;

        AudioSource source = NextVoice();
        source.pitch = entry.pitch + Random.Range(-entry.pitchVariation, entry.pitchVariation);
        source.PlayOneShot(clip, entry.volume * volume);
    }

    private AudioSource NextVoice()
    {
        for (int i = 0; i < pool.Length; i++)
        {
            AudioSource candidate = pool[(nextVoice + i) % pool.Length];
            if (!candidate.isPlaying)
            {
                nextVoice = (nextVoice + i + 1) % pool.Length;
                return candidate;
            }
        }
        AudioSource oldest = pool[nextVoice];
        oldest.Stop();
        nextVoice = (nextVoice + 1) % pool.Length;
        return oldest;
    }

    private bool IsOverClickable()
    {
        EventSystem events = EventSystem.current;
        if (events == null) return false;
        var pointer = new PointerEventData(events) { position = Mouse.current.position.ReadValue() };
        uiHits.Clear();
        events.RaycastAll(pointer, uiHits);
        if (uiHits.Count == 0) return false;
        GameObject hit = uiHits[0].gameObject;
        GameObject handler = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        if (handler == null) handler = ExecuteEvents.GetEventHandler<IPointerDownHandler>(hit);
        if (handler == null) return false;
        Selectable selectable = handler.GetComponent<Selectable>();
        return selectable == null || selectable.IsInteractable();
    }
}
