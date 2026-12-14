using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

internal sealed class RecipeMaterialTracker
{
    private const string UnknownSource = "확인된 획득처 없음";
    private const int HudRows = 3;
    private static readonly Color Cream = TavernUiTheme.Cream;
    private static readonly Color Ink = TavernUiTheme.Ink;

    private sealed class Requirement
    {
        internal Item Item;
        internal int Needed;
        internal int Owned = -1;
        internal int Prepared;
        internal bool Primary;
        internal List<Item> Alternatives;
        internal string Locations, ShortLocation;
    }

    private readonly RecipeBookManager book;
    private readonly RecipeIngredientSources sources;
    private readonly Canvas canvas;
    private readonly Text detail;
    private readonly RectTransform controls;
    private readonly Text buttonLabel;
    private readonly List<Requirement> detailRequirements = new List<Requirement>();
    private readonly List<Requirement> hudRequirements = new List<Requirement>();
    private readonly StringBuilder text = new StringBuilder();
    private InventoryManager inventory;
    private GameObject player;
    private PlayerFoodHolder holder;
    private CookingRecipe detailRecipe, hudRecipe;
    private int detailRunning, detailReady, hudRunning, hudReady;
    private RectTransform hud;
    private Image hudIcon;
    private Text hudCaption, hudTitle, hudBody;
    private Item researchItem;
    private int observations;
    private bool hudTrial;

    internal RecipeMaterialTracker(RecipeBookManager book, RecipeIngredientSources sources, Text detail, Canvas canvas)
    {
        this.book = book;
        this.sources = sources;
        this.canvas = canvas;
        this.detail = detail;
        controls = Rect(detail.transform.parent, "RecipeTrackingControls");
        controls.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
        controls.SetSiblingIndex(detail.transform.GetSiblingIndex());
        var hint = Label(controls, "Heading", 19, Ink);
        Place(hint.rectTransform, 0, 0, 365, 42);
        hint.text = "조리에 쓸 수 있는 재료";
        hint.fontStyle = FontStyle.Bold;
        hint.alignment = TextAnchor.MiddleLeft;

        var buttonRect = Rect(controls, "TrackRecipeButton");
        buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = new Vector2(1, .5f);
        buttonRect.anchoredPosition = Vector2.zero;
        buttonRect.sizeDelta = new Vector2(192, 42);
        var background = buttonRect.gameObject.AddComponent<Image>();
        background.color = TavernUiTheme.SlotPaper;
        var button = buttonRect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        buttonLabel = Label(buttonRect, "Label", 18, Ink);
        buttonLabel.rectTransform.anchorMin = Vector2.zero;
        buttonLabel.rectTransform.anchorMax = Vector2.one;
        buttonLabel.rectTransform.offsetMin = Vector2.zero;
        buttonLabel.rectTransform.offsetMax = Vector2.zero;
        buttonLabel.alignment = TextAnchor.MiddleCenter;
        TavernUiTheme.SkinButton(button);
        button.onClick.AddListener(Toggle);
        detail.supportRichText = true;
        controls.gameObject.SetActive(false);
    }

    internal void ShowDetails(CookingRecipe recipe)
    {
        bool changed = detailRecipe != recipe;
        detailRecipe = recipe;
        if (changed) BuildRequirements(recipe, detailRequirements);
        bool show = detailRequirements.Count != 0;
        controls.gameObject.SetActive(show);
        if (recipe == null) return;
        if (!show)
        {
            detail.text = "필요 재료 없음";
            return;
        }

        ResolveInventory();
        UpdateCounts(detailRequirements, detailRecipe, ref detailRunning, ref detailReady);
        RenderDetails();
    }

    private void Toggle()
    {
        if (detailRecipe == null || !book.IsUnlocked(detailRecipe)) return;
        book.ToggleTrackedRecipe(detailRecipe);
        RenderDetails();
        Refresh(true);
    }

    internal void Refresh(bool detailsVisible)
    {
        if (book == null) return;
        var tracked = book.TrackedRecipe;
        bool showHud = tracked != null && canvas != null && Time.timeScale > 0 &&
            !GameSaveManager.BlocksGameplayInput && !NpcDialogueUI.BlocksWorldInput && !StorageChestUI.BlocksWorldInput &&
            (DailyReportManager.Instance == null || !DailyReportManager.Instance.IsClosingOrShowing);
        if (!showHud && hud != null) hud.gameObject.SetActive(false);

        if ((!detailsVisible || detailRecipe == null) && !showHud) return;
        ResolveInventory();
        if (detailsVisible && detailRecipe != null && UpdateCounts(detailRequirements, detailRecipe, ref detailRunning, ref detailReady)) RenderDetails();

        if (!showHud) return;
        if (hud == null) BuildHud();
        bool trial = book.IsTrialRecipe(tracked);
        var specimen = book.RankSpecimen(tracked);
        int mask = book.ResearchObservations(specimen);
        bool changed = hudRecipe != tracked || hudTrial != trial || researchItem != specimen || observations != mask;
        if (changed)
        {
            hudRecipe = tracked;
            hudTrial = trial;
            researchItem = specimen;
            observations = mask;
            if (specimen != null)
            {
                hudCaption.text = "승급 메뉴 연구";
                hudRequirements.Clear();
                AddRequirement(hudRequirements, specimen, 1);
            }
            else
            {
                hudCaption.text = trial ? "시험 조리 추적 중" : "재료 추적 중";
                BuildRequirements(tracked, hudRequirements);
            }
            hudTitle.text = tracked.DisplayName;
            hudIcon.sprite = tracked.Icon;
            hudIcon.enabled = tracked.Icon != null;
        }

        if (UpdateCounts(hudRequirements, hudRecipe, ref hudRunning, ref hudReady) || changed) RenderHud();
        hud.gameObject.SetActive(true);
    }

