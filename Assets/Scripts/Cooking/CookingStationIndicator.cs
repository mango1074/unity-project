using System.Collections.Generic;
using UnityEngine;

internal enum CookingStationPhase
{
    Waiting, Preparing, Paused, Baking, ReadySoon, Ready, Late, Complete, LowerGrade, Failed
}

internal sealed class CookingStationIndicator
{
    private static Sprite pixel;
    private static readonly List<CookingStationIndicator> busy = new List<CookingStationIndicator>();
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
    private readonly Transform root;
    private readonly SpriteRenderer lamp;
    private readonly SpriteRenderer progressBar;

    internal CookingStationIndicator(Component station)
    {
        StationName = station is ICookingJobStation job ? RecipeBookUI.GetProcessName(job.JobProcess) : station.name;
        var owner = station.GetComponent<SpriteRenderer>();
        if (owner == null) owner = station.GetComponentInChildren<SpriteRenderer>(true);
        root = new GameObject("CookingTimingIndicator").transform;
        root.SetParent(station.transform, false);
        if (owner != null)
            root.position = new Vector3(owner.bounds.center.x, owner.bounds.max.y + 0.32f, station.transform.position.z);
        else
            root.localPosition = Vector3.up * 1.35f;
        var parentScale = station.transform.lossyScale;
        root.localScale = new Vector3(1f / Mathf.Max(0.01f, Mathf.Abs(parentScale.x)),
            1f / Mathf.Max(0.01f, Mathf.Abs(parentScale.y)), 1);

        if (pixel == null)
            pixel = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
        int layer = owner != null ? owner.sortingLayerID : 0;
        int order = owner != null ? owner.sortingOrder + 15 : 15;
        var frame = AddSprite("Frame", pixel, layer, order);
        frame.color = new Color32(53, 31, 27, 255);
        frame.transform.localScale = new Vector3(1.18f, 0.28f, 1);
        lamp = AddSprite("Phase", pixel, layer, order + 1);
        lamp.transform.localPosition = new Vector3(-0.43f, 0, 0);
        lamp.transform.localScale = new Vector3(0.19f, 0.18f, 1);

        var track = AddSprite("Track", pixel, layer, order + 1);
        track.color = new Color32(102, 67, 49, 255);
        track.transform.localPosition = new Vector3(0.1f, 0, 0);
        track.transform.localScale = new Vector3(0.84f, 0.13f, 1);
        progressBar = AddSprite("Progress", pixel, layer, order + 2);
        root.gameObject.SetActive(false);
    }

    internal void Show(CookingStationPhase phase, float progress)
    {
        if (Phase != phase)
        {
            if (Phase == CookingStationPhase.Waiting) busy.Add(this);
            else if (phase == CookingStationPhase.Waiting) busy.Remove(this);
            Phase = phase;
        }
        Progress = Mathf.Clamp01(progress);
        root.gameObject.SetActive(phase != CookingStationPhase.Waiting);
        if (phase == CookingStationPhase.Waiting) return;

        Color color = Color.Lerp(PhaseColor(phase), Color.white, 0.25f);
        lamp.color = color;
        progressBar.color = color;
        float width = 0.84f * (phase == CookingStationPhase.Complete || phase == CookingStationPhase.LowerGrade || phase == CookingStationPhase.Failed
            ? 1f : progress);
        progressBar.transform.localScale = new Vector3(width, 0.13f, 1);
        progressBar.transform.localPosition = new Vector3(-0.32f + width * 0.5f, 0, 0);
    }

    internal static Color PhaseColor(CookingStationPhase phase) => phase switch
    {
        CookingStationPhase.Ready or CookingStationPhase.Complete => new Color32(68, 110, 65, 255),
        CookingStationPhase.ReadySoon or CookingStationPhase.LowerGrade => new Color32(170, 120, 36, 255),
        CookingStationPhase.Late or CookingStationPhase.Failed => new Color32(133, 47, 42, 255),
        CookingStationPhase.Preparing or CookingStationPhase.Paused => new Color32(67, 112, 146, 255),
        _ => new Color32(172, 76, 40, 255)
    };

    private SpriteRenderer AddSprite(string name, Sprite sprite, int layer, int order)
    {
        var renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.transform.SetParent(root, false);
        renderer.sprite = sprite;
        renderer.sortingLayerID = layer;
        renderer.sortingOrder = order;
        return renderer;
    }
}
