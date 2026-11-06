using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Read-only overview for the stats page of the tavern journal.</summary>
internal sealed class StatJournalOverview
{
    private const float Left = 40f;
    private const float Right = 550f;
    private const float ColumnWidth = 490f;
    private const float HealthTrackWidth = ColumnWidth - 79f;
    private const float FoodContentWidth = ColumnWidth - 16f;
    private const float FoodContentHeight = 178f;
    private const float FoodTrackWidth = FoodContentWidth - 69f;

    private static readonly string[] StatNames =
    {
        "최대 체력", "근접 공격력", "투척 공격력", "방어력", "치명타 확률", "치명타 배율", "이동 속도", "공격 간격"
    };
    private static readonly string[] GearNames = { "모자", "작업복", "신발", "장신구" };
    private static readonly int[] GearIcons = { 8, 9, 6, 10 };
    private static readonly Color Green = new Color32(190, 229, 151, 255);
    private static readonly Color Red = new Color32(255, 180, 148, 255);
    private static readonly Color Muted = new Color32(228, 206, 170, 255);
    private static readonly Color Track = new Color32(60, 39, 36, 255);
    private static Sprite[] icons;

    private readonly Font font;
    private readonly Text healthLabel, emptyLabel, tipTitle, tipDetails;
    private readonly Image healthFill;
    private readonly Text[] values = new Text[8];
    private readonly Text[] bonuses = new Text[8];
    private readonly Image[] gearIcons = new Image[4];
    private readonly Text[] gearLabels = new Text[4];
    private readonly ScrollRect foodScroll;
    private readonly RectTransform foodContent, tooltip;
    private readonly List<FoodCard> cards = new List<FoodCard>();
    private readonly HashSet<int> shownFoods = new HashSet<int>();
    private FoodCard hovered;

    internal GameObject Body { get; }