    internal void HideHud()
    {
        if (hud != null) hud.gameObject.SetActive(false);
    }

    internal void Dispose()
    {
        if (hud != null) Object.Destroy(hud.gameObject);
    }

    private void BuildRequirements(CookingRecipe recipe, List<Requirement> destination)
    {
        destination.Clear();
        if (recipe == null) return;
        var primary = CookingRecipeIngredients.PrimaryIngredient(recipe);
        if (primary != null)
        {
            var requirement = AddRequirement(destination, primary, 1);
            requirement.Primary = true;
            requirement.Alternatives = new List<Item>();
            foreach (var step in recipe.Steps)
            {
                var item = step?.InputItem;
                if (item != null && item != primary && !requirement.Alternatives.Contains(item) &&
                    CookingRecipeIngredients.CanCompleteFrom(recipe, item)) requirement.Alternatives.Add(item);
            }
        }
        foreach (var ingredient in CookingRecipeIngredients.ExtraIngredients(recipe, recipe.ResultItem))
            AddRequirement(destination, ingredient.Item, ingredient.Amount);
    }

    private Requirement AddRequirement(List<Requirement> destination, Item item, int amount)
    {
        var current = destination.Find(requirement => requirement.Item == item);
        if (current != null)
        {
            current.Needed += amount;
            return current;
        }

        var locations = sources != null ? sources.GetLocations(item) : null;
        int count = locations?.Count ?? 0;
        var requirement = new Requirement
        {
            Item = item,
            Needed = amount,
            Locations = count == 0 ? UnknownSource : string.Join("  /  ", locations),
            ShortLocation = count == 0 ? UnknownSource : count == 1 ? locations[0] : $"{locations[0]} 외 {count - 1}곳"
        };
        destination.Add(requirement);
        return requirement;
    }

    private void ResolveInventory()
    {
        if (inventory == null) inventory = Object.FindAnyObjectByType<InventoryManager>();
        var currentPlayer = Manager.Instance != null ? Manager.Instance.player : null;
        if (currentPlayer == player) return;
        player = currentPlayer;
        holder = player != null ? player.GetComponentInChildren<PlayerFoodHolder>() : null;
    }

    private bool UpdateCounts(List<Requirement> requirements, CookingRecipe recipe, ref int running, ref int ready)
    {
        int currentRunning = 0, currentReady = 0;
        var available = CookingRecipeIngredients.InventoryStock(inventory);
        foreach (var station in CookingRecipeIngredients.ActiveStations())
        {
            foreach (var ingredient in CookingRecipeIngredients.ExtraIngredients(station.PendingRecipe, station.PendingOutput))
                CookingRecipeIngredients.RemoveStock(available, ingredient.Item, ingredient.Amount);
            if (station.PendingOutput == null || station.PendingRecipe != recipe || station.PendingOutput != recipe.ResultItem) continue;
            if (station.HasCompletedOutput) currentReady++;
            else currentRunning++;
        }
        bool changed = running != currentRunning || ready != currentReady;
        running = currentRunning;
        ready = currentReady;
        foreach (var requirement in requirements)
        {
            int owned = CookingRecipeIngredients.Count(available, requirement.Item);
            int alternate = 0;
            if (requirement.Alternatives != null)
                foreach (var intermediate in requirement.Alternatives)
                    alternate += CookingRecipeIngredients.Count(available, intermediate);

            var held = holder?.HeldItem;
            if (requirement.Primary && held == requirement.Item) alternate++;
            else if (held != null && requirement.Alternatives?.Contains(held) == true) alternate++;

            // A hand-held or prepared ingredient can fill only the primary slot.
            int prepared = Mathf.Clamp(alternate, 0, 1);
            owned += prepared;
            if (requirement.Owned == owned && requirement.Prepared == prepared) continue;
            requirement.Owned = owned;
            requirement.Prepared = prepared;
            changed = true;
        }
        return changed;
    }

