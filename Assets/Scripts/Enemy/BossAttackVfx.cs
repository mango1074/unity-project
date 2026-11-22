using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossAttackVfx : MonoBehaviour
{
    public enum Effect { Burst, Line, Impact }

    private const float FramesPerSecond = 16f;
    private const int PoolSize = 8;

    [SerializeField] private Sprite[] burstFrames;
    [SerializeField] private Sprite[] lineFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private Material spriteMaterial;

    private sealed class Playback
    {
        public SpriteRenderer Renderer;
        public Sprite[] Frames;
        public Vector2 Position;
        public float Age;
    }

    private readonly Playback[] playbacks = new Playback[PoolSize];

    public void Play(Effect effect, Vector2 position, Vector2 areaSize, Vector2 direction)
    {
        Sprite[] frames = effect == Effect.Burst ? burstFrames
            : effect == Effect.Line ? lineFrames : impactFrames;
        if (frames == null || frames.Length == 0 || frames[0] == null)
            return;

        var playback = GetPlayback();
        playback.Age = 0f;
        playback.Frames = frames;
        playback.Position = position;
        var renderer = playback.Renderer;
        renderer.sprite = frames[0];
        renderer.color = Color.white;
        renderer.enabled = true;

        bool vertical = Mathf.Abs(direction.y) > Mathf.Abs(direction.x);
        Vector2 localSize = vertical ? new Vector2(areaSize.y, areaSize.x) : areaSize;
        Vector3 spriteSize = frames[0].bounds.size;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        renderer.transform.rotation = Quaternion.Euler(0f, 0f, angle);
        renderer.transform.localScale = new Vector3(localSize.x / spriteSize.x, localSize.y / spriteSize.y, 1f);
        renderer.transform.position = position;
    }

    private Playback GetPlayback()
    {
        Playback oldest = playbacks[0];
        for (int i = 0; i < playbacks.Length; i++)
        {
            var playback = playbacks[i];
            if (playback == null)
            {
                var child = new GameObject("Boss Attack Impact", typeof(SpriteRenderer));
                child.transform.SetParent(transform, false);
                var renderer = child.GetComponent<SpriteRenderer>();
                renderer.sortingOrder = 5;
                if (spriteMaterial != null)
                    renderer.sharedMaterial = spriteMaterial;
                playback = new Playback { Renderer = renderer };
                playbacks[i] = playback;
            }
            if (playback.Frames == null)
                return playback;
            if (playback.Age > oldest.Age)
                oldest = playback;
        }
        return oldest;
    }

    private void LateUpdate()
    {
        foreach (var playback in playbacks)
        {
            if (playback == null || playback.Frames == null)
                continue;

            playback.Age += Time.deltaTime;
            float frameTime = playback.Age * FramesPerSecond;
            int frame = Mathf.FloorToInt(frameTime);
            if (frame >= playback.Frames.Length)
            {
                Stop(playback);
                continue;
            }

            var renderer = playback.Renderer;
            renderer.transform.position = playback.Position;
            renderer.sprite = playback.Frames[frame];
            float opacity = 1f - Mathf.Clamp01((frameTime - 3f) / 3f) * 0.79f;
            renderer.color = new Color(1f, 1f, 1f, opacity);
        }
    }

    public void Clear()
    {
        foreach (var playback in playbacks)
            if (playback != null && playback.Frames != null)
                Stop(playback);
    }

    private void OnDisable() => Clear();

    private static void Stop(Playback playback)
    {
        playback.Renderer.enabled = false;
        playback.Frames = null;
    }
}