    internal StatJournalOverview(RectTransform parent, Font font)
    {
        this.font = font;
        LoadIcons();

        foreach (Transform child in parent)
        {
            string name = child.name;
            if (name == "HealthText" || name == "HealthTrack" || name == "HealthFill" ||
                name == "StatsTitle" || name == "StatsTitleWood" ||
                name == "EquipmentTitle" || name == "EquipmentTitleWood" ||
                name == "FoodTitle" || name == "FoodTitleWood" || name == "FoodEffectsScroll" ||
                name == "StatsNote" || name == "FoodNote" ||
                name.StartsWith("StatRow", System.StringComparison.Ordinal) ||
                name.StartsWith("EquipmentRow", System.StringComparison.Ordinal))
                child.gameObject.SetActive(false);
        }

        AlignSharedControls(parent);

        var root = Rect(parent, "VisualOverview", 0, 0, parent.rect.width, parent.rect.height);
        Body = root.gameObject;

        var health = Wood(parent, "HealthCard", Left, 100, ColumnWidth, 60);
        var healthFrame = TavernHudTheme.HealthFrame;
        if (healthFrame != null)
        {
            var frame = health.GetComponent<Image>();
            frame.sprite = healthFrame;
            frame.type = Image.Type.Sliced;
        }
        Icon(health, "Heart", icons[0], 13, 10, 40);
        Label(health, "Caption", "체력", 63, 4, 74, 19, 15, TavernUiTheme.Cream);
        var hpTrack = Box(health, "Track", 63, 25, HealthTrackWidth, 27, Track, false).rectTransform;
        healthFill = Box(hpTrack, "Fill", 2, 2, HealthTrackWidth - 4, 23, Color.white, false);
        healthFill.sprite = TavernHudTheme.HealthFill;
        healthFill.type = Image.Type.Sliced;
        Box(healthFill.rectTransform, "Highlight", 0, 0, 0, 3, new Color(1f, 1f, 1f, 0.26f), false)
            .rectTransform.anchorMax = new Vector2(1, 1);
        healthLabel = Label(hpTrack, "Value", "", 2, 1, HealthTrackWidth - 4, 25, 16, Color.white, TextAnchor.MiddleCenter);
        var outline = healthLabel.gameObject.AddComponent<Outline>();
        outline.effectColor = Track;

        Heading(root, "StatsHeader", "최종 능력치", icons[3], Left, 181, ColumnWidth);
        for (int i = 0; i < values.Length; i++)
        {
            var row = Wood(root, "Stat" + i, Left, 223 + i * 51, ColumnWidth, 45);
            if (i % 2 == 1) row.GetComponent<Image>().color = new Color32(222, 196, 163, 255);
            Icon(row, "Icon", icons[i], 10, 9, 27);
            Label(row, "Name", StatNames[i], 47, 0, 204, 45, 18, TavernUiTheme.Cream);
            values[i] = Label(row, "Value", "", 249, 0, 120, 45, 20, TavernUiTheme.Cream, TextAnchor.MiddleRight);
            bonuses[i] = Label(row, "Modifier", "", 377, 0, 99, 45, 15, Green, TextAnchor.MiddleRight);
        }
        Label(root, "StatsKey", "색 숫자 · 장비와 음식이 바꾼 수치", Left + 8, 634, ColumnWidth - 16, 20, 13, TavernUiTheme.Ink);

        Heading(root, "GearHeader", "장착 장비", icons[8], Right, 181, ColumnWidth);
        for (int i = 0; i < gearIcons.Length; i++)
        {
            var card = Wood(root, "Gear" + i, Right + (i % 2) * 250, 223 + (i / 2) * 81, 240, 72);
            var recess = Box(card, "Slot", 10, 12, 48, 48, new Color32(144, 105, 76, 255), false).rectTransform;
            gearIcons[i] = Icon(recess, "EquipmentIcon", icons[GearIcons[i]], 4, 4, 40);
            Label(card, "SlotName", GearNames[i], 68, 10, 160, 19, 15, TavernUiTheme.Gold);
            gearLabels[i] = Label(card, "ItemName", "", 68, 29, 160, 33, 16, TavernUiTheme.Cream);
            gearLabels[i].resizeTextForBestFit = true;
            gearLabels[i].resizeTextMinSize = 11;
            gearLabels[i].resizeTextMaxSize = 16;
            int gearIndex = i;
            var hitArea = card.GetComponent<Image>();
            hitArea.raycastTarget = true;
            card.gameObject.AddComponent<EncyclopediaEntryHover>().OnHover = inside =>
            {
                var equipment = EquipmentManager.Instance;
                var item = equipment != null ? equipment.GetEquipped(EquipmentPresentation.DisplaySlots[gearIndex]) : null;
                if (inside && item != null)
                    TooltipUI.Instance?.Show(EquipmentPresentation.Tooltip(item), card.position);
                else TooltipUI.Instance?.Hide();
            };
        }

        Heading(root, "FoodHeader", "음식 효과", icons[11], Right, 390, ColumnWidth);
        var food = Wood(root, "FoodFrame", Right, 431, ColumnWidth, FoodContentHeight + 16);
        var viewport = Box(food, "Viewport", 8, 8, FoodContentWidth, FoodContentHeight, Color.clear, true).rectTransform;
        viewport.gameObject.AddComponent<RectMask2D>();
        foodContent = Rect(viewport, "Content", 0, 0, FoodContentWidth, FoodContentHeight);
        foodScroll = food.gameObject.AddComponent<ScrollRect>();
        foodScroll.viewport = viewport;
        foodScroll.content = foodContent;
        foodScroll.horizontal = false;
        foodScroll.movementType = ScrollRect.MovementType.Clamped;
        foodScroll.scrollSensitivity = 32;
        emptyLabel = Label(viewport, "Empty", "적용 중인 음식 효과가 없어요.\n음식을 손에 들고 F로 먹을 수 있어요.", 14, 0, FoodContentWidth - 28, FoodContentHeight,
            16, Muted, TextAnchor.MiddleCenter);
        Label(root, "FoodKey", "효과 카드에 마우스를 올려 상세 보기", Right + 8, 634, ColumnWidth - 16, 20, 13, TavernUiTheme.Ink);

        tooltip = Wood(root, "FoodTooltip", Right, 258, ColumnWidth, 126);
        tipTitle = Label(tooltip, "Title", "", 14, 6, ColumnWidth - 28, 23, 17, TavernUiTheme.Gold);
        tipDetails = Label(tooltip, "Details", "", 14, 32, ColumnWidth - 28, 83, 15, TavernUiTheme.Cream, TextAnchor.UpperLeft);
        ClearHover();
    }

