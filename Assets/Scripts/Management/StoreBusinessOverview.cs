using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class StoreBusinessOverview
{
    private readonly RectTransform overview, ranks;
    private readonly Text currentRank, rating, ratingEffect, totals, nextRank, nextAction;
    private readonly Button growthToggle;
    private enum GoalPage { Rank, Intro, Early }
    private GoalPage? goalPage, suggestedPage;
    private readonly Image rankBadge;
    private readonly RankGoalView[] nextGoals = new RankGoalView[6];
    private readonly List<(Text Title, Text Conditions, Text Rewards, Button Track)> rankRows =
        new List<(Text, Text, Text, Button)>();

    internal StoreBusinessOverview(RectTransform window, Vector2 size, Font font)
    {
        float width = size.x - 72;
        overview = StoreEditorControls.Rect(window, "BusinessOverview", 36, 141, width, 508);
        ranks = StoreEditorControls.Rect(window, "BusinessRanks", 36, 141, width, 508);

        float half = (width - 14) * 0.5f;
        var ratingCard = Card(overview, "RatingCard", "가게 평점", font, 0, 0, half, 226);
        StoreRankArt.Icon(ratingCard, "RatingIcon", StoreRankArt.Load("RankRating"), 16, 52, 42);
        rating = Label(ratingCard, "CurrentRating", "", font, 66, 50, half - 82, 44, 31);
        ratingEffect = Label(ratingCard, "RatingEffect", "", font, 16, 100, half - 32, 111, 18);
        ratingEffect.resizeTextForBestFit = true;
        ratingEffect.resizeTextMinSize = 14;
        ratingEffect.resizeTextMaxSize = 18;
        ratingEffect.alignment = TextAnchor.UpperLeft;

        var rankCard = Card(overview, "RankCard", "가게 랭크", font, half + 14, 0, half, 226);
        rankBadge = StoreRankArt.Icon(rankCard, "RankBadge", null, 16, 45, 54);
        currentRank = Label(rankCard, "CurrentRank", "", font, 78, 50, half - 92, 44, 31);
        totals = Label(rankCard, "CareerTotals", "", font, 16, 98, half - 32, 105, 19);
        totals.alignment = TextAnchor.UpperLeft;

        var next = Card(overview, "PromotionCard", "성장 목표", font, 0, 242, width, 266);
        growthToggle = StoreEditorControls.Button(next, "ToggleGrowth", "", font, width - 189, 9, 176, 32, () =>
        {
            goalPage = goalPage switch
            {
                GoalPage.Rank => GoalPage.Intro,
                GoalPage.Intro => GoalPage.Early,
                _ => GoalPage.Rank
            };
            Show(0);
        });
        nextRank = Label(next, "NextRank", "", font, 16, 47, width - 32, 36, 22);
        nextRank.fontStyle = FontStyle.Bold;
        float goalWidth = (width - 42) * 0.5f;
        for (int i = 0; i < nextGoals.Length; i++)
            nextGoals[i] = new RankGoalView(next, font, 16 + (i % 2) * (goalWidth + 10),
                85 + (i / 2) * 44, goalWidth);
        nextAction = Label(next, "NextAction", "", font, 16, 218, width - 32, 39, 17);
        nextAction.alignment = TextAnchor.UpperLeft;
        nextAction.resizeTextForBestFit = true;
        nextAction.resizeTextMinSize = 13;
        nextAction.resizeTextMaxSize = 17;
    }

    internal void Show(int view)
    {
        overview.gameObject.SetActive(view == 0);
        ranks.gameObject.SetActive(view == 1);
        if (view == 2) return;

        var manager = DailyReportManager.Instance;
        var ratingManager = StoreRatingManager.Instance;
        float score = ratingManager?.CurrentRating ?? 5f;
        float applied = manager?.PreviousServiceRating ?? 5f;
        if (view == 0)
        {
            rating.text = $"{score:0.0} / 10";
            int samples = ratingManager?.RatedDishCount ?? 0;
            string nextService = samples < StoreTraffic.MinimumRatingSamples
                ? $"평가 {StoreTraffic.MinimumRatingSamples}건부터 평점에 따라 방문 간격이 바뀝니다."
                : $"다음 영업 예상 · {DescribeInterval(score)}";
            string tip = applied >= StoreTraffic.ReputationTipThreshold
                ? $"현재 팁 · 대기 시간 절반 전 서빙 시 기본가 +{StoreTraffic.ReputationTipRate:P0}"
                : $"팁 조건 · 적용 평점 {StoreTraffic.ReputationTipThreshold:0} 이상, 대기 시간 절반 전 서빙";
            ratingEffect.text = $"최근 평가 {samples}건\n" +
                $"{DescribeInterval(applied)}\n{nextService}\n{tip}";
            currentRank.text = manager?.RankTitle(manager.RankIndex) ?? "새내기 식당";
            rankBadge.sprite = StoreRankArt.Badge(manager?.RankIndex ?? 0);
            totals.text = $"누적 판매 {manager?.LifetimeSales ?? 0:N0}접시\n" +
                $"판매한 요리 {manager?.SoldDishVarieties ?? 0:N0}종\n" +
                $"정산을 마친 영업일 {manager?.CompletedServiceDays ?? 0:N0}일";
            var catalog = manager?.RankCatalog;
            int next = (manager?.RankIndex ?? 0) + 1;
            var target = catalog != null && next < catalog.Ranks.Count ? catalog.Ranks[next] : null;
            var book = RecipeBookManager.Instance;
            CookingRecipe skewer = null;
            bool available = GameplayTestSettings.UsesRestaurantProgression && manager != null &&
                manager.CompletedServiceDays > 0 && GameSaveManager.Instance != null && book?.Database != null &&
                book.Database.TryGetRecipe("monster_carapace_skewer", out skewer) && skewer != null;
            growthToggle.gameObject.SetActive(available);
            if (!available) suggestedPage = goalPage = null;
            if (available)
            {
                var suggested = manager.RankIndex == 0 && !manager.HasSoldDish(skewer.ResultItem)
                    ? GoalPage.Intro : manager.RankIndex <= 1 ? GoalPage.Early : GoalPage.Rank;
                if (suggested != suggestedPage) suggestedPage = goalPage = suggested;
                var page = goalPage ?? suggested;
                growthToggle.GetComponentInChildren<Text>(true).text = page switch
                {
                    GoalPage.Intro => "초반 목표 보기",
                    GoalPage.Early => "승급 조건 보기",
                    _ => "입문 목표 보기"
                };
                if (page == GoalPage.Early)
                {
                    ShowEarlyGrowth(manager, book);
                    return;
                }
                if (page == GoalPage.Intro)
                {
                    ShowGrowth(manager, book, skewer);
                    return;
                }
            }
            nextRank.text = target?.title ?? (catalog == null ? "등록된 랭크 정보가 없습니다." : "최고 랭크에 도달했습니다.");
            if (target != null && target.bossDishVarieties > 0)
                nextRank.text += $"   ·   심층 보스 요리 판매 {manager.BossDishVarieties}/{target.bossDishVarieties}종";
            var goals = target != null ? Goals(target, manager, score) : new List<RankGoal>();
            for (int i = 0; i < nextGoals.Length; i++) nextGoals[i].Show(i < goals.Count ? (RankGoal?)goals[i] : null);
            nextAction.text = target == null ? string.Empty : StoreRankGuidance.NextAction(manager, target, score);
            return;
        }

        RefreshRanks(manager, score);
    }

    private void ShowGrowth(DailyReportManager manager, RecipeBookManager book, CookingRecipe recipe)
    {
        var journal = GameSaveManager.Instance.Discoveries;
        bool chest = journal.HasFoundItem(4001);
        bool sold = manager.HasSoldDish(recipe.ResultItem);
        nextRank.text = "선택 목표 · 첫 장비에서 마수살 꼬치까지";
        void Step(int i, string label, string icon, bool done) =>
            nextGoals[i].Show(new RankGoal(label, icon, done ? 1 : 0, 1, "0", ""));
        Step(0, "견습 사냥꾼 흉갑 획득", "RankDays", chest);
        Step(1, "흉갑 착용", "RankRating", journal.WoreHunterChest);
        Step(2, "방패좀비 처치", "RushService", journal.DefeatedShield);
        Step(3, "단단한 마수살 획득", "MonsterCuisine", journal.HasFoundItem(3004));
        Step(4, "마수살 꼬치 연구", "RankVariety", book.IsUnlocked(recipe));
        Step(5, "마수살 꼬치 판매", "RankSales", sold);
        nextAction.text = StoreRankGuidance.IntroHint(manager) ?? "입문 목표 달성! 초반 목표에서 첫 보스와 증축을 확인하세요.";
    }

    private void ShowEarlyGrowth(DailyReportManager manager, RecipeBookManager book)
    {
        var journal = GameSaveManager.Instance.Discoveries;
        var store = StoreExpansionManager.Instance;
        book.Database.TryGetRecipe("monster_crimson_loin_steak", out var steak);
        book.Database.TryGetRecipe("monster_crimson_loin_roast", out var roast);
        string bonus = journal.CrimsonSalesRemaining > 0
            ? $"  ·  심홍 요리 +15% {journal.CrimsonSalesRemaining}접시 남음" : "";
        nextRank.text = "선택 목표 · 첫 보스와 식당 확장" + bonus;
        void Step(int i, string label, string icon, bool done) =>
            nextGoals[i].Show(new RankGoal(label, icon, done ? 1 : 0, 1, "0", ""));
        Step(0, "사냥꾼 장비 1개 획득", "RankRating", StoreRankGuidance.HasHunterGear(journal));
        Step(1, "칼 든 좀비 처치", "RushService", journal.FirstBossCleared);
        Step(2, steak != null && book.IsUnlocked(steak) ? "심홍 스테이크 판매" : "심홍 등심 연구 후 스테이크 판매",
            "MonsterCuisine", manager.HasSoldDish(steak?.ResultItem));
        Step(3, "동네 맛집 승급", "RankSales", manager.RankIndex >= 1);
        Step(4, "첫 홀 증축", "RankDays", store != null && store.CurrentStage >= 2);
        Step(5, store?.IsCookingToolPurchased(2) == true ? "심홍 통구이 판매" : "오븐 구매 후 심홍 통구이 판매",
            "RankVariety", manager.HasSoldDish(roast?.ResultItem));
        nextAction.text = StoreRankGuidance.EarlyHint(manager, book);
    }

    private void RefreshRanks(DailyReportManager manager, float score)
    {
        var catalog = manager?.RankCatalog;
        int count = catalog?.Ranks.Count ?? 0;
        for (int i = 0; i < count; i++)
        {
            var rank = catalog.Ranks[i];
            var row = rankRows[i];
            string state = i == manager.RankIndex ? "현재" : i < manager.RankIndex ? "달성" : "잠김";
            row.Title.text = $"{i + 1}단계  {rank.title}   ·   {state}";
            var goals = Goals(rank, manager, score);
            row.Conditions.text = goals.Count == 0 ? "기본 랭크" :
                string.Join("  ·  ", goals.ConvertAll(goal => $"{goal.Caption} {goal.Value}"));
            row.Title.color = i == manager.RankIndex ? new Color32(111, 65, 26, 255) : TavernUiTheme.Ink;
            var recipe = System.Array.Find(rank.recipes, r => r != null);
            var book = RecipeBookManager.Instance;
            bool canTrack = i <= manager.RankIndex && book != null && recipe != null &&
                (book.IsUnlocked(recipe) || book.RankSpecimen(recipe) != null);
            row.Track.gameObject.SetActive(canTrack);
            if (canTrack) row.Track.GetComponentInChildren<Text>(true).text =
                book.TrackedRecipe == recipe ? "추적 해제" : book.IsUnlocked(recipe) ? "요리 추적" : "연구 추적";
            if (rank.bossDishVarieties > 0)
                row.Conditions.text += $"  ·  보스 요리 {manager.BossDishVarieties}/{rank.bossDishVarieties}종";
            row.Rewards.text = DescribeRewards(rank);
        }
    }

    internal void BuildRanks(Font font)
    {
        int count = DailyReportManager.Instance?.RankCatalog?.Ranks.Count ?? 0;
        if (count == rankRows.Count && count > 0) return;
        if (rankRows.Count > 0 || ranks.childCount > 0) return;
        float width = ranks.sizeDelta.x;
        if (count == 0)
        {
            Label(ranks, "NoRanks", "등록된 랭크 정보가 없습니다.", font, 0, 6, width, 44, 20);
            return;
        }

        var scrollRect = StoreEditorControls.Rect(ranks, "RankList", 0, 0, width, 508);
        StoreEditorControls.ScrollList(scrollRect, out var content);
        for (int i = 0; i < count; i++)
        {
            var row = StoreEditorControls.Rect(content, "Rank" + i, 0, 0, width - 6, 110);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 110;
            TavernUiTheme.SkinSolidInset(row.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);
            StoreRankArt.Icon(row, "RankBadge", StoreRankArt.Badge(i), 11, 17, 68);
            var title = Label(row, "Name", "", font, 89, 7, width - 112, 29, 22);
            title.fontStyle = FontStyle.Bold;
            var conditions = Label(row, "Conditions", "", font, 89, 35, width - 112, 32, 17);
            conditions.resizeTextForBestFit = true;
            conditions.resizeTextMinSize = 12;
            conditions.resizeTextMaxSize = 17;
            var rewards = Label(row, "Rewards", "", font, 89, 69, width - 112, 33, 16);
            rewards.resizeTextForBestFit = true;
            rewards.resizeTextMinSize = 12;
            rewards.resizeTextMaxSize = 16;
            var recipe = System.Array.Find(DailyReportManager.Instance.RankCatalog.Ranks[i].recipes, r => r != null);
            var track = StoreEditorControls.Button(row, "MenuTrack", "", font, width - 191, 5, 168, 32, () =>
            {
                RecipeBookManager.Instance?.ToggleTrackedRecipe(recipe);
                Show(1);
            });
            rankRows.Add((title, conditions, rewards, track));
        }
    }

    private static string DescribeInterval(float score)
    {
        if (FirstDayTutorial.FirstService) return "첫 영업 · 첫 결제 후 12~18초 간격";
        string Range(int hour)
        {
            var range = StoreTraffic.VisitRange(hour, score);
            return $"{range.x:0.#}~{range.y:0.#}초";
        }
        return $"평시 {Range(9)} · 혼잡 {Range(12)}";
    }

    private readonly struct RankGoal
    {
        internal readonly string Caption, Value, Icon;
        internal readonly float Progress;

        internal RankGoal(string caption, string icon, float actual, float target, string format, string unit)
        {
            Caption = caption;
            Icon = icon;
            Value = $"{actual.ToString(format)}/{target.ToString(format)}{unit}";
            Progress = Mathf.Clamp01(actual / target);
        }
    }

    private static List<RankGoal> Goals(StoreRankCatalog.Rank rank, DailyReportManager manager, float score)
    {
        var goals = new List<RankGoal>();
        void Add(string label, string icon, float actual, float target, string unit, string format = "0")
        {
            if (target > 0f) goals.Add(new RankGoal(label, icon, actual, target, format, unit));
        }
        Add("누적 판매", "RankSales", manager.LifetimeSales, rank.sales, "접시", "N0");
        Add("판매한 요리", "RankVariety", manager.SoldDishVarieties, rank.varieties, "종");
        Add("정산한 영업일", "RankDays", manager.CompletedServiceDays, rank.days, "일");
        Add("현재 평점", "RankRating", score, rank.rating, "", "0.0");
        Add("점심 또는 저녁 · 인내심 절반 전 서빙", "RushService", manager.BestRush, rank.rushServes, "건");
        Add("상급 이상 몬스터 요리", "MonsterCuisine", manager.HighMonsterVarieties, rank.highMonsterVarieties, "종");
        return goals;
    }

    private sealed class RankGoalView
    {
        private readonly RectTransform root, fill;
        private readonly Image icon, appearance;
        private readonly Text caption, value;

        internal RankGoalView(RectTransform parent, Font font, float x, float y, float width)
        {
            root = StoreEditorControls.Rect(parent, "RankGoal", x, y, width, 39);
            icon = StoreRankArt.Icon(root, "Icon", null, 4, 3, 30);
            caption = Label(root, "Caption", "", font, 42, 0, width - 145, 25, 17);
            value = Label(root, "ProgressText", "", font, width - 103, 0, 95, 25, 16);
            value.alignment = TextAnchor.MiddleRight;
            var track = StoreEditorControls.Rect(root, "Track", 42, 26, width - 50, 7);
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = new Color32(130, 94, 62, 135);
            trackImage.raycastTarget = false;
            fill = StoreEditorControls.Rect(track, "Fill", 0, 0, 0, 0);
            fill.anchorMin = Vector2.zero;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            appearance = fill.gameObject.AddComponent<Image>();
            appearance.raycastTarget = false;
        }

        internal void Show(RankGoal? goal)
        {
            root.gameObject.SetActive(goal.HasValue);
            if (!goal.HasValue) return;
            var item = goal.Value;
            icon.sprite = StoreRankArt.Load(item.Icon);
            icon.enabled = icon.sprite != null;
            caption.text = item.Caption;
            value.text = item.Value;
            fill.anchorMax = new Vector2(item.Progress, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            appearance.color = item.Progress >= 1f ? new Color32(100, 135, 65, 255) : new Color32(183, 120, 57, 255);
        }
    }

    internal static string DescribeRewards(StoreRankCatalog.Rank rank)
    {
        var rewards = new List<string>();
        var store = StoreExpansionManager.Instance;
        foreach (int index in rank.toolIndices)
        {
            var tool = store?.GetCookingTool(index);
            if (tool != null) rewards.Add($"{tool.DisplayName} 구매 해금 (증축 {tool.RequiredStage}단계 필요)");
        }
        foreach (var recipe in rank.recipes)
        {
            if (recipe == null) continue;
            var manager = DailyReportManager.Instance;
            var book = RecipeBookManager.Instance;
            string label = $"대표 메뉴 {recipe.DisplayName}";
            if (manager?.EarnedMenu(recipe) == true)
            {
                int left = manager.RemainingRankSales(recipe.ResultItem);
                var item = book?.RankSpecimen(recipe);
                if (left > 0) label += $" +20% ({left}접시 남음)";
                else if (item != null) label += $" · {item.itemName} 연구";
            }
            else label += book?.IsUnlocked(recipe) == true ? " · 승급 후 3접시 +20%" : " · 연구 추적";
            rewards.Add(label);
        }
        if (GameplayTestSettings.UsesRestaurantProgression)
        {
            int researchCount = 0;
            var manager = DailyReportManager.Instance;
            var book = RecipeBookManager.Instance;
            if (manager?.RankCatalog != null && book?.Database != null)
                foreach (var dish in book.Database.Recipes)
                {
                    int index = RecipeBookManager.KitchenRank(dish);
                    if (index > 0 && index < manager.RankCatalog.Ranks.Count &&
                        manager.RankCatalog.Ranks[index] == rank) researchCount++;
                }
            if (researchCount > 0) rewards.Add($"연구 요리 {researchCount}종 개방");
        }
        if (rank.staffLimit > 0) rewards.Add($"홀 직원 최대 {rank.staffLimit}명");
        if (rank.staffServing) rewards.Add("전달대 서빙");
        return rewards.Count > 0 ? string.Join("   ·   ", rewards) : "기본 설비 이용";
    }

    private static RectTransform Card(RectTransform parent, string name, string title, Font font,
        float x, float y, float width, float height)
    {
        var card = StoreEditorControls.Rect(parent, name, x, y, width, height);
        TavernUiTheme.SkinSolidInset(card.gameObject.AddComponent<Image>(), TavernUiTheme.SlotPaper);
        var header = StoreEditorControls.Rect(card, "Header", 7, 7, width - 14, 36);
        TavernUiTheme.SkinDark(header.gameObject.AddComponent<Image>());
        StoreEditorControls.Label(header, "Title", title, font, 12, 0, width - 38, 36, 19, TavernUiTheme.Cream);
        return card;
    }

    private static Text Label(RectTransform parent, string name, string text, Font font,
        float x, float y, float width, float height, int size) =>
        StoreEditorControls.Label(parent, name, text, font, x, y, width, height, size, TavernUiTheme.Ink);
}
