using UnityEngine;
using UnityEngine.UI;

// PixelLab 원본을 9-slice로 사용합니다. 아이콘/요리 도구/미니게임 값은 변경하지 않습니다.
[DisallowMultipleComponent]
public sealed class PixelWindowTheme : MonoBehaviour
{
    public enum WindowKind { Stats, RecipeBook, Cooking }
    [SerializeField] private WindowKind kind;
    [SerializeField] private Sprite windowSprite;
    [SerializeField] private Sprite buttonSprite;
    [SerializeField] private Sprite insetSprite;

    public static readonly Color Ink = new Color(0.20f, 0.105f, 0.055f);
    private static readonly Color Cream = new Color(1f, 0.94f, 0.77f);

    private void LateUpdate()
    {
        if (kind != WindowKind.Cooking) return;
        var scaler = GetComponentInParent<CanvasScaler>();
        if (scaler != null) scaler.matchWidthOrHeight = Screen.width / (float)Mathf.Max(1, Screen.height) >= 960f / 720f ? 1 : 0;
    }

    public void Skin(Image image, bool button = false, bool frame = false)
    {
        if (frame ? TavernUiTheme.SkinPanel(image) :
            button ? TavernUiTheme.SkinButtonImage(image) : TavernUiTheme.SkinInset(image))
            return;

        image.sprite = frame ? windowSprite : button ? buttonSprite : insetSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
        image.color = Color.white;
    }

    public void SkinButton(Button button)
    {
        if (TavernUiTheme.Active)
        {
            TavernUiTheme.SkinButton(button);
            return;
        }
        Skin(button.image, true);
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 1f, 0.88f);
        colors.pressedColor = new Color(0.78f, 0.65f, 0.46f);
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.91f, 0.88f, 0.82f);
        button.colors = colors;
        foreach (var label in button.GetComponentsInChildren<Text>(true)) label.color = Ink;
    }

    [ContextMenu("Apply PixelLab Theme")]
    public void Apply()
    {
        Skin(GetComponent<Image>(), false, true);
        var progressionPage = kind == WindowKind.Stats ? transform.Find("StatProgressionPage") : null;
        foreach (var image in GetComponentsInChildren<Image>(true))
        {
            string n = image.name;
            if (image.transform == transform || (progressionPage != null && image.transform.IsChildOf(progressionPage))) continue;
            if (image.GetComponent<Button>() != null)
                SkinButton(image.GetComponent<Button>());
            else if (n == "Header")
            {
                Skin(image, true);
                image.color = new Color(0.48f, 0.34f, 0.23f);
            }
            else if (kind == WindowKind.Stats &&
                (n.StartsWith("StatRow") || n.StartsWith("EquipmentRow") || n == "FoodEffectsScroll"))
                Skin(image);
            else if (kind == WindowKind.RecipeBook &&
                (n == "RecipeScrollView" || n == "DetailScrollView" || n == "DetailIconFrame"))
                Skin(image);
            else if (kind == WindowKind.RecipeBook && (n == "Scrollbar" || n == "Handle"))
            {
                Skin(image, n == "Handle");
                image.pixelsPerUnitMultiplier = 3;
            }
            else if (kind == WindowKind.Cooking && (n == "StageBackdrop" || n == "Background"))
                Skin(image);
            else if (kind == WindowKind.Cooking && n == "CounterSurface")
                Skin(image, true);
            else if (kind == WindowKind.Cooking && n == "Accent")
            {
                Skin(image, true);
                image.pixelsPerUnitMultiplier = 2;
            }
            else if (kind == WindowKind.Cooking && (n == "Fill" || n == "Success Area" || n == "Handle"))
            {
                Color stateColor = image.color;
                Skin(image, true);
                image.pixelsPerUnitMultiplier = 2;
                image.color = stateColor;
            }
        }
        foreach (var text in GetComponentsInChildren<Text>(true))
        {
            if (progressionPage != null && text.transform.IsChildOf(progressionPage)) continue;
            text.color = text.transform.parent.name == "Header" ||
                (kind == WindowKind.Stats && (text.name == "Title" || text.name == "Eyebrow")) ? Cream : Ink;
            var shadow = text.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false;
            if (kind == WindowKind.Cooking && (text.name == "Temp Text" || text.name == "ResultText"))
            {
                var outline = text.GetComponent<Outline>();
                if (outline == null) outline = text.gameObject.AddComponent<Outline>();
                outline.enabled = true;
                outline.effectColor = Ink;
                outline.effectDistance = new Vector2(1, -1);
            }
        }

        if (kind == WindowKind.Stats || kind == WindowKind.RecipeBook)
            TavernUiTheme.SkinLedger((RectTransform)transform);
    }
}