    private static void AlignSharedControls(RectTransform parent)
    {
        Align(parent, "Header", 14, 14, parent.rect.width - 28);
        var header = (RectTransform)parent.Find("Header");
        header.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 66);
        Align(parent, "Eyebrow", 32, 19);
        Align(parent, "Title", 32, 34);
        Align(parent, "CloseButton", parent.rect.width - 141, 27);
        Align(parent, "FooterLine", Left, 665, Right + ColumnWidth - Left);
        Align(parent, "Footer", Left, 672, Right + ColumnWidth - Left);
    }

    private static void Align(RectTransform parent, string name, float x, float y, float? width = null)
    {
        if (parent.Find(name) is not RectTransform rect) return;
        rect.anchoredPosition = new Vector2(x, -y);
        if (width.HasValue) rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width.Value);
    }

    internal void ResetFoodScroll()
    {
        ClearHover();
        Canvas.ForceUpdateCanvases();
        foodScroll.verticalNormalizedPosition = 1;
    }

    internal void ClearHover()
    {
        TooltipUI.Instance?.Hide();
        hovered = null;
        tooltip.gameObject.SetActive(false);
    }

    internal void Refresh(PlayerStats stats, PlayerHealth health, EquipmentManager equipment, PlayerFoodConsumer consumer)
    {
        var current = stats.Current;
        var baseline = stats.WithoutModifiers;
        float maximum = health != null ? health.Maximum : current.maxHealth;
        float hp = health != null ? health.Current : maximum;
        float ratio = maximum > 0 ? Mathf.Clamp01(hp / maximum) : 0;
        healthLabel.text = $"{hp:0.#} / {maximum:0.#}" + (health != null && health.IsDead ? "  ·  사망" : "");
        healthFill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, (HealthTrackWidth - 4) * ratio);
        healthFill.enabled = ratio > 0;
        healthFill.color = ratio <= 0.25f ? new Color32(225, 120, 120, 255) : Color.white;

        for (int i = 0; i < values.Length; i++)
        {
            float value = StatAt(current, i);
            float delta = StatAt(current, i) - StatAt(baseline, i);
            values[i].text = i == 5 ? $"×{value:0.##}" : value.ToString("0.##") + Unit(i, false);
            bonuses[i].text = Signed(i, delta);
            bonuses[i].color = (i == 7 ? delta < 0 : delta > 0) ? Green : Red;
        }

        for (int i = 0; i < gearIcons.Length; i++)
        {
            Item item = equipment != null ? equipment.GetEquipped(EquipmentPresentation.DisplaySlots[i]) : null;
            bool hasIcon = item != null && item.icon != null;
            gearIcons[i].sprite = hasIcon ? item.icon : icons[GearIcons[i]];
            gearIcons[i].enabled = gearIcons[i].sprite != null;
            gearIcons[i].color = hasIcon ? Color.white : new Color32(36, 26, 24, 200);
            gearLabels[i].text = item != null ? item.itemName : "미장착";
            gearLabels[i].color = item != null ? TavernUiTheme.Cream : Muted;
        }

        RefreshFood(stats, consumer);
    }

    private void RefreshFood(PlayerStats stats, PlayerFoodConsumer consumer)
    {
        int count = 0;
        shownFoods.Clear();
        if (consumer != null && consumer.Foods != null)
        {
            foreach (var effect in consumer.Foods)
            {
                if (effect == null || effect.food == null) continue;
                float seconds = stats.GetRemainingSeconds("Food:" + effect.food.itemId);
                if (seconds <= 0 || !shownFoods.Add(effect.food.itemId)) continue;
                if (count == cards.Count) cards.Add(CreateFoodCard(count));
                var card = cards[count++];
                if (hovered == card && card.Effect != effect) ClearHover();
                card.Effect = effect;
                card.Root.gameObject.SetActive(true);
                card.Icon.sprite = effect.food.icon != null ? effect.food.icon : icons[11];
                card.Icon.enabled = card.Icon.sprite != null;
                card.Title.text = effect.food.itemName;
                card.Time.text = $"{Mathf.CeilToInt(seconds)}초";
                card.Fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                    FoodTrackWidth * Mathf.Clamp01(seconds / Mathf.Max(1, effect.duration)));
            }
        }

        for (int i = count; i < cards.Count; i++)
        {
            if (hovered == cards[i]) ClearHover();
            cards[i].Root.gameObject.SetActive(false);
        }
        emptyLabel.gameObject.SetActive(count == 0);
        foodContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Max(FoodContentHeight, count * 53 - 5));
    }

    private FoodCard CreateFoodCard(int index)
    {
        var image = Box(foodContent, "Effect" + index, 0, index * 53, FoodContentWidth, 48, Track, true);
        TavernUiTheme.SkinInset(image);
        image.color = new Color32(231, 198, 151, 255);
        var root = image.rectTransform;
        var card = new FoodCard
        {
            Root = root,
            Icon = Icon(root, "Dish", null, 8, 6, 36),
            Title = Label(root, "Name", "", 52, 3, FoodContentWidth - 143, 24, 16, TavernUiTheme.Ink),
            Time = Label(root, "Remaining", "", FoodContentWidth - 87, 3, 69, 24, 15, TavernUiTheme.Ink, TextAnchor.MiddleRight)
        };
        card.Title.horizontalOverflow = HorizontalWrapMode.Wrap;
        var track = Box(root, "Track", 52, 31, FoodTrackWidth, 8, Track, false);
        card.Fill = Box(track.rectTransform, "Fill", 0, 0, FoodTrackWidth, 8, new Color32(109, 145, 71, 255), false);
        root.gameObject.AddComponent<EncyclopediaEntryHover>().OnHover = entered =>
        {
            if (entered) ShowFoodTooltip(card);
            else if (hovered == card) ClearHover();
        };
        return card;
    }

    private void ShowFoodTooltip(FoodCard card)
    {
        if (card.Effect == null || !card.Root.gameObject.activeInHierarchy) return;
        hovered = card;
        tipTitle.text = card.Effect.food.itemName;
        var details = new StringBuilder();
        int written = 0;
        for (int i = 0; i < StatNames.Length; i++)
        {
            string change = Signed(i, StatAt(card.Effect.bonus, i));
            if (change.Length == 0) continue;
            if (written > 0) details.Append(written % 2 == 0 ? "\n" : "   ·   ");
            details.Append(StatNames[i]).Append(' ').Append(change);
            written++;
        }
        tipDetails.text = written > 0 ? details.ToString() : "지속 능력치 변화 없음";
        tooltip.gameObject.SetActive(true);
    }

    private static string Unit(int index, bool difference) => index switch
    {
        3 or 4 => difference ? "%p" : "%",
        7 => "초",
        _ => ""
    };

    private static string Signed(int index, float value)
    {
        if (Mathf.Abs(value) < 0.005f) return "";
        return value.ToString("+0.##;-0.##") + Unit(index, true);
    }

    private static float StatAt(StatValues values, int index) => index switch
    {
        0 => values.maxHealth,
        1 => values.meleeDamage,
        2 => values.throwDamage,
        3 => values.defence,
        4 => values.criticalChance,
        5 => values.criticalMultiplier,
        6 => values.moveSpeed,
        _ => values.attackInterval
    };

    private void Heading(RectTransform parent, string name, string title, Sprite sprite, float x, float y, float width)
    {
        var heading = Wood(parent, name, x, y, width, 34);
        Icon(heading, "Icon", sprite, 10, 6, 22);
        Label(heading, "Label", title, 43, 0, width - 54, 34, 20, TavernUiTheme.Cream);
    }

    private Text Label(RectTransform parent, string name, string caption, float x, float y, float width, float height,
        int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var label = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.text = caption;
        label.fontSize = size;
        label.color = color;
        label.alignment = alignment;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Wood(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var image = Box(parent, name, x, y, width, height, Track, false);
        TavernUiTheme.SkinDark(image);
        return image.rectTransform;
    }

    private static Image Icon(RectTransform parent, string name, Sprite sprite, float x, float y, float size)
    {
        var image = Box(parent, name, x, y, size, size, Color.white, false);
        image.sprite = sprite;
        image.preserveAspect = true;
        image.enabled = sprite != null;
        return image;
    }

    private static Image Box(RectTransform parent, string name, float x, float y, float width, float height,
        Color color, bool raycast)
    {
        var image = Rect(parent, name, x, y, width, height).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static RectTransform Rect(RectTransform parent, string name, float x, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    internal static Sprite GetIcon(int index)
    {
        LoadIcons();
        return icons[index];
    }

    private static void LoadIcons()
    {
        if (icons != null) return;
        icons = new Sprite[12];
        var atlas = Resources.Load<Texture2D>("TavernUI/StatIcons");
        if (atlas == null || atlas.width != 64 || atlas.height != 48) return;
        for (int i = 0; i < icons.Length; i++)
            icons[i] = Sprite.Create(atlas, new Rect(i % 4 * 16, (2 - i / 4) * 16, 16, 16),
                new Vector2(0.5f, 0.5f), 16, 0, SpriteMeshType.FullRect);
    }

    private sealed class FoodCard
    {
        internal RectTransform Root;
        internal Image Icon, Fill;
        internal Text Title, Time;
        internal FoodBuffData Effect;
    }
}

