using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// The combat and life tabs share the same investment and skill controls.
public sealed class StatProgressionView
{
    private const int TierCount = PlayerProgression.MaxStatPoints / PlayerProgression.SkillMilestone;
    private const float ProgressWidth = 183;
    private static readonly string[] Names = { "근접 공격력", "방어력", "최대 체력", "스킬 공격력", "요리", "경영", "채집" };
    private static readonly int[] Icons = { 1, 3, 0, 2, 11, 9, 6 };
    private static readonly Color Paper = new Color32(248, 219, 171, 255);
    private static readonly Color Gold = new Color32(184, 117, 40, 255);
    private static readonly Color Ink = TavernUiTheme.Ink;
    private static readonly Color Green = new Color32(53, 82, 43, 255);
    private static Dictionary<PlayerSkill, Sprite> skillIcons;

    private readonly PlayerProgression progression;
    private readonly Font font;
    private readonly PixelWindowTheme theme;
    private readonly GameObject page, skillControls, traySkill;
    private readonly Text traySkillStatus;
    private readonly Button overviewTab, combatTab, lifeTabButton;
    private readonly Text summary, pointsLabel, skillTitle, skillSummary, tierStatus, detail, info;
    private readonly StatRow[] rows = new StatRow[PlayerProgression.StatCount];
    private readonly Button[] tierButtons = new Button[TierCount];
    private readonly Text[] tierLabels = new Text[TierCount];
    private readonly SkillCard[] cards = new SkillCard[2];
    private InvestableStat selected = InvestableStat.Defence;
    private int selectedTier;
    private bool lifeTab;
    private GameObject journalOverview;

    public StatProgressionView(RectTransform window, Font font, PlayerProgression progression)
    {
        this.font = font;
        theme = window.GetComponent<PixelWindowTheme>();
        this.progression = progression;
        overviewTab = ButtonAt(window, "OverviewTab", "능력치", 486, -94, 120, 34, Hide);
        combatTab = ButtonAt(window, "CombatTab", "전투", 617, -94, 120, 34, () => Show(false));
        lifeTabButton = ButtonAt(window, "LifeTab", "생활", 748, -94, 120, 34, () => Show(true));

        page = Box(window, "StatProgressionPage", 20, -170, 860, 448, Paper).gameObject;
        var root = page.transform;
        TavernUiTheme.SkinLedgerPaper(page.GetComponent<Image>());
        summary = Label(root, "Title", 16, -7, 420, 28, 24, bold: true);
        Label(root, "InvestmentNote", 16, -36, 476, 20, 15).text = "능력치를 선택해 보상을 확인하세요.";
        var badge = Wood(root, "PointsBadge", 610, -10, 234, 43);
        Label(badge.transform, "Caption", 15, 0, 127, 43, 17, bold: true).text = "남은 포인트";
        pointsLabel = Label(badge.transform, "Points", 132, 0, 86, 43, 24, TextAnchor.MiddleRight, true);
        foreach (var label in badge.GetComponentsInChildren<Text>()) label.color = TavernUiTheme.Cream;

        for (int i = 0; i < rows.Length; i++)
            rows[i] = CreateRow(root, (InvestableStat)i);

        var trayCard = Box(root, "DoublePlateTraySkill", 16, -307, 308, 72, Paper);
        TavernUiTheme.SkinSolidInset(trayCard, Paper);
        traySkill = trayCard.gameObject;
        var trayIcon = Box(traySkill.transform, "Icon", 11, -15, 34, 34, Color.white);
        trayIcon.sprite = Resources.Load<Sprite>("StoreService/MenuStock");
        trayIcon.preserveAspect = true;
        trayIcon.enabled = trayIcon.sprite != null;
        Label(traySkill.transform, "Name", 53, -7, 135, 27, 17, bold: true).text = "두 접시 쟁반";
        traySkillStatus = Label(traySkill.transform, "Status", 186, -7, 109, 27, 13, TextAnchor.MiddleRight, true);
        Label(traySkill.transform, "Description", 53, -35, 243, 24, 14).text = "T키 · 손과 쟁반 사이에 요리 옮기기";
        traySkill.SetActive(false);

        detail = Label(root, "RuntimeDetails", 20, -388, 298, 48, 13);
        var heading = Wood(root, "SkillHeading", 344, -65, 500, 55).transform;
        skillTitle = Label(heading, "SkillTitle", 14, -5, 471, 25, 21, bold: true);
        skillSummary = Label(heading, "SkillSummary", 14, -30, 471, 19, 15);
        skillTitle.color = TavernUiTheme.Cream;
        skillSummary.color = TavernUiTheme.Gold;

        skillControls = new GameObject("SkillControls", typeof(RectTransform));
        skillControls.transform.SetParent(root, false);
        Place((RectTransform)skillControls.transform, 344, -128, 500, 273);
        var skills = skillControls.transform;
        for (int tier = 0; tier < TierCount; tier++)
        {
            int index = tier;
            tierButtons[tier] = ButtonAt(skills, "Tier" + tier, "", tier * 102, 0, 92, 43, () =>
            {
                selectedTier = index;
                Refresh();
            });
            tierLabels[tier] = Label(tierButtons[tier].transform, "TierStatus", 4, -2, 84, 39, 14, TextAnchor.MiddleCenter, true);
        }
        tierStatus = Label(skills, "SkillTierStatus", 2, -48, 496, 25, 15, bold: true);
        for (int option = 0; option < cards.Length; option++)
            cards[option] = CreateCard(skills, option);
        Label(skills, "SelectionNote", 2, -236, 496, 36, 14).text =
            "10점마다 두 스킬 중 하나를 선택할 수 있어요. 선택은 되돌릴 수 없어요.";
        var infoPanel = Box(root, "SkillInfoPanel", 344, -128, 500, 239, Paper);
        theme?.Skin(infoPanel);
        info = Label(infoPanel.transform, "SkillInfo", 20, -12, 460, 215, 18, TextAnchor.UpperLeft);
        Hide();
    }

