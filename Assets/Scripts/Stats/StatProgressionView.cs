using UnityEngine;
using UnityEngine.UI;

// 투자 화면을 Play 중에 생성합니다.
public sealed class StatProgressionView
{
    private readonly PlayerProgression progression;
    private readonly Font font;
    private readonly PixelWindowTheme theme;
    private readonly GameObject page;
    private readonly Button overviewTab, combatTab, lifeTabButton;
    private readonly Text summary, skillTitle, detail, gatheringInfo;
    private readonly GameObject[] rows = new GameObject[PlayerProgression.StatCount];
    private readonly Text[] rowLabels = new Text[PlayerProgression.StatCount];
    private readonly Button[] investButtons = new Button[PlayerProgression.StatCount];
    private readonly Button[,] skillButtons = new Button[5, 2];
    private readonly Text[,] skillLabels = new Text[5, 2];
    private readonly Text[] tierLabels = new Text[5];
    private readonly ScrollRect skillScroll;
    private InvestableStat selected = InvestableStat.Defence;
    private bool lifeTab;
    private GameObject journalOverview;
    private static readonly string[] names = { "근접 공격력", "방어력", "최대 체력", "투척 공격력", "요리", "경영", "채집" };

    public StatProgressionView(RectTransform window, Font font, PlayerProgression progression)
    {
        this.font = font;
        theme = window.GetComponent<PixelWindowTheme>();
        this.progression = progression;
        overviewTab = ButtonAt(window, "OverviewTab", "능력치", 486, -94, 120, 34, Hide);
        combatTab = ButtonAt(window, "CombatTab", "전투", 617, -94, 120, 34, () => Show(false));
        lifeTabButton = ButtonAt(window, "LifeTab", "생활", 748, -94, 120, 34, () => Show(true));
        page = Box(window, "StatProgressionPage", 20, -170, 860, 448, new Color(0.96f, 0.89f, 0.75f));
        TavernUiTheme.SkinLedgerPaper(page.GetComponent<Image>());
        summary = Label(page.transform, "Points", 18, -9, 822, 32, 20);
        Label(page.transform, "InvestmentNote", 18, -44, 308, 30, 14).text = "최대 50점 · 후반으로 갈수록 증가량 상승";
        for (int i = 0; i < rows.Length; i++)
        {
            InvestableStat stat = (InvestableStat)i;
            rows[i] = Box(page.transform, "StatRow" + i, 16, -79, 306, 73, new Color(0.87f, 0.77f, 0.60f));
            var inspect = ButtonAt(rows[i].transform, "Inspect", "", 0, 0, 238, 73, () => Select(stat));
            inspect.GetComponent<Image>().color = Color.clear;
            rowLabels[i] = Label(rows[i].transform, "Details", 12, -4, 216, 65, 15);
            investButtons[i] = ButtonAt(rows[i].transform, "Invest", "+1", 246, -18, 49, 36,
                () => { selected = stat; progression.TryInvest(stat); Refresh(); });
        }
        detail = Label(page.transform, "RuntimeDetails", 18, -389, 308, 52, 13);
        skillTitle = Label(page.transform, "SkillTitle", 344, -46, 496, 30, 18);
        GameObject viewport = Box(page.transform, "SkillsViewport", 342, -85, 502, 344, new Color(0.93f, 0.84f, 0.69f));
        viewport.AddComponent<RectMask2D>();
        skillScroll = viewport.AddComponent<ScrollRect>();
        var content = new GameObject("SkillsContent", typeof(RectTransform));
        content.transform.SetParent(viewport.transform, false);
        Place((RectTransform)content.transform, 0, theme != null ? -10 : 0, 502, 490);
        skillScroll.viewport = (RectTransform)viewport.transform;
        skillScroll.content = (RectTransform)content.transform;
        skillScroll.horizontal = false;
        skillScroll.movementType = ScrollRect.MovementType.Clamped;
        skillScroll.scrollSensitivity = 32;
        gatheringInfo = Label(content.transform, "GatheringInfo", 18, -14, 466, 310, 18);
        for (int tier = 0; tier < 5; tier++)
        {
            tierLabels[tier] = Label(content.transform, "Tier" + tier, 10, -tier * 98, 480, 24, 14);
            for (int option = 0; option < 2; option++)
            {
                int t = tier, o = option;
                skillButtons[t, o] = ButtonAt(content.transform, "Skill" + t + "_" + o, "", 10 + o * 244,
                    -tier * 98 - 25, 234, 66, () => { progression.TryChooseSkill(selected, t, o); Refresh(); });
                skillLabels[t, o] = Label(skillButtons[t, o].transform, "Description", 8, -5, 218, 56, 13);
                skillLabels[t, o].color = theme != null ? PixelWindowTheme.Ink : Color.white;
            }
        }
        Hide();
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
        var label = (RectTransform)rect.Find("Label");
        Place(label, 0, 0, 160, 34);
        label.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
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
        selected = life ? InvestableStat.Cooking : InvestableStat.Defence;
        if (journalOverview != null) journalOverview.SetActive(false);
        page.SetActive(true);
        StyleTabs(life ? lifeTabButton : combatTab);
        Select(selected);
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
        skillScroll.verticalNormalizedPosition = 1;
        Refresh();
    }

