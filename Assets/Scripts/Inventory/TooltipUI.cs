using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class TooltipUI : MonoBehaviour
{
    public static TooltipUI Instance;

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text tooltipText;

    private const float Width = 376f;
    private const float InventoryDockMargin = 16f;
    internal const float InventoryDockWidth = Width + 2 * InventoryDockMargin;
    private const float Padding = 23f;
    private const float InnerWidth = Width - 2 * Padding;
    private const int SortingOrder = 550;
    private static readonly Color SectionInk = new Color32(118, 68, 40, 255);

    private readonly Vector3[] corners = new Vector3[4];
    private readonly System.Text.StringBuilder effects = new System.Text.StringBuilder();
    private readonly System.Text.StringBuilder bonuses = new System.Text.StringBuilder();
    private RectTransform overlay, card, anchor, titleBar, inventoryWindow;

    internal void DockToInventory(RectTransform window) => inventoryWindow = window;
    private TMP_Text title, gradeLabel, descriptionLabel, descriptionBody, effectsLabel, effectsBody;
    private Image icon, iconFrame, divider;
    private Item shownItem;
    private Item comparedEquipment;
    private DishGrade shownGrade;
    private int shownAdjustment;

    private void Awake()
    {
        Instance = this;
        if (panel == gameObject)
        {
            if (panel.TryGetComponent<Image>(out var background)) background.enabled = false;
            if (tooltipText != null) tooltipText.enabled = false;
        }
        else if (panel != null)
        {
            panel.SetActive(false);
        }
    }

    public void Show(Item item, RectTransform source, DishGrade grade = DishGrade.None, int priceAdjustment = 0)
    {
        if (item == null || source == null || !source.gameObject.activeInHierarchy)
        {
            Hide(source);
            return;
        }

        if (card == null) BuildCard();
        anchor = source;
        grade = DishGradeUtility.NormalizeForItem(item, grade);
        var equipped = item.itemType == ItemType.Equipment && EquipmentManager.Instance != null
            ? EquipmentManager.Instance.GetEquipped(item.equipmentSlot) : null;
        if (shownItem != item || shownGrade != grade || shownAdjustment != priceAdjustment || comparedEquipment != equipped)
        {
            comparedEquipment = equipped;
            shownItem = item;
            shownGrade = grade;
            shownAdjustment = priceAdjustment;
            UpdateContent(item, grade, priceAdjustment);
        }

        card.gameObject.SetActive(true);
        PositionCard();
    }

    public void Hide(RectTransform source = null)
    {
        if (source != null && source != anchor) return;
        anchor = null;
        shownItem = null;
        if (card != null) card.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (card == null || !card.gameObject.activeSelf) return;
        if (anchor == null || !anchor.gameObject.activeInHierarchy) Hide();
        else
        {
            if (shownItem != null && shownItem.itemType == ItemType.Equipment)
            {
                var equipped = EquipmentManager.Instance != null ? EquipmentManager.Instance.GetEquipped(shownItem.equipmentSlot) : null;
                if (comparedEquipment != equipped)
                {
                    comparedEquipment = equipped;
                    UpdateContent(shownItem, shownGrade, shownAdjustment);
                }
            }
            PositionCard();
        }
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (overlay != null) Destroy(overlay.gameObject);
    }

    private void BuildCard()
    {
        var root = new GameObject("ItemTooltipCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        overlay = (RectTransform)root.transform;
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        TavernUiTheme.ConfigureCanvas(root.GetComponent<CanvasScaler>());

        var frame = Box(overlay, "ItemTooltip", TavernUiTheme.PanelPaper);
        card = frame.rectTransform;
        card.pivot = new Vector2(0, 1);
        var sprite = Resources.Load<Sprite>("TavernUI/ItemTooltipFrame");
        if (sprite != null)
        {
            frame.sprite = sprite;
            frame.type = Image.Type.Sliced;
            frame.color = Color.white;
        }

        var band = Box(card, "ItemHeader", new Color32(71, 44, 37, 255));
        TavernUiTheme.SkinDark(band);
        titleBar = band.rectTransform;
        iconFrame = Box(titleBar, "ItemIconFrame", TavernUiTheme.SlotPaper);
        TavernUiTheme.SkinSolidInset(iconFrame, TavernUiTheme.SlotPaper);
        Place(iconFrame.rectTransform, 8, 8, 48, 48);
        icon = Box(iconFrame.rectTransform, "ItemIcon", Color.white);
        icon.preserveAspect = true;
        Place(icon.rectTransform, 5, 5, 38, 38);
        title = Label(titleBar, "ItemName", 24, TavernUiTheme.Cream, FontStyles.Bold);
        title.enableAutoSizing = true;
        title.fontSizeMin = 16;
        title.fontSizeMax = 24;
        title.textWrappingMode = TextWrappingModes.NoWrap;
        title.overflowMode = TextOverflowModes.Ellipsis;
        title.alignment = TextAlignmentOptions.MidlineLeft;
        title.richText = false;
        gradeLabel = Label(titleBar, "DishGrade", 14, TavernUiTheme.Gold);

        descriptionLabel = Label(card, "DescriptionHeading", 15, SectionInk, FontStyles.Bold);
        descriptionLabel.text = "설명";
        descriptionBody = Label(card, "Description", 18, TavernUiTheme.Ink);
        descriptionBody.richText = false;
        divider = Box(card, "EffectsDivider", new Color32(153, 104, 63, 220));
        effectsLabel = Label(card, "EffectsHeading", 15, SectionInk, FontStyles.Bold);
        effectsLabel.text = "효과";
        effectsBody = Label(card, "Effects", 18, TavernUiTheme.Ink);
        card.gameObject.SetActive(false);
    }

    private void UpdateContent(Item item, DishGrade grade, int priceAdjustment)
    {
        Place(titleBar, Padding, Padding, InnerWidth, 64);
        icon.sprite = item.icon;
        iconFrame.gameObject.SetActive(item.icon != null);
        float titleX = item.icon != null ? 65 : 12;
        float titleWidth = InnerWidth - titleX - 10;
        bool equipment = item.itemType == ItemType.Equipment;
        bool showGrade = equipment || grade != DishGrade.None;
        title.text = item.itemName;
        title.color = EquipmentRarityStyle.NameColor(item, true);
        Place(title.rectTransform, titleX, showGrade ? 7 : 0, titleWidth, showGrade ? 32 : 64);
        gradeLabel.gameObject.SetActive(showGrade);
        if (showGrade)
        {
            gradeLabel.text = equipment
                ? EquipmentRarityStyle.Name(item.equipmentRarity) + " · " + EquipmentRarityStyle.Discipline(item.equipmentDiscipline)
                : grade.ToDisplayString();
            gradeLabel.color = equipment ? EquipmentRarityStyle.NameColor(item, true) : TavernUiTheme.Gold;
            Place(gradeLabel.rectTransform, titleX, 40, titleWidth, 19);
        }

        float y = Padding + 76;
        Place(descriptionLabel.rectTransform, Padding, y, InnerWidth, 20);
        descriptionBody.text = string.IsNullOrWhiteSpace(item.description) ? "등록된 설명이 없어요." : item.description.Trim();
        y = PlaceBody(descriptionBody, y + 22);

        string details = DescribeEffects(item, grade, priceAdjustment);
        bool showEffects = details.Length > 0;
        divider.gameObject.SetActive(showEffects);
        effectsLabel.gameObject.SetActive(showEffects);
        effectsBody.gameObject.SetActive(showEffects);
        if (showEffects)
        {
            Place(divider.rectTransform, Padding, y + 10, InnerWidth, 1);
            Place(effectsLabel.rectTransform, Padding, y + 19, InnerWidth, 20);
            effectsBody.text = details;
            y = PlaceBody(effectsBody, y + 42);
        }

        card.sizeDelta = new Vector2(Width, y + Padding);
    }

    internal static FoodBuffData FoodEffect(Item item)
    {
        if (item == null || item.RecipeToUnlock != null) return null;
        var player = Manager.Instance != null ? Manager.Instance.player : null;
        return player != null ? player.GetComponent<PlayerFoodConsumer>()?.FindFoodEffect(item) : null;
    }

    private string DescribeEffects(Item item, DishGrade grade, int priceAdjustment)
    {
        effects.Clear();
        int price = DishGradeUtility.CalculatePrice(item, grade, priceAdjustment);
        if (price > 0) effects.Append("<b>판매가</b>  ").Append(price.ToString("N0")).AppendLine("원");

        var food = FoodEffect(item);
        if (food != null)
        {
            bonuses.Clear();
            EquipmentPresentation.AppendStatEffects(bonuses, food.Bonus(grade));
            if (food.healAmount > 0 || bonuses.Length > 0)
            {
                if (effects.Length > 0) effects.AppendLine();
                effects.Append("<b>").Append(food.SlotName).AppendLine(" · F · 재사용 3초</b>");
                if (food.healAmount > 0) effects.Append("즉시 체력 회복 +").AppendLine(food.Healing(grade).ToString("0.##"));
                if (bonuses.Length > 0)
                {
                    effects.Append("<b>").Append(food.Duration(grade).ToString("0.##")).AppendLine("초 동안</b>");
                    effects.Append(bonuses);
                }
            }
        }

        if (item.itemType == ItemType.Equipment)
        {
            var equipmentEffects = EquipmentPresentation.DescribeEffects(item);
            if (equipmentEffects.Length > 0)
            {
                if (effects.Length > 0) effects.AppendLine();
                effects.AppendLine("<b>착용 시</b>").Append(equipmentEffects);
            }
            effects.AppendLine().AppendLine().Append(EquipmentComparison.WithEquipped(item));
        }

        return effects.ToString().TrimEnd();
    }

    private static float PlaceBody(TMP_Text label, float top)
    {
        float height = Mathf.Ceil(label.GetPreferredValues(label.text, InnerWidth, 0).y) + 2;
        Place(label.rectTransform, Padding, top, InnerWidth, height);
        return top + height;
    }

    private void PositionCard()
    {
        var bounds = overlay.rect;
        var size = card.sizeDelta;
        bool docked = inventoryWindow != null && anchor.IsChildOf(inventoryWindow);
        (docked ? inventoryWindow : anchor).GetWorldCorners(corners);
        var sourceCanvas = anchor.GetComponentInParent<Canvas>()?.rootCanvas;
        Camera camera = sourceCanvas != null && sourceCanvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? sourceCanvas.worldCamera : null;
        Vector2 left = RectTransformUtility.WorldToScreenPoint(camera, corners[1]);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, left, null, out left);

        if (docked)
        {
            Vector2 bottom = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, bottom, null, out bottom);
            float centerY = (left.y + bottom.y) * 0.5f;
            float dockWidth = left.x - bounds.xMin - InventoryDockMargin;
            float dockHeight = 2 * (Mathf.Min(centerY - bounds.yMin, bounds.yMax - centerY) - InventoryDockMargin);
            float dockScale = Mathf.Clamp01(Mathf.Min(dockWidth / size.x, dockHeight / size.y));
            if (dockScale <= 0) return;
            card.localScale = Vector3.one * dockScale;
            card.localPosition = new Vector3(left.x - size.x * dockScale, centerY + size.y * dockScale * 0.5f, 0);
            return;
        }

        Vector2 right = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(overlay, right, null, out right);
        const float margin = 10f;
        float scale = Mathf.Clamp01(Mathf.Min((bounds.width - margin * 2) / size.x,
            (bounds.height - margin * 2) / size.y));
        if (scale <= 0) return;
        card.localScale = Vector3.one * scale;
        size *= scale;
        float x = right.x + margin;
        if (x + size.x > bounds.xMax - margin) x = left.x - size.x - margin;
        x = Mathf.Clamp(x, bounds.xMin + margin, bounds.xMax - margin - size.x);
        float y = Mathf.Clamp(right.y + 3, bounds.yMin + margin + size.y, bounds.yMax - margin);
        card.localPosition = new Vector3(x, y, 0);
    }

    private TMP_Text Label(Transform parent, string name, int size, Color color, FontStyles style = FontStyles.Normal)
    {
        var label = Rect(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
        if (tooltipText != null) label.font = tooltipText.font;
        label.fontSize = size;
        label.color = color;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.TopLeft;
        label.raycastTarget = false;
        return label;
    }

    private static Image Box(Transform parent, string name, Color color)
    {
        var image = Rect(parent, name).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform Rect(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
    }
}