    private StatRow CreateRow(Transform root, InvestableStat stat)
    {
        int index = (int)stat;
        var frame = Box(root, "StatRow" + index, 16, -65, 308, 73, Paper);
        TavernUiTheme.SkinSolidInset(frame, Paper);
        var inspect = ButtonAt(frame.transform, "Inspect", "", 0, 0, 248, 73, () => Select(stat), false);
        inspect.image.color = Color.clear;
        inspect.transition = Selectable.Transition.None;
        var surface = frame.transform.Find("PaperSurface").GetComponent<Image>();
        var icon = Box(frame.transform, "Icon", 13, -12, 31, 31, Color.white);
        icon.sprite = StatJournalOverview.GetIcon(Icons[index]);
        icon.preserveAspect = true;
        icon.enabled = icon.sprite != null;
        Label(frame.transform, "StatName", 52, -7, 122, 24, 17, bold: true).text = Names[index];
        var count = Label(frame.transform, "Count", 172, -7, 64, 24, 15, TextAnchor.MiddleRight, true);
        var track = Box(frame.transform, "ProgressTrack", 52, -33, ProgressWidth, 6, new Color32(150, 109, 76, 255));
        var fill = Box(track.transform, "Progress", 0, 0, 0, 6, new Color32(102, 130, 65, 255));
        var effect = Label(frame.transform, "Effect", 52, -44, 187, 20, 13);
        var invest = ButtonAt(frame.transform, "Invest", "+1", 249, -16, 49, 41, () =>
        {
            if (selected != stat) Select(stat);
            progression.TryInvest(stat);
            Refresh();
        });
        return new StatRow(frame, surface, fill, count, effect, invest);
    }

    private SkillCard CreateCard(Transform root, int option)
    {
        const float width = 244;
        var button = ButtonAt(root, "SkillOption" + option, "", option * 256, -78, width, 146, () =>
        {
            progression.TryChooseSkill(selected, selectedTier, option);
            Refresh();
        });
        // Locked cards keep their paper contrast while only the interaction is disabled.
        var colors = button.colors;
        colors.disabledColor = Color.white;
        button.colors = colors;
        var rootCard = button.transform;
        var icon = Box(rootCard, "SkillIcon", 12, -7, 31, 31, Color.white);
        icon.preserveAspect = true;
        Label(rootCard, "OptionTitle", 48, -9, 94, 27, 18, bold: true).text = $"선택지 {option + 1}";
        var status = Label(rootCard, "OptionStatus", 141, -9, 89, 27, 14, TextAnchor.MiddleRight, true);
        var padlock = Box(rootCard, "Padlock", 180, -17, 13, 13, Color.clear);
        Box(padlock.transform, "Shackle", 3, 0, 7, 7, Ink);
        Box(padlock.transform, "ShackleOpening", 5, -2, 3, 5, Paper);
        Box(padlock.transform, "LockBody", 0, -5, 13, 8, Ink);
        Box(rootCard, "Divider", 13, -40, 218, 1, new Color32(153, 104, 68, 255));
        var description = Label(rootCard, "Description", 13, -49, 216, 85, 18, TextAnchor.UpperLeft);
        return new SkillCard(button, icon, padlock, status, description);
    }

