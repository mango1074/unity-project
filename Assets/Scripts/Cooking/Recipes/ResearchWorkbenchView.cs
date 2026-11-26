using UnityEngine;
using UnityEngine.UI;

internal sealed class ResearchWorkbenchView
{
    private const int Scale = 4;
    private const float DropDuration = .24f;
    private const float StirDuration = .44f;
    private static readonly Color SubmergedColor = new Color32(156, 207, 218, 213);
    private static readonly Vector2[] ObservationPoints =
    {
        new Vector2(60, 10), new Vector2(71, 15), new Vector2(64, 21)
    };

    private readonly Image backdrop, specimen, flame, front, ripple, pestle, lens, materialEffect;
    private readonly Image[] portions = new Image[2];
    private readonly Image[] marks = new Image[3];
    private readonly Sprite[] backdrops, flames, ripples;
    private readonly Sprite waterFront, mortarFront;
    private ResearchExperimentMode mode;
    private ResearchMaterialReaction reaction;
    private float time, dip, drop, stir;
    private int stirredPortions;

    internal ResearchWorkbenchView(Transform parent, int x, int y)
    {
        var stage = StoreEditorControls.Rect(parent, "Workbench", x, y, 128 * Scale, 37 * Scale);
        backdrop = Layer(stage, "Backdrop", 64, 18.5f, 128, 37);
        flame = Layer(stage, "Flame", 64, 25, 13, 9);
        specimen = Layer(stage, "Specimen", 64, 11, 16, 16, preserveAspect: true);
        for (int i = 0; i < portions.Length; i++)
            portions[i] = Layer(stage, "Spoonful" + (i + 1), 64, 19, 7, 7, preserveAspect: true);

        front = Layer(stage, "VesselFront", 64, 25, 26, 7);
        ripple = Layer(stage, "Ripples", 64, 19, 20, 4);
        pestle = Layer(stage, "Pestle", 75, 14, 15, 15);
        lens = Layer(stage, "Lens", 87, 15, 15, 15, Load("Lens"));
        materialEffect = Layer(stage, "MaterialReaction", 64, 10, 16, 8);
        var mark = Load("Mark");
        for (int i = 0; i < marks.Length; i++)
            marks[i] = Layer(stage, "Observation" + (i + 1), ObservationPoints[i].x, ObservationPoints[i].y, 5, 5, mark);

        backdrops = new[] { Load("Heat"), Load("Soak"), Load("Blend"), Load("Inspect") };
        flames = new[] { Load("Flame1"), Load("Flame2") };
        ripples = new[] { Load("Ripple1"), Load("Ripple2") };
        waterFront = Load("WaterFront");
        mortarFront = Load("MortarFront");
        pestle.sprite = Load("Pestle");
    }

    private static Sprite Load(string name) => Resources.Load<Sprite>("StoreFurniture/ResearchStage/" + name);

    private static Image Layer(Transform stage, string name, float x, float y, int width, int height,
        Sprite sprite = null, bool preserveAspect = false)
    {
        var rect = StoreEditorControls.Rect(stage, name, 0, 0, width * Scale, height * Scale);
        rect.pivot = new Vector2(.5f, .5f);
        var image = rect.gameObject.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = sprite;
        image.preserveAspect = preserveAspect;
        Place(image, x, y);
        return image;
    }

    private static void Place(Image layer, float x, float y)
    {
        layer.rectTransform.anchoredPosition = new Vector2(
            Mathf.Round(x * 2f) * Scale / 2f, -Mathf.Round(y * 2f) * Scale / 2f);
    }

    private static void ShowLayer(Image layer, bool show) => layer.enabled = show && layer.sprite != null;

    internal void Show(ResearchExperimentMode experimentMode, Sprite icon, ResearchMaterialReaction material)
    {
        mode = experimentMode;
        reaction = material;
        materialEffect.sprite = Load("Reaction" + reaction);
        ShowLayer(materialEffect, false);
        time = dip = 0f;
        ResetMixture();
        backdrop.sprite = backdrops[(int)mode];
        ShowLayer(backdrop, true);
        specimen.sprite = icon;
        specimen.color = Color.white;
        specimen.rectTransform.localScale = Vector3.one;
        ShowLayer(specimen, true);
        foreach (var portion in portions)
        {
            portion.sprite = icon;
            ShowLayer(portion, false);
        }

        front.sprite = mode == ResearchExperimentMode.Soak ? waterFront :
            mode == ResearchExperimentMode.Blend ? mortarFront : null;
        front.rectTransform.sizeDelta = new Vector2(26 * Scale, (mode == ResearchExperimentMode.Blend ? 6 : 7) * Scale);
        Place(front, 64, mode == ResearchExperimentMode.Blend ? 25f : 24.5f);
        ShowLayer(front, true);
        ShowLayer(flame, false);
        ShowLayer(ripple, false);
        ShowLayer(lens, mode == ResearchExperimentMode.Inspect);
        ShowLayer(pestle, mode == ResearchExperimentMode.Blend);
        foreach (var mark in marks) ShowLayer(mark, false);
    }

