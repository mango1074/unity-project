using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Plays the PixelLab clip at a cooking tool and over its food preview.</summary>
[DisallowMultipleComponent]
public sealed class CookingStationVfx : MonoBehaviour
{
    private static readonly Dictionary<ItemProcessType, Sprite[]> Clips = new Dictionary<ItemProcessType, Sprite[]>();
    private MonoBehaviour station;
    private SpriteRenderer world;
    private Image preview;
    private Sprite[] frames;
    private float elapsed;
    private int frame = -1;
    private float fps;
    private bool playing, loop;

    public bool HasFrames => frames != null && frames.Length > 0;

    public static CookingStationVfx Attach(MonoBehaviour station, ItemProcessType process, Image foodImage)
    {
        var effect = station.GetComponent<CookingStationVfx>();
        if (effect != null) return effect;
        effect = station.gameObject.AddComponent<CookingStationVfx>();
        effect.station = station;
        effect.fps = process == ItemProcessType.Slice ? 20f : 12f;
        if (!Clips.TryGetValue(process, out effect.frames))
        {
            effect.frames = Resources.LoadAll<Sprite>("CookingVfx/" + process);
            Array.Sort(effect.frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            Clips[process] = effect.frames;
        }

        if (!effect.HasFrames) return effect;
        var source = station.GetComponent<SpriteRenderer>();
        if (source == null) source = station.GetComponentInChildren<SpriteRenderer>(true);
        var obj = new GameObject("CookingWorldVfx", typeof(SpriteRenderer));
        obj.transform.SetParent(station.transform, false);
        effect.world = obj.GetComponent<SpriteRenderer>();
        if (source != null)
        {
            effect.world.sortingLayerID = source.sortingLayerID;
            effect.world.sortingOrder = source.sortingOrder + 5;
            effect.world.sharedMaterial = source.sharedMaterial;
            obj.transform.position = source.bounds.center + Vector3.up * (source.bounds.size.y * 0.2f);
        }
        else obj.transform.localPosition = new Vector3(0, 0.65f, 0);
        effect.world.enabled = false;

        if (foodImage != null)
        {
            var ui = new GameObject("CookingPreviewVfx", typeof(RectTransform), typeof(Image));
            var rect = ui.GetComponent<RectTransform>();
            rect.SetParent(foodImage.transform, false);
            float height = process == ItemProcessType.Boil ? 0.68f :
                process == ItemProcessType.Slice || process == ItemProcessType.Fry ? 0.45f : 0.15f;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, height);
            rect.pivot = new Vector2(0.5f, 0.1875f);
            rect.anchoredPosition = Vector2.zero;
            float size = Mathf.Clamp(Mathf.Max(foodImage.rectTransform.rect.width, foodImage.rectTransform.rect.height) * 1.2f, 96, 160);
            rect.sizeDelta = new Vector2(size, size);
            effect.preview = ui.GetComponent<Image>();
            effect.preview.raycastTarget = false;
            effect.preview.preserveAspect = true;
            effect.preview.enabled = false;
        }
        return effect;
    }

    public void PlayLoop() => Play(true);
    public void PlayOnce() => Play(false);

    private void Play(bool repeat)
    {
        if (!HasFrames || station == null || !station.isActiveAndEnabled) return;
        loop = repeat;
        elapsed = 0;
        playing = true;
        frame = -1;
        ShowFrame(0);
    }

    public void Stop()
    {
        playing = false;
        frame = -1;
        if (world != null) world.enabled = false;
        if (preview != null) preview.enabled = false;
    }

    private void LateUpdate()
    {
        if (!playing) return;
        if (station == null || !station.isActiveAndEnabled)
        {
            Stop();
            return;
        }
        elapsed += Time.deltaTime;
        int next = Mathf.FloorToInt(elapsed * fps);
        if (!loop && next >= frames.Length)
        {
            Stop();
            return;
        }
        ShowFrame(next % frames.Length);
    }

    private void ShowFrame(int next)
    {
        if (next == frame) return;
        frame = next;
        if (world != null)
        {
            world.sprite = frames[next];
            world.enabled = true;
        }
        if (preview != null)
        {
            preview.sprite = frames[next];
            preview.enabled = true;
        }
    }

    private void OnDisable() => Stop();

    private void OnDestroy()
    {
        if (preview != null) Destroy(preview.gameObject);
        if (world != null) Destroy(world.gameObject);
    }
}