    internal void AttachJournalOverview(GameObject overview)
    {
        journalOverview = overview;
        PlaceJournalTab(overviewTab, 550);
        PlaceJournalTab(combatTab, 715);
        PlaceJournalTab(lifeTabButton, 880);
        var rect = (RectTransform)page.transform;
        const float scale = 1.08f;
        rect.localScale = Vector3.one * scale;
        rect.anchoredPosition = new Vector2((1080 - rect.sizeDelta.x * scale) / 2, -175);
    }

    private static void PlaceJournalTab(Button button, float x)
    {
        var rect = (RectTransform)button.transform;
        Place(rect, x, -113, 160, 34);
        Place((RectTransform)rect.Find("Label"), 0, 0, 160, 34);
    }

    public void Hide()
    {
        page.SetActive(false);
        if (journalOverview != null) journalOverview.SetActive(true);
        StyleTabs(overviewTab);
    }

    public void Show(bool life)
    {
        lifeTab = life;
        if (journalOverview != null) journalOverview.SetActive(false);
        page.SetActive(true);
        StyleTabs(life ? lifeTabButton : combatTab);
        Select(life ? InvestableStat.Cooking : InvestableStat.Defence);
    }

    private void StyleTabs(Button active)
    {
        if (!TavernUiTheme.Active) return;
        var muted = new Color32(208, 179, 148, 255);
        overviewTab.image.color = active == overviewTab ? Color.white : muted;
        combatTab.image.color = active == combatTab ? Color.white : muted;
        lifeTabButton.image.color = active == lifeTabButton ? Color.white : muted;
    }

    private void Select(InvestableStat stat)
    {
        selected = stat;
        selectedTier = Mathf.Min(FirstUnchosenTier(), TierCount - 1);
        Refresh();
    }

    private int FirstUnchosenTier()
    {
        for (int tier = 0; tier < TierCount; tier++)
            if (progression.GetSkillChoice(selected, tier) < 0) return tier;
        return TierCount;
    }