    public void Refresh()
    {
        if (!page.activeSelf) return;
        bool gathering = selected == InvestableStat.Gathering;
        summary.text = $"{(lifeTab ? "생활" : "전투")} 스탯   |   사용 가능한 포인트 {progression.AvailablePoints}   |   " +
            (gathering ? "채집 효율에 포인트 투자" : "10점마다 스킬 하나 선택");
        gatheringInfo.gameObject.SetActive(gathering);
        skillScroll.vertical = !gathering;
        skillScroll.content.sizeDelta = new Vector2(502, gathering ? 344 : 490);
        if (gathering)
        {
            var effect = progression.Gathering;
            gatheringInfo.text = $"채집 속도 +{(effect.SpeedMultiplier - 1f) * 100f:0.##}%\n" +
                $"추가 수확량 +{effect.YieldBonus * 100f:0.##}%\n\n" +
                $"기본 2초 채집 → {effect.GetDuration(2f):0.00}초\n\n" +
                "수확량 보너스는 기본 수량에 비례해\n추가 아이템을 얻을 확률로 적용됩니다.\n\n" +
                "최대 50점: 속도 +50% / 수확량 +25%\n\n" +
                "자원 가까이에서 마우스 왼쪽 버튼을\n누르고 있으면 채집할 수 있습니다.";
        }
        int position = 0;
        for (int i = 0; i < rows.Length; i++)
        {
            InvestableStat stat = (InvestableStat)i;
            bool visible = (i >= (int)InvestableStat.Cooking) == lifeTab;
            rows[i].SetActive(visible);
            if (!visible) continue;
            Place((RectTransform)rows[i].transform, 16, -79 - position++ * 76, 306, 73);
            rows[i].GetComponent<Image>().color = stat == selected
                ? new Color(0.78f, 0.76f, 0.53f) : new Color(0.87f, 0.77f, 0.60f);
            if (theme != null) rows[i].GetComponent<Image>().color = stat == selected
                ? new Color(1f, 0.88f, 0.60f) : Color.white;
            int points = progression.GetInvested(stat);
            float bonus = PlayerProgression.GetBonus(stat, points);
            float next = PlayerProgression.GetBonus(stat, points + 1) - bonus;
            string unit = stat == InvestableStat.Defence || stat == InvestableStat.Cooking || stat == InvestableStat.Management ? "%p" : "";
            rowLabels[i].text = $"{names[i]}   {points}/50\n누적 +{bonus:0.##}{unit}" +
                (points < 50 ? $" · 다음 +{next:0.##}{unit}" : " · 투자 완료");
            if (stat == InvestableStat.Gathering)
                rowLabels[i].text = $"채집   {points}/50\n속도 +{bonus:0.##}% · 수확 +{bonus * 0.5f:0.##}%";
            investButtons[i].interactable = progression.CanInvest(stat);
        }
        detail.text = gathering
            ? $"채집 속도와 수확량이 함께 증가합니다.\n2초 채집 기준 현재 {progression.Gathering.GetDuration(2f):0.00}초"
            : lifeTab
            ? selected == InvestableStat.Management
                ? $"확장 적립 {progression.Skills.ExpansionCredit}원 / 강화 적립 {progression.Skills.UpgradeCredit}원\n미회수 확장 투자 {progression.Skills.ExpansionInvestment}원"
                : progression.Skills.CookingStatus + "\n스킬은 등급 판정에 적용 · 타이밍 요금은 유지"
            : $"현재 보호막 {progression.Skills.Shield:0.#}\n스킬 선택은 이번 Play 동안 변경 불가";
        var definitions = PlayerSkillCatalog.GetDefinitions(selected);
        bool hasSkills = definitions.Length > 0;
        skillTitle.text = gathering ? "채집 숙련 효과" : hasSkills ? $"{names[(int)selected]} 스킬   ·   아래로 스크롤해서 50점까지 확인" : "근접·투척 스킬은 팀원과 논의 후 추가 예정";
        for (int tier = 0; tier < 5; tier++)
        {
            tierLabels[tier].gameObject.SetActive(hasSkills);
            int choice = progression.GetSkillChoice(selected, tier);
            int threshold = (tier + 1) * PlayerProgression.SkillMilestone;
            tierLabels[tier].text = $"{threshold}점  ·  " + (choice >= 0 ? "선택 완료" :
                progression.CanChooseSkill(selected, tier) ? "두 스킬 중 하나를 선택하세요" : "포인트를 투자하면 해금");
            for (int option = 0; option < 2; option++)
            {
                Button button = skillButtons[tier, option];
                button.gameObject.SetActive(hasSkills);
                if (!hasSkills) continue;
                var skill = definitions[tier * 2 + option];
                skillLabels[tier, option].text = (choice == option ? "[획득] " : "") + skill.Description;
                button.interactable = progression.CanChooseSkill(selected, tier);
                button.GetComponent<Image>().color = choice == option ? new Color(0.17f, 0.43f, 0.29f) :
                    choice >= 0 ? new Color(0.37f, 0.35f, 0.31f) : new Color(0.23f, 0.40f, 0.46f);
                if (theme != null) button.GetComponent<Image>().color = choice == option
                    ? new Color(0.64f, 0.89f, 0.63f) : choice >= 0 ? new Color(0.72f, 0.69f, 0.63f) : Color.white;
            }
        }
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static GameObject Box(Transform parent, string name, float x, float y, float width, float height, Color color)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        obj.transform.SetParent(parent, false);
        Place((RectTransform)obj.transform, x, y, width, height);
        obj.GetComponent<Image>().color = color;
        var theme = parent.GetComponentInParent<PixelWindowTheme>(true);
        if (theme != null) theme.Skin(obj.GetComponent<Image>());
        return obj;
    }

    private Text Label(Transform parent, string name, float x, float y, float width, float height, int size)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        obj.transform.SetParent(parent, false);
        Place((RectTransform)obj.transform, x, y, width, height);
        Text label = obj.GetComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = new Color(0.12f, 0.075f, 0.04f);
        label.raycastTarget = false;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        return label;
    }

    private Button ButtonAt(Transform parent, string name, string caption, float x, float y, float width, float height,
        UnityEngine.Events.UnityAction action)
    {
        var obj = Box(parent, name, x, y, width, height, new Color(0.22f, 0.48f, 0.38f));
        var button = obj.AddComponent<Button>();
        button.targetGraphic = obj.GetComponent<Image>();
        button.onClick.AddListener(action);
        if (!string.IsNullOrEmpty(caption))
        {
            Text label = Label(obj.transform, "Label", 0, 0, width, height, 16);
            label.text = caption;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = Color.white;
        }
        if (theme != null && name != "Inspect") theme.SkinButton(button);
        return button;
    }
}