    internal void AddSpoonful() => drop = DropDuration;

    internal void Stir(int portionsInMortar)
    {
        drop = 0f;
        stir = StirDuration;
        stirredPortions = portionsInMortar;
    }

    internal void ResetMixture()
    {
        drop = stir = 0f;
        stirredPortions = 0;
    }

    internal void Render(float dt, float value, bool immersed, bool onTarget, bool overheated, int spoonfuls, int observations)
    {
        time += dt;
        switch (mode)
        {
            case ResearchExperimentMode.Heat:
                Place(specimen, 64, 13f);
                flame.sprite = flames[Mathf.FloorToInt(time * 8f) & 1];
                int height = Mathf.RoundToInt(Mathf.Lerp(3f, 10f, value));
                flame.rectTransform.sizeDelta = new Vector2(13 * Scale, height * Scale);
                Place(flame, 64, 29f - height * .5f);
                ShowLayer(flame, value > .03f);
                float heatResponse = Mathf.Clamp01(value * 1.5f);
                specimen.color = Color.Lerp(Color.white, overheated ? new Color(.62f, .48f, .38f) : MaterialTint(), heatResponse);
                RenderEffect(64, 10 - Mathf.Repeat(time * 3f, 5f), heatResponse * (overheated ? .42f : .9f));
                break;
            case ResearchExperimentMode.Soak:
                RenderBowl(dt, immersed, onTarget);
                RenderEffect(64, 18f, immersed ? dip * Mathf.Clamp01(value * 1.5f) : 0f);
                break;
            case ResearchExperimentMode.Blend:
                RenderMortar(dt, spoonfuls);
                RenderEffect(64, 16f, stir > 0f ? .75f : spoonfuls * .24f);
                break;
            case ResearchExperimentMode.Inspect:
                Place(specimen, 64, 16);
                RenderEffect(64, 15f, observations != 0 ? .34f : 0f);
                for (int i = 0; i < marks.Length; i++)
                    ShowLayer(marks[i], (observations & (1 << i)) != 0);
                break;
        }
    }

    private void RenderEffect(float x, float y, float intensity)
    {
        ShowLayer(materialEffect, intensity > .15f);
        if (!materialEffect.enabled) return;
        Place(materialEffect, x, y);
        float pulse = .85f + Mathf.Sin(time * 8f) * .15f;
        materialEffect.color = new Color(1f, 1f, 1f, intensity * pulse);
    }

    private Color MaterialTint() => reaction switch
    {
        ResearchMaterialReaction.Mushroom => new Color(.92f, .99f, 1f),
        ResearchMaterialReaction.Meat => new Color(1f, .79f, .61f),
        ResearchMaterialReaction.Gel => new Color(.71f, 1f, .9f),
        ResearchMaterialReaction.Honey => new Color(1f, .95f, .69f),
        ResearchMaterialReaction.Egg => new Color(1f, .94f, .78f),
        _ => new Color(.93f, .93f, .88f)
    };

    private void RenderBowl(float dt, bool immersed, bool onTarget)
    {
        dip = Mathf.MoveTowards(dip, immersed ? 1f : 0f, 6f * dt);
        float bob = Mathf.Sin(time * 7f) * .6f * dip;
        Place(specimen, 64, Mathf.Lerp(9f, 21.5f, dip) + bob);
        specimen.rectTransform.localScale = Vector3.one * Mathf.Lerp(1f, .75f, dip);
        specimen.color = Color.Lerp(Color.white, SubmergedColor * MaterialTint(), dip);
        ripple.sprite = ripples[Mathf.FloorToInt(time * (onTarget ? 8f : 4f)) & 1];
        ripple.color = new Color(1f, 1f, 1f, onTarget ? 1f : .52f);
        ShowLayer(ripple, immersed && dip >= .6f);
    }

    private void RenderMortar(float dt, int spoonfuls)
    {
        Place(specimen, 41, 13);
        drop = Mathf.MoveTowards(drop, 0f, dt);
        stir = Mathf.MoveTowards(stir, 0f, dt);
        float swing = stir > 0f ? Mathf.Sin((1f - stir / StirDuration) * Mathf.PI * 2f) : 0f;
        int visiblePortions = stir > 0f ? Mathf.Max(stirredPortions, spoonfuls) : spoonfuls;
        for (int i = 0; i < portions.Length; i++)
        {
            ShowLayer(portions[i], i < visiblePortions);
            float lift = i == spoonfuls - 1 ? drop / DropDuration * 11f : 0f;
            float x = visiblePortions == 1 ? 64 : 61 + i * 6;
            Place(portions[i], x + swing * (i == 0 ? 2f : -2f), 19f - lift + swing);
        }
        Place(pestle, stir > 0f ? 71f + swing * 3f : 76f, stir > 0f ? 15.5f : 14f);
    }
}
