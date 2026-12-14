using System;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class StoreRankRecap
{
    public int fromRank, toRank, lunch, dinner, monsterToday, bestRush, monsterTotal;
    public int nextRushTarget, nextMonsterTarget;

    internal static bool IsValid(StoreRankRecap recap) => recap == null ||
        (recap.fromRank >= 0 && recap.toRank >= recap.fromRank && recap.lunch >= 0 && recap.dinner >= 0 &&
        recap.monsterToday >= 0 && recap.bestRush >= 0 && recap.monsterTotal >= recap.monsterToday &&
        recap.nextRushTarget >= 0 && recap.nextMonsterTarget >= 0);
}

internal static class StoreRankArt
{
    private static readonly string[] Badges = { "RankNovice", "RankLocal", "RankPopular", "RankLandmark" };

    internal static Sprite Load(string name) => Resources.Load<Sprite>("StoreRank/" + name);

    internal static Sprite Badge(int index) => Load(Badges[Mathf.Clamp(index, 0, Badges.Length - 1)]);

    internal static Image Icon(RectTransform parent, string name, Sprite sprite, float x, float y, float size)
    {
        var image = StoreEditorControls.Rect(parent, name, x, y, size, size).gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }
}

internal sealed class StoreRankRecapView
{
    private readonly RectTransform root;
    private readonly Text title, progress, unlocks;
    private readonly Image icon;

    internal StoreRankRecapView(RectTransform parent, Font font, float width, float y)
    {
        root = StoreEditorControls.Rect(parent, "RankRecap", 40, y, width, 125);
        var paper = root.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(paper, TavernUiTheme.SlotPaper);
        paper.raycastTarget = false;
        icon = StoreRankArt.Icon(root, "Badge", null, 10, 10, 48);
        title = StoreEditorControls.Label(root, "RankTitle", "", font, 68, 7, width - 80, 30, 20, TavernUiTheme.Ink);
        title.fontStyle = FontStyle.Bold;
        progress = StoreEditorControls.Label(root, "RankProgress", "", font, 68, 34, width - 80, 46, 15, TavernUiTheme.Ink);
        unlocks = StoreEditorControls.Label(root, "RankUnlocks", "", font, 15, 83, width - 30, 34, 15, TavernUiTheme.Ink);
        unlocks.resizeTextForBestFit = true;
        unlocks.resizeTextMinSize = 11;
        unlocks.resizeTextMaxSize = 15;
    }

    internal void Show(StoreRankRecap recap)
    {
        root.gameObject.SetActive(recap != null);
        if (recap == null) return;
        var manager = DailyReportManager.Instance;
        bool promoted = recap.toRank > recap.fromRank;
        icon.sprite = StoreRankArt.Badge(recap.toRank);
        string rankName = manager?.RankTitle(recap.toRank) ?? "가게 랭크";
        title.text = promoted ? $"승급 · {rankName}" : $"승급 진행 · {rankName}";
        progress.text = $"오늘 빠른 서빙  점심 {recap.lunch}건 / 저녁 {recap.dinner}건\n" +
            $"오늘 새로 판매한 상급 이상 몬스터 요리  {recap.monsterToday}종";
        var lines = new System.Collections.Generic.List<string>();
        if (promoted && manager?.RankCatalog != null)
        {
            for (int i = recap.fromRank + 1; i <= recap.toRank && i < manager.RankCatalog.Ranks.Count; i++)
                lines.Add(StoreBusinessOverview.DescribeRewards(manager.RankCatalog.Ranks[i]));
        }
        else
        {
            var hint = StoreRankGuidance.ProgressHint(manager);
            if (hint != null) lines.Add(hint);
            if (recap.nextRushTarget > 0) lines.Add($"한 시간대 최고 기록 {recap.bestRush}/{recap.nextRushTarget}건");
            if (recap.nextMonsterTarget > 0) lines.Add($"상급 몬스터 요리 누적 {recap.monsterTotal}/{recap.nextMonsterTarget}종");
        }
        unlocks.text = lines.Count > 0 ? string.Join("\n", lines) :
            manager?.RankCatalog != null && recap.toRank >= manager.RankCatalog.Ranks.Count - 1
                ? "최고 랭크에 도달했습니다." : "가게 경영에서 다음 랭크의 조건을 확인할 수 있습니다.";
    }
}
