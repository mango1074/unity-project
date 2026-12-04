using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

internal sealed class StoreExpansionReview
{
    private static readonly Color ExistingFloor = new Color32(176, 126, 80, 255);
    private static readonly Color AddedFloor = new Color32(104, 151, 80, 255);
    private static readonly Color Entrance = new Color32(72, 116, 158, 255);
    private readonly RectTransform root;
    private readonly Font font;
    private RectTransform content;
    private readonly Text title;
    internal bool IsOpen => root.gameObject.activeSelf;

    internal StoreExpansionReview(Transform parent, Font font)
    {
        this.font = font;
        root = StoreEditorControls.Rect(parent, "StoreExpansionReview", 0, 0, 820, 690);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        TavernUiTheme.SkinDark(root.gameObject.AddComponent<Image>());
        var paper = StoreEditorControls.Rect(root, "Paper", 12, 62, 796, 616);
        TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
        title = StoreEditorControls.Label(root, "Title", "", font, 28, 10, 600, 48, 27, TavernUiTheme.Cream);
        StoreEditorControls.Button(root, "Back", "돌아가기", font, 688, 14, 108, 36, Close);
        Close();
    }

    internal void ShowBlueprint(StoreExpansionBlueprint blueprint)
    {
        if (blueprint == null) return;
        Open($"{blueprint.Stage}단계 증축 도면");
        StoreEditorControls.Label(content, "Capacity", $"테이블 상한  {blueprint.CurrentTables}개 → {blueprint.NextTables}개",
            font, 24, 10, 752, 33, 20, TavernUiTheme.Ink);
        string tools = blueprint.Tools.Count > 0 ? "새로 구매 가능  " + string.Join(" · ", blueprint.Tools) : "조리 도구 추가 해금 없음";
        StoreEditorControls.Label(content, "Tools", tools, font, 24, 49, 752, 35, 19, TavernUiTheme.Ink);
        if (blueprint.Stage == 2)
            StoreEditorControls.Label(content, "FirstExpansion", "첫 증축 · 두 번째 테이블을 바로 사용할 수 있습니다.",
                font, 24, 82, 752, 25, 17, TavernUiTheme.Ink);
        var diagram = StoreEditorControls.Rect(content, "BlueprintGrid", 24, 112, 752, 361);
        var background = diagram.gameObject.AddComponent<Image>();
        TavernUiTheme.SkinSolidInset(background, TavernUiTheme.PanelPaper);

        var bounds = blueprint.Bounds;
        float tileSize = Mathf.Min(25f, 700f / Mathf.Max(1, bounds.size.x), 323f / Mathf.Max(1, bounds.size.y));
        float startX = (752f - bounds.size.x * tileSize) * 0.5f;
        float startY = (361f - bounds.size.y * tileSize) * 0.5f;
        foreach (var cell in blueprint.NextFloor)
        {
            float x = startX + (cell.x - bounds.xMin) * tileSize;
            float y = startY + (bounds.yMax - 1 - cell.y) * tileSize;
            var image = StoreEditorControls.Rect(diagram, $"Cell_{cell.x}_{cell.y}", x, y, tileSize - 1, tileSize - 1)
                .gameObject.AddComponent<Image>();
            image.color = blueprint.Entrances.Contains(cell) ? Entrance :
                blueprint.CurrentFloor.Contains(cell) ? ExistingFloor : AddedFloor;
            image.raycastTarget = false;
        }
        Legend("기존 공간", ExistingFloor, 38);
        Legend("새 공간", AddedFloor, 234);
        Legend("출입구", Entrance, 421);
    }

    internal void ShowRecipes(IReadOnlyList<CookingRecipe> recipes, Action<CookingRecipe> track)
    {
        Open("납품 요리");
        var message = recipes.Count > 0
            ? "요리를 선택하면 레시피북이 열리고 필요한 재료를 추적합니다."
            : "지금 추적할 수 있는 납품 레시피가 없습니다. 먼저 조건에 맞는 레시피를 해금해 주세요.";
        StoreEditorControls.Label(content, "Guide", message, font, 25, 13, 752, 47, 18, TavernUiTheme.Ink);
        if (recipes.Count == 0) return;
        var view = StoreEditorControls.Rect(content, "Recipes", 26, 68, 744, 522);
        StoreEditorControls.ScrollList(view, out var list);
        foreach (var recipe in recipes)
        {
            var button = StoreEditorControls.ListButton(list, recipe.DisplayName, recipe.Icon, font, () => track(recipe));
            var label = button.GetComponentInChildren<Text>();
            label.rectTransform.sizeDelta = new Vector2(675, 44);
        }
    }

    private void Legend(string label, Color color, float x)
    {
        var swatch = StoreEditorControls.Rect(content, "LegendSwatch", x, 505, 18, 18).gameObject.AddComponent<Image>();
        swatch.color = color;
        swatch.raycastTarget = false;
        StoreEditorControls.Label(content, "Legend", label, font, x + 27, 491, 147, 46, 17, TavernUiTheme.Ink);
    }

    private void Open(string caption)
    {
        Close();
        title.text = caption;
        content = StoreEditorControls.Rect(root, "Content", 12, 65, 796, 610);
        root.SetAsLastSibling();
        root.gameObject.SetActive(true);
    }

    internal void Close()
    {
        if (content != null)
        {
            content.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(content.gameObject);
            content = null;
        }
        root.gameObject.SetActive(false);
    }
}
