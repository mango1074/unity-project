using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Frames the existing gameplay HUD using the tavern sprite set.</summary>
internal static class TavernHudTheme
{
    private static Sprite heart;
    private static Sprite healthFrame, dateFrame, clockPlaque, healthFill;

    internal static Sprite HealthFrame => healthFrame ??= Load("HudHealthFrame");
    internal static Sprite HealthFill => healthFill ??= Load("HudHealthFill");

    internal static void Apply(Scene scene)
    {
        StatHUD sliderHud = null;
        StatHUD textHud = null;
        RectTransform date = null, time = null, defence = null, rating = null;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var hud in root.GetComponentsInChildren<StatHUD>(true))
            {
                if (hud.type == StatHUD.InfoType.HealthSlider) sliderHud = hud;
                if (hud.type == StatHUD.InfoType.HealthText) textHud = hud;
            }

            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                switch (rect.name)
                {
                    case "DateText": date = rect; break;
                    case "TimeText": time = rect; break;
                    case "DefenceText": defence = rect; break;
                    case "StoreRatingDisplay": rating = rect; break;
                }
            }
        }

        if (defence != null) defence.gameObject.SetActive(false);
        if (rating != null) rating.gameObject.SetActive(false);
        if (sliderHud != null && textHud != null && HealthFrame != null && HealthFill != null)
            SkinHealth(sliderHud.GetComponent<Slider>(), textHud.GetComponent<Text>());
        if (date != null && time != null)
            SkinCalendar(date, time, scene.path == "Assets/Scenes/정은기.unity");
    }

    private static void SkinHealth(Slider slider, Text value)
    {
        if (slider == null || value == null) return;
        var canvas = slider.GetComponentInParent<Canvas>();
        if (canvas == null || canvas.transform.Find("PlayerHealthHud") != null) return;
        var panel = Rect(canvas.transform, "PlayerHealthHud", 16, 16, 304, 40);

        var icon = Rect(panel, "Heart", 2, 6, 28, 28).gameObject.AddComponent<Image>();
        icon.sprite = GetHeart();
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        var frame = Rect(panel, "HealthBarFrame", 34, 5, 266, 30).gameObject.AddComponent<Image>();
        frame.sprite = HealthFrame;
        frame.type = Image.Type.Sliced;
        frame.pixelsPerUnitMultiplier = 2f;
        frame.raycastTarget = false;

        slider.transform.SetParent(panel, false);
        Place((RectTransform)slider.transform, 40, 11, 254, 18);
        slider.transition = Selectable.Transition.None;
        slider.interactable = false;
        slider.navigation = new Navigation { mode = Navigation.Mode.None };
        var background = slider.transform.Find("Background")?.GetComponent<Image>();
        if (background != null)
        {
            background.sprite = HealthFill;
            background.type = Image.Type.Sliced;
            background.color = new Color32(63, 30, 29, 255);
            background.raycastTarget = false;
        }
        if (slider.fillRect != null && slider.fillRect.TryGetComponent(out Image fill))
        {
            fill.sprite = HealthFill;
            fill.type = Image.Type.Sliced;
            fill.color = Color.white;
            fill.raycastTarget = false;
        }
        foreach (var graphic in slider.GetComponentsInChildren<Graphic>(true))
            graphic.raycastTarget = false;

        value.transform.SetParent(panel, false);
        Place(value.rectTransform, 40, 8, 254, 24);
        value.fontSize = 15;
        value.alignment = TextAnchor.MiddleCenter;
        value.color = TavernUiTheme.Cream;
        value.raycastTarget = false;
        var outline = value.GetComponent<Outline>();
        if (outline == null) outline = value.gameObject.AddComponent<Outline>();
        outline.effectColor = TavernUiTheme.Ink;
        outline.effectDistance = new Vector2(1, -1);

    }

    private static void SkinCalendar(RectTransform date, RectTransform time, bool useClockPlaque)
    {
        var canvas = date.GetComponentInParent<Canvas>();
        if (canvas == null || canvas.transform.Find("CalendarHudPanel") != null) return;
        var plaque = useClockPlaque ? clockPlaque ??= Load("HudClockPlaque") : null;
        bool hasPlaque = plaque != null;
        var sprite = hasPlaque ? plaque : dateFrame ??= Load("HudDateScroll");
        if (sprite == null) return;

        var panel = Panel(canvas.transform, "CalendarHudPanel", sprite, Vector2.one,
            new Vector2(-16, -16), hasPlaque ? new Vector2(236, 93) : new Vector2(244, 104));
        var background = panel.GetComponent<Image>();
        background.type = Image.Type.Simple;
        background.preserveAspect = true;
        time.SetParent(panel, false);
        date.SetParent(panel, false);

        if (hasPlaque)
        {
            Place(time, 94, 17, 114, 29);
            Place(date, 94, 48, 114, 22);
            StyleCalendarText(time, 24, TextAlignmentOptions.Left, TavernUiTheme.Cream);
            StyleCalendarText(date, 16, TextAlignmentOptions.Left, new Color32(238, 211, 169, 255));
        }
        else
        {
            Place(time, 26, 16, 192, 30);
            Place(date, 26, 49, 192, 24);
            StyleCalendarText(time, 22, TextAlignmentOptions.Center, TavernUiTheme.Ink);
            StyleCalendarText(date, 16, TextAlignmentOptions.Center, TavernUiTheme.Ink);
        }
    }

    private static void StyleCalendarText(RectTransform rect, int fontSize, TextAlignmentOptions alignment, Color color)
    {
        if (!rect.TryGetComponent(out TMP_Text label)) return;
        label.enableAutoSizing = true;
        label.fontSize = fontSize;
        label.fontSizeMin = fontSize - 3;
        label.fontSizeMax = fontSize;
        label.alignment = alignment;
        label.color = color;
        label.raycastTarget = false;
    }

    private static RectTransform Panel(Transform parent, string name, Sprite sprite, Vector2 anchor,
        Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        var image = rect.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 0.5f;
        image.raycastTarget = false;
        return rect;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, x, y, width, height);
        return rect;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static Sprite Load(string name)
    {
        var sprites = Resources.LoadAll<Sprite>("TavernUI/" + name);
        return sprites.Length > 0 ? sprites[0] : null;
    }

    private static Sprite GetHeart()
    {
        if (heart != null) return heart;
        var atlas = Resources.Load<Texture2D>("TavernUI/StatIcons");
        if (atlas == null) return null;
        heart = Sprite.Create(atlas, new Rect(0, 32, 16, 16), new Vector2(0.5f, 0.5f), 16, 0, SpriteMeshType.FullRect);
        return heart;
    }
}