    private static string WorkSummary(int running, int ready) => ready > 0
        ? $"조리대에서 꺼낼 요리 {ready}접시" + (running > 0 ? $" · 조리 중 {running}접시" : "")
        : $"조리 중 {running}접시";

    private void RenderDetails()
    {
        var tracked = book.TrackedRecipe;
        buttonLabel.text = tracked == detailRecipe ? "추적 해제" : tracked != null ? "이 요리로 추적 변경" : "재료 추적";
        text.Clear();
        if (detailRunning + detailReady > 0)
            text.Append("<b>").Append(WorkSummary(detailRunning, detailReady)).AppendLine("</b>").AppendLine("다음 접시");
        foreach (var entry in detailRequirements)
        {
            if (text.Length > 0) text.AppendLine().AppendLine();
            text.Append("<b>").Append(entry.Item.itemName).Append("</b>    <color=")
                .Append(entry.Owned >= entry.Needed ? "#37572D" : "#852D27")
                .Append(">사용 가능 ").Append(entry.Owned).Append(" / 필요 ").Append(entry.Needed)
                .Append("</color>");
            if (entry.Prepared > 0) text.Append(" · 손에 든 재료 / 손질 재료 포함");
            text.Append("\n<size=17>").Append(entry.Locations).Append("</size>");
        }
        detail.text = text.ToString();
    }

    private void BuildHud()
    {
        hud = Rect(canvas.rootCanvas.transform, "RecipeTrackingHUD");
        hud.anchorMin = hud.anchorMax = hud.pivot = Vector2.one;
        hud.anchoredPosition = new Vector2(-16, -126);
        var frame = hud.gameObject.AddComponent<Image>();
        frame.raycastTarget = false;
        frame.color = new Color32(61, 39, 31, 245);
        TavernUiTheme.SkinDark(frame);

        var icon = Rect(hud, "DishIcon");
        Place(icon, 13, 13, 31, 31);
        hudIcon = icon.gameObject.AddComponent<Image>();
        hudIcon.preserveAspect = true;
        hudIcon.raycastTarget = false;

        hudCaption = Label(hud, "Caption", 14, TavernUiTheme.Gold);
        Place(hudCaption.rectTransform, 53, 7, 237, 20);
        hudCaption.alignment = TextAnchor.MiddleLeft;
        hudTitle = Label(hud, "DishName", 20, Cream);
        Place(hudTitle.rectTransform, 53, 24, 237, 27);
        hudTitle.resizeTextForBestFit = true;
        hudTitle.resizeTextMinSize = 14;
        hudTitle.resizeTextMaxSize = 20;
        hudTitle.alignment = TextAnchor.MiddleLeft;
        hudTitle.fontStyle = FontStyle.Bold;
        hudBody = Label(hud, "MissingMaterials", 16, Cream);
        hudBody.supportRichText = true;
    }

    private void RenderHud()
    {
        text.Clear();
        if (researchItem != null)
        {
            var entry = hudRequirements[0];
            text.Append(researchItem.itemName).Append(entry.Owned > 0 ? " · 보유 중" : " · 1개 필요")
                .AppendLine().Append(entry.ShortLocation).AppendLine()
                .Append("개인 방 연구대 · 다른 관찰 ").Append(observations == 0 ? 0 : 1).Append("/2");
        }
        else if (hudRunning + hudReady > 0) text.Append(WorkSummary(hudRunning, hudReady));
        else
        {
            int missing = 0;
            foreach (var entry in hudRequirements)
            {
                if (entry.Owned >= entry.Needed) continue;
                if (++missing > HudRows) continue;
                if (missing > 1) text.AppendLine().AppendLine();
                text.Append(entry.Item.itemName).Append("  <color=#FFD18B>").Append(entry.Owned)
                    .Append(" / ").Append(entry.Needed).Append("</color>\n<size=14>")
                    .Append(entry.ShortLocation).Append("</size>");
            }
            if (missing == 0) text.Append("<color=#C5DF9D>필요한 재료를 모두 모았어요.</color>");
            if (missing > HudRows) text.Append("\n외 ").Append(missing - HudRows).Append("종");
        }
        if (hudTrial)
        {
            string hint = RecipeResearch.TrialKitchenHint(hudRecipe);
            if (!string.IsNullOrEmpty(hint)) text.AppendLine().Append("<size=15>").Append(hint).Append("</size>");
        }
        Place(hudBody.rectTransform, 14, 55, 278, 160);
        hudBody.text = text.ToString();
        float height = Mathf.Ceil(hudBody.preferredHeight) + 4;
        hudBody.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        hud.sizeDelta = new Vector2(306, 67 + height);
    }

    private Text Label(Transform parent, string name, int size, Color color)
    {
        var label = Rect(parent, name).gameObject.AddComponent<Text>();
        label.font = detail.font;
        label.fontSize = size;
        label.color = color;
        label.alignment = TextAnchor.UpperLeft;
        label.raycastTarget = false;
        return label;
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
