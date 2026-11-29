using UnityEngine;

// 조리 코드는 고치지 않고 가열 중인 조리 기구를 찾아 반복음을 낸다.
[DisallowMultipleComponent]
public class CookingAmbience : MonoBehaviour
{
    [System.Serializable]
    private class Layer
    {
        public ItemProcessType process;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.4f;
        [Range(0.5f, 2f)] public float pitch = 1f;
        [System.NonSerialized] public AudioSource source;
        [System.NonSerialized] public float target, level;
    }

    [SerializeField] private Layer[] layers = new Layer[0];
    [Min(0f)] [SerializeField] private float fullVolumeDistance = 3f;
    [Min(0.1f)] [SerializeField] private float silentDistance = 11f;
    [Min(0.01f)] [SerializeField] private float fadeSeconds = 0.4f;
    [Min(0.05f)] [SerializeField] private float checkInterval = 0.25f;

    private float nextCheck;

    private void Awake()
    {
        foreach (Layer layer in layers)
        {
            if (layer == null || layer.clip == null) continue;
            layer.source = gameObject.AddComponent<AudioSource>();
            layer.source.clip = layer.clip;
            layer.source.loop = true;
            layer.source.playOnAwake = false;
            layer.source.spatialBlend = 0f;
            layer.source.pitch = layer.pitch;
        }
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextCheck)
        {
            nextCheck = Time.unscaledTime + checkInterval;
            FindTargets();
        }

        float master = SfxManager.Instance != null ? SfxManager.Instance.Volume : 0f;
        float step = Time.unscaledDeltaTime / fadeSeconds;
        foreach (Layer layer in layers)
        {
            if (layer?.source == null) continue;
            layer.level = Mathf.MoveTowards(layer.level, layer.target, step);
            layer.source.volume = layer.level * layer.level * layer.volume * master;
            if (layer.level > 0f && !layer.source.isPlaying)
            {
                layer.source.time = Random.Range(0f, layer.clip.length);
                layer.source.Play();
            }
            else if (layer.level <= 0f && layer.source.isPlaying) layer.source.Stop();
        }
    }

    private void FindTargets()
    {
        foreach (Layer layer in layers)
            if (layer != null) layer.target = 0f;

        Manager manager = Manager.Instance;
        if (manager == null || manager.player == null || Time.timeScale <= 0f) return;
        Vector2 player = manager.player.transform.position;

        foreach (ICookingJobStation station in CookingRecipeIngredients.ActiveStations())
        {
            if (!station.HasPendingWork || station.HasCompletedOutput || !(station is Component component)) continue;
            float distance = Vector2.Distance(player, component.transform.position);
            float loudness = 1f - Mathf.InverseLerp(fullVolumeDistance, silentDistance, distance);
            foreach (Layer layer in layers)
                if (layer != null && layer.process == station.JobProcess) layer.target = Mathf.Max(layer.target, loudness);
        }
    }
}
