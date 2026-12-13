using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class TavernUiTheme
{
    internal const string MainScenePath = "Assets/Scenes/정은기.unity";
    private const string IntegratedScenePath = "Assets/Scenes/통합씬.unity";
    // 두 씬은 같은 마을·가게 규칙을 사용하지만 저장 경로는 구분한다.
    public static bool IsMainScene(string path) => path == MainScenePath || path == IntegratedScenePath;
    private const string ResourcePath = "TavernUI/";
    private static readonly Vector2 ReferenceResolution = new Vector2(1280, 800);

    public static readonly Color Ink = new Color32(48, 30, 32, 255);
    public static readonly Color Cream = new Color32(255, 232, 187, 255);
    public static readonly Color Gold = new Color32(244, 194, 116, 255);
    internal static readonly Color MutedInk = new Color32(101, 68, 49, 255);
    internal static readonly Color WarningInk = new Color32(133, 62, 38, 255);
    public static readonly Color Shade = new Color32(33, 22, 29, 235);
    internal static readonly Color JournalBackdrop = new Color32(33, 22, 29, 191);
    internal static readonly Color SlotPaper = new Color32(250, 224, 179, 255);
    internal static readonly Color PanelPaper = new Color32(237, 207, 157, 255);

    private static Sprite parchment, dark, button, inset, emblem, garnish, cornerHerbs;

    public static bool Active => Supports(SceneManager.GetActiveScene().path);
    internal static bool SuppressWorldGuideLabels => IsMainScene(SceneManager.GetActiveScene().path);
    internal static bool Supports(string scenePath) => IsMainScene(scenePath) ||
        scenePath == "Assets/Scenes/최이준.unity" || scenePath == "Assets/Scenes/김민규.unity";
    public static Sprite Emblem => Active ? emblem ??= Resources.Load<Sprite>(ResourcePath + "Emblem") : null;
    public static Sprite Garnish => Active ? garnish ??= Resources.Load<Sprite>(ResourcePath + "Garnish") : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= ApplyScene;
        SceneManager.sceneLoaded += ApplyScene;
    }

    private static void ApplyScene(Scene scene, LoadSceneMode mode)
    {
        if (!Supports(scene.path)) return;

        var roots = scene.GetRootGameObjects();
        PlayerStatsWindow stats = null;
        RecipeBookUI recipes = null;
        InventoryManager inventory = null;
        foreach (var root in roots)
        {
            if (stats == null) stats = root.GetComponentInChildren<PlayerStatsWindow>(true);
            if (recipes == null) recipes = root.GetComponentInChildren<RecipeBookUI>(true);
            if (inventory == null) inventory = root.GetComponentInChildren<InventoryManager>(true);
        }
        bool hasJournal = stats != null && recipes != null && inventory != null;
        if (hasJournal) JournalMenu.Attach(stats, recipes, inventory);

        foreach (GameObject root in roots)
        {
            if (IsMainScene(scene.path)) HideWorldGuideLabels(root);

            foreach (var scaler in root.GetComponentsInChildren<CanvasScaler>(true))
                ConfigureCanvas(scaler);

            foreach (var theme in root.GetComponentsInChildren<PixelWindowTheme>(true))
                theme.Apply();

            foreach (var rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                switch (rect.name)
                {
                    case "DateText":
                        AnchorTopRight(rect, 52);
                        rect.sizeDelta = new Vector2(rect.sizeDelta.x, 28);
                        break;
                    case "TimeText":
                        AnchorTopRight(rect, 16);
                        rect.sizeDelta = new Vector2(rect.sizeDelta.x, 28);
                        break;
                    case "RecipeBookHint":
                        rect.gameObject.SetActive(false);
                        break;
                    case "StatsHint":
                        if (hasJournal) rect.gameObject.SetActive(false);
                        else LayoutShortcut(rect, 124);
                        break;
                    case "StoreManagementPanel":
                        SkinDark(rect.GetComponent<Image>());
                        if (rect.Find("Title")?.GetComponent<TMP_Text>() is TMP_Text title)
                            title.color = Cream;
                        AddCornerHerbs(rect);
                        foreach (var control in rect.GetComponentsInChildren<Button>(true))
                            SkinButton(control);
                        break;
                    case "DailyReportPanel":
                        SkinModalBackdrop(rect.GetComponent<Image>(), DailyReportLayoutBuilder.Dim);
                        SkinLedger(rect.Find("Window") as RectTransform);
                        break;
                    case "Tooltip":
                        SkinDark(rect.GetComponent<Image>());
                        break;
                }
            }
        }

        TavernHudTheme.Apply(scene);
    }

    private static void HideWorldGuideLabels(GameObject root)
    {
        foreach (var label in root.GetComponentsInChildren<TextMeshPro>(true))
        {
            if (label.name is "Route Label" or "PortalLabel" or "Quarry Portal Label" or "ManagementLabel" ||
                label.transform.parent?.name is "TownLandmarks" or "Nightcap Cave Map" or "Stoneclaw Quarry Map")
                label.enabled = false;
        }
    }

    private static void AnchorTopRight(RectTransform rect, float top)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-20, -top);
        if (rect.TryGetComponent(out Text text))
            text.alignment = TextAnchor.MiddleRight;
        if (rect.TryGetComponent(out TMP_Text tmp))
            tmp.alignment = TextAlignmentOptions.MidlineRight;
    }

    private static void LayoutShortcut(RectTransform rect, float top)
    {
        AnchorTopRight(rect, top);
        rect.sizeDelta = new Vector2(180, 28);
        if (!rect.TryGetComponent(out Text label)) return;
        label.color = Cream;
        var outline = label.GetComponent<Outline>();
        if (outline == null) outline = label.gameObject.AddComponent<Outline>();
        outline.effectColor = Ink;
        outline.effectDistance = new Vector2(1, -1);
    }

    private static Sprite ledgerGrain, ledgerTrim, ledgerStats, ledgerGear, ledgerFood;

    public static void SkinLedger(RectTransform window)
    {
        if (!Active || window == null || !SkinDark(window.GetComponent<Image>())) return;

        SkinJournalBackdrop(window.parent != null ? window.parent.GetComponent<Image>() : null);
        SkinDark(window.Find("Header")?.GetComponent<Image>());
        if (window.Find("LedgerPaper") == null)
        {
            var paper = AddLedgerImage(window, "LedgerPaper");
            paper.transform.SetAsFirstSibling();
            StretchInset(paper.rectTransform, 14);
            paper.color = new Color32(246, 218, 170, 255);
            SkinLedgerPaper(paper);

            var trim = AddLedgerImage(paper.transform, "LedgerTrim");
            StretchInset(trim.rectTransform, 5);
            trim.sprite = ledgerTrim ??= Resources.Load<Sprite>(ResourcePath + "LedgerTrim");
            trim.type = Image.Type.Sliced;
            trim.enabled = trim.sprite != null;

            if (Garnish != null)
            {
                var stamp = AddLedgerImage(paper.transform, "LedgerStamp");
                var rect = stamp.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(1, 0);
                rect.pivot = new Vector2(1, 0);
                rect.anchoredPosition = new Vector2(-20, 10);
                rect.sizeDelta = new Vector2(38, 32);
                stamp.sprite = Garnish;
                stamp.preserveAspect = true;
                stamp.color = new Color32(124, 77, 45, 113);
            }
        }

        if (window.Find("StatsTitle") != null)
        {
            LedgerHeading(window, "StatsTitle", ledgerStats ??= Resources.Load<Sprite>(ResourcePath + "LedgerStats"));
            LedgerHeading(window, "EquipmentTitle", ledgerGear ??= Resources.Load<Sprite>(ResourcePath + "LedgerGear"));
            LedgerHeading(window, "FoodTitle", ledgerFood ??= Resources.Load<Sprite>(ResourcePath + "LedgerFood"));
            for (int i = 0; i < 8; i++) LedgerRow(window, "StatRow" + i, i);
            for (int i = 0; i < 4; i++) LedgerRow(window, "EquipmentRow" + i, i);
            SoftenInset(window, "FoodEffectsScroll");
        }
        else
        {
            LedgerHeading(window, "ListTitle", Garnish);
            LedgerHeading(window, "DetailsTitle", ledgerFood ??= Resources.Load<Sprite>(ResourcePath + "LedgerFood"));
            SoftenInset(window, "RecipeScrollView");
            SoftenInset(window, "DetailScrollView");
        }
    }

    // Use one solid tint so a page's old sprite cannot change the effective opacity.
    internal static void SkinJournalBackdrop(Image image)
    {
        if (image == null) return;
        image.sprite = null;
        image.overrideSprite = null;
        image.material = null;
        image.type = Image.Type.Simple;
        image.color = JournalBackdrop;
        image.canvasRenderer.SetAlpha(1f);
    }

    internal static void SkinModalBackdrop(Image image, Color fallback)
    {
        if (image == null) return;
        if (Active) SkinJournalBackdrop(image);
        else image.color = fallback;
    }

    public static void SkinLedgerPaper(Image image)
    {
        if (!Active || !Apply(image, ledgerGrain ??= Resources.Load<Sprite>(ResourcePath + "LedgerGrain")))
            return;
        image.type = Image.Type.Tiled;
    }

    private static Image AddLedgerImage(Transform parent, string name)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.raycastTarget = false;
        return image;
    }

    private static void StretchInset(RectTransform rect, float insetAmount)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(insetAmount, insetAmount);
        rect.offsetMax = -rect.offsetMin;
    }

    private static void LedgerHeading(RectTransform window, string name, Sprite icon)
    {
        var label = window.Find(name)?.GetComponent<Text>();
        if (label == null) return;
        label.color = Cream;
        if (window.Find(name + "Wood") != null) return;
        var text = label.rectTransform;
        var frame = AddLedgerImage(window, name + "Wood");
        var rect = frame.rectTransform;
        rect.SetSiblingIndex(text.GetSiblingIndex());
        rect.anchorMin = text.anchorMin;
        rect.anchorMax = text.anchorMax;
        rect.pivot = text.pivot;
        rect.anchoredPosition = text.anchoredPosition;
        rect.sizeDelta = text.sizeDelta;
        SkinDark(frame);
        float padding = icon != null ? 34 : 12;
        text.anchoredPosition += Vector2.right * padding;
        text.sizeDelta -= Vector2.right * padding;
        label.alignment = TextAnchor.MiddleLeft;
        if (icon == null) return;
        var badge = AddLedgerImage(rect, "Icon");
        var badgeRect = badge.rectTransform;
        badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0, 0.5f);
        badgeRect.anchoredPosition = new Vector2(17, 0);
        badgeRect.sizeDelta = new Vector2(20, 20);
        badge.sprite = icon;
        badge.preserveAspect = true;
    }

    private static void LedgerRow(RectTransform window, string name, int index)
    {
        var row = window.Find(name)?.GetComponent<Image>();
        if (row == null) return;
        row.sprite = null;
        row.type = Image.Type.Simple;
        row.color = index % 2 == 0
            ? new Color32(255, 236, 194, 148)
            : new Color32(197, 152, 94, 43);
    }

    private static void SoftenInset(RectTransform window, string name)
    {
        var image = window.Find(name)?.GetComponent<Image>();
        if (image != null) image.color = new Color32(255, 255, 255, 185);
    }

    public static void ConfigureCanvas(CanvasScaler scaler)
    {
        if (!Active || scaler == null || scaler.GetComponent<Canvas>().renderMode == RenderMode.WorldSpace)
            return;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = ReferenceResolution;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    public static void AddCornerHerbs(RectTransform panel)
    {
        if (!Active || panel == null || panel.Find("HerbsLeft") != null) return;
        var sprite = cornerHerbs ??= Resources.Load<Sprite>(ResourcePath + "CornerHerbs");
        if (sprite == null) return;

        AddCornerHerb(panel, sprite, false);
        AddCornerHerb(panel, sprite, true);
    }

    private static void AddCornerHerb(RectTransform panel, Sprite sprite, bool right)
    {
        var decoration = new GameObject(right ? "HerbsRight" : "HerbsLeft", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)decoration.transform;
        rect.SetParent(panel, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = rect.anchorMax = new Vector2(right ? 1 : 0, 0);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(right ? -32 : 32, 28);
        rect.sizeDelta = new Vector2(42, 42);
        if (right) rect.localScale = new Vector3(-1, 1, 1);

        var image = decoration.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    public static bool SkinPanel(Image image) => Active && Apply(image,
        parchment ??= Resources.Load<Sprite>(ResourcePath + "Parchment"));

    public static bool SkinDark(Image image)
    {
        if (!Active || !Apply(image, dark ??= Resources.Load<Sprite>(ResourcePath + "Dark")))
            return false;
        image.type = Image.Type.Tiled;
        return true;
    }

    // A solid inset keeps all four edges visible even when the canvas is scaled down.
    internal static void SkinSolidInset(Image background, Color fill)
    {
        if (background == null) return;
        background.sprite = null;
        background.overrideSprite = null;
        background.type = Image.Type.Simple;
        background.color = new Color32(108, 70, 46, 255);

        var paper = AddLedgerImage(background.rectTransform, "PaperSurface");
        StretchInset(paper.rectTransform, 3);
        paper.transform.SetAsFirstSibling();
        paper.color = fill;
    }

    public static bool SkinInset(Image image) => Active && Apply(image,
        inset ??= Resources.Load<Sprite>(ResourcePath + "Inset"));

    public static bool SkinButtonImage(Image image) => Active && Apply(image,
        button ??= Resources.Load<Sprite>(ResourcePath + "Button"));

    private static bool Apply(Image image, Sprite sprite)
    {
        if (image == null || sprite == null) return false;
        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1;
        image.color = Color.white;
        return true;
    }

    public static void SkinButton(Button control)
    {
        if (control == null || !SkinButtonImage(control.image)) return;
        var colors = control.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(255, 244, 211, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color32(188, 144, 107, 255);
        colors.disabledColor = new Color32(171, 154, 146, 255);
        control.colors = colors;
        foreach (var label in control.GetComponentsInChildren<Text>(true))
        {
            label.color = Ink;
        }
        foreach (var label in control.GetComponentsInChildren<TMP_Text>(true))
        {
            label.color = Ink;
        }
    }
}