    public void Refresh()
    {
        if (!page.activeSelf) return;
        summary.text = lifeTab ? "생활 성장" : "전투 성장";
        pointsLabel.text = progression.AvailablePoints.ToString("N0");
        int position = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            var stat = (InvestableStat)i;
            bool visible = (i >= (int)InvestableStat.Cooking) == lifeTab;
            row.Frame.gameObject.SetActive(visible);
            if (!visible) continue;

            Place(row.Frame.rectTransform, 16, -65 - position++ * 78, 308, 73);
            bool isSelected = stat == selected;
            row.Frame.color = isSelected ? Gold : new Color32(108, 70, 46, 255);
            row.Surface.color = isSelected ? new Color32(255, 228, 162, 255) : Paper;
            int points = progression.GetInvested(stat);
            row.Count.text = $"{points} / {PlayerProgression.MaxStatPoints}";
            row.Fill.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                ProgressWidth * Mathf.Clamp01(points / (float)PlayerProgression.MaxStatPoints));
            var bonus = PlayerProgression.GetBonus(stat, points);
            var next = PlayerProgression.GetBonus(stat, points + 1) - bonus;
            string unit = stat == InvestableStat.Gathering ? "%" :
                stat == InvestableStat.Defence || stat == InvestableStat.Cooking || stat == InvestableStat.Management ? "%p" : "";
            row.Effect.text = points >= PlayerProgression.MaxStatPoints ? $"누적 +{bonus:0.##}{unit} · 최대" :
                $"누적 +{bonus:0.##}{unit} · 다음 +{next:0.##}{unit}";
            row.Invest.interactable = progression.CanInvest(stat);
        }
        RefreshSkills();
    }

    private void RefreshSkills()
    {
        bool gathering = selected == InvestableStat.Gathering;
        bool showTray = lifeTab && selected == InvestableStat.Management && StoreManager.Instance?.UsesDailyMenu == true;
        traySkill.SetActive(showTray);
        if (showTray)
        {
            bool learned = progression.HasSkill(PlayerSkill.DoublePlateTray);
            traySkillStatus.text = learned ? "✓ 습득 완료" : $"경영 {PlayerSkillCatalog.DoublePlateTrayPoints}점";
            traySkillStatus.color = learned ? Green : Ink;
        }
        detail.text = gathering
            ? $"채집 속도와 수확량이 함께 증가해요.\n2초 채집 기준 현재 {progression.Gathering.GetDuration(2f):0.00}초"
            : lifeTab
            ? selected == InvestableStat.Management
                ? $"확장 적립 {progression.Skills.ExpansionCredit}원 / 강화 적립 {progression.Skills.UpgradeCredit}원\n미회수 확장 투자 {progression.Skills.ExpansionInvestment}원"
                : progression.Skills.CookingStatus + "\n스킬은 등급 판정에 적용돼요."
            : $"현재 보호막 {progression.Skills.Shield:0.#}";

        var definitions = PlayerSkillCatalog.GetDefinitions(selected);
        bool hasSkills = definitions.Length > 0;
        skillControls.SetActive(hasSkills);
        info.transform.parent.gameObject.SetActive(!hasSkills);
        if (selected == InvestableStat.SkillAttack)
        {
            var combat = progression.Combat;
            skillTitle.text = "스킬 공격력 효과";
            skillSummary.text = "모아 베기, 연쇄 투척, 도형 폭발의 피해가 증가해요.";
            detail.text = "일반 칼 던지기의 피해는 항상 1이에요.";
            float polygon = combat.chainPolygonDamage + combat.CurrentChainDamage;
            info.text = $"모아 베기 피해  {combat.CurrentHeavyDamage:0.##}\n" +
                $"연쇄 투척 첫 타격  {combat.CurrentChainDamage:0.##}\n\n" +
                "도형 폭발 피해 · 서로 다른 적 적중 수\n" +
                $"3마리  {polygon:0.##}    4마리  {polygon * PlayerCombatSkills.PolygonMultiplier(4, combat.chainPolygonBonusPerHit):0.##}\n" +
                $"5마리  {polygon * PlayerCombatSkills.PolygonMultiplier(5, combat.chainPolygonBonusPerHit):0.##}    6마리  {polygon * PlayerCombatSkills.PolygonMultiplier(6, combat.chainPolygonBonusPerHit):0.##}";
            return;
        }
        skillTitle.text = gathering ? "채집 숙련 효과" : $"{Names[(int)selected]} 스킬";
        if (!hasSkills)
        {
            skillSummary.text = gathering ? "포인트를 투자해 채집 효율을 높여요." : "능력치에 포인트를 투자할 수 있어요.";
            if (gathering)
            {
                var effect = progression.Gathering;
                var fatigue = TimeManager.Instance?.SleepFatigueStatus ?? default;
                string fatigueLine = fatigue.IsActive
                    ? $"피로 -{fatigue.PenaltyPercent}% · {StoreBedroom.FormatDuration(fatigue.RemainingMinutes)} 남음\n" : "";
                info.text = $"채집 속도 {(effect.SpeedMultiplier - 1f) * 100f:+0.##;-0.##;0}%\n" +
                    $"추가 수확량 +{effect.YieldBonus * 100f:0.##}%\n" +
                    $"기본 2초 채집 → {effect.GetDuration(2f):0.00}초\n" + fatigueLine + "\n" +
                    "수확량 보너스는 기본 수량에 비례해 추가 아이템을 얻을 확률로 적용돼요.\n\n" +
                    "자원 가까이에서 마우스 왼쪽 버튼을 누르고 있으면 채집할 수 있어요.";
            }
            else
            {
                info.text = "등록된 스킬이 없어요.\n포인트를 투자하면 능력치가 증가해요.";
            }
            return;
        }

        int nextTier = FirstUnchosenTier();
        skillSummary.text = nextTier == TierCount ? "모든 단계 선택 완료" :
            progression.CanChooseSkill(selected, nextTier) ? $"선택 가능 · {Threshold(nextTier)}점" : $"다음 해금 · {Threshold(nextTier)}점";
        for (int tier = 0; tier < TierCount; tier++)
        {
            bool chosen = progression.GetSkillChoice(selected, tier) >= 0;
            bool unlocked = progression.CanChooseSkill(selected, tier);
            tierLabels[tier].text = $"{Threshold(tier)}점\n{(chosen ? "완료" : unlocked ? "선택 가능" : "잠김")}";
            tierButtons[tier].image.color = tier == selectedTier ? new Color32(255, 222, 147, 255) :
                new Color32(227, 205, 179, 255);
        }

        int choice = progression.GetSkillChoice(selected, selectedTier);
        bool canChoose = progression.CanChooseSkill(selected, selectedTier);
        bool locked = choice < 0 && !canChoose;
        tierStatus.text = choice >= 0 ? $"{Threshold(selectedTier)}점 · 선택 완료" :
            canChoose ? $"{Threshold(selectedTier)}점 · 두 스킬 중 하나를 선택하세요." :
            $"{Threshold(selectedTier)}점에 해금 · 현재 {progression.GetInvested(selected)}점";
        for (int option = 0; option < cards.Length; option++)
        {
            var card = cards[option];
            bool chosen = choice == option;
            card.Button.interactable = canChoose;
            card.Button.image.color = chosen ? new Color32(196, 224, 159, 255) :
                locked || choice >= 0 ? new Color32(240, 221, 197, 255) : Color.white;
            card.Padlock.gameObject.SetActive(locked);
            card.Status.color = chosen ? Green : Ink;
            card.Status.text = chosen ? "✓ 선택 완료" : locked ? "잠김" : canChoose ? "선택하기" : "미선택";
            var skill = definitions[selectedTier * 2 + option];
            card.Icon.sprite = GetSkillIcon(skill.Id);
            card.Icon.enabled = card.Icon.sprite != null;
            card.Description.text = skill.Description;
        }
    }

    private static Sprite GetSkillIcon(PlayerSkill id)
    {
        if (skillIcons == null)
        {
            skillIcons = new Dictionary<PlayerSkill, Sprite>();
            foreach (var sprite in Resources.LoadAll<Sprite>("TavernUI/SkillIcons"))
                if (Enum.TryParse(sprite.name, out PlayerSkill skill)) skillIcons[skill] = sprite;
        }
        return skillIcons.TryGetValue(id, out var icon) ? icon : null;
    }

    private static int Threshold(int tier) => (tier + 1) * PlayerProgression.SkillMilestone;

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static Image Box(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);
        var image = obj.GetComponent<Image>();
        Place(image.rectTransform, x, y, width, height);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static Image Wood(Transform parent, string name, float x, float y, float width, float height)
    {
        var image = Box(parent, name, x, y, width, height, new Color32(72, 47, 38, 255));
        TavernUiTheme.SkinDark(image);
        return image;
    }

    private Text Label(Transform parent, string name, float x, float y, float width, float height, int size,
        TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        var label = obj.GetComponent<Text>();
        Place(label.rectTransform, x, y, width, height);
        label.font = font;
        label.fontSize = size;
        label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        label.alignment = alignment;
        label.color = Ink;
        label.raycastTarget = false;
        return label;
    }

    private Button ButtonAt(Transform parent, string name, string caption, float x, float y, float width, float height,
        UnityEngine.Events.UnityAction action, bool skin = true)
    {
        var image = Box(parent, name, x, y, width, height, Paper);
        image.raycastTarget = true;
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        if (!string.IsNullOrEmpty(caption))
            Label(image.transform, "Label", 0, 0, width, height, 16, TextAnchor.MiddleCenter, true).text = caption;
        if (skin) theme?.SkinButton(button);
        return button;
    }

    private sealed class StatRow
    {
        internal readonly Image Frame, Surface, Fill;
        internal readonly Text Count, Effect;
        internal readonly Button Invest;

        internal StatRow(Image frame, Image surface, Image fill, Text count, Text effect, Button invest)
        {
            Frame = frame;
            Surface = surface;
            Fill = fill;
            Count = count;
            Effect = effect;
            Invest = invest;
        }
    }

    private sealed class SkillCard
    {
        internal readonly Button Button;
        internal readonly Image Icon, Padlock;
        internal readonly Text Status, Description;

        internal SkillCard(Button button, Image icon, Image padlock, Text status, Text description)
        {
            Button = button;
            Icon = icon;
            Padlock = padlock;
            Status = status;
            Description = description;
        }
    }
}

