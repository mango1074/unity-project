using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class RecipeResearchDesk : MonoBehaviour, IInteractable
{
    [SerializeField] private Sprite notebook;
    private readonly NpcServicePause pause = new NpcServicePause();
    private ResearchWindow window;
    private Item specimen;
    private InventoryManager inventory;
    private string feedback;

    public void Interact()
    {
        var manager = Manager.Instance;
        if (manager?.player == null || RecipeBookManager.Instance == null ||
            DailyReportManager.Instance?.IsClosingOrShowing == true ||
            Vector2.Distance(manager.player.transform.position, transform.position) > manager.interactDistance ||
            !pause.TryAcquire()) return;

        inventory = FindAnyObjectByType<InventoryManager>();
        window ??= new ResearchWindow(transform, notebook, SelectSpecimen, BeginTest, Approve, Close, ReturnToNotebook);
        var available = new List<Item>();
        var book = RecipeBookManager.Instance;
        foreach (var item in RecipeResearch.Specimens)
        {
            if (item == null || available.Contains(item)) continue;
            if (GameplayTestSettings.UsesRestaurantProgression)
            {
                bool hasRecipe = false;
                foreach (var related in book.ResearchRecipes(item)) { hasRecipe = true; break; }
                if (!hasRecipe) continue;
            }
            if (RecipeResearch.HasSpecimen(item, inventory)) available.Insert(0, item);
            else if (book.ResearchObservations(item) != 0 || GameSaveManager.Instance?.Discoveries.Knows(item) == true)
                available.Add(item);
        }
        if (!available.Contains(specimen)) specimen = available.Count != 0 ? available[0] : null;
        feedback = null;
        window.SetVisible(true);
        window.SetSpecimens(available);
        Refresh();
    }

    private void Update()
    {
        if (window?.IsOpen != true) return;
        pause.Maintain();
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
        {
            if (window.Experiment.IsOpen) ReturnToNotebook();
            else Close();
            return;
        }
        if (window.Experiment.IsOpen) window.Experiment.Tick(Mathf.Min(Time.unscaledDeltaTime, .1f));
        else window.TickHighlight(RecipeBookManager.Instance, specimen, inventory);
    }

    private void OnDisable() => Close();

    private void ReturnToNotebook()
    {
        window?.BackToNotebook();
        Refresh();
    }

    private void Close()
    {
        window?.SetVisible(false);
        pause.Release();
    }

    private void SelectSpecimen(Item sample)
    {
        specimen = sample;
        feedback = null;
        Refresh();
    }

    private void BeginTest(int index)
    {
        if (!RecipeResearch.HasSpecimen(specimen, inventory)) return;
        if (GameplayTestSettings.UsesRestaurantProgression && RecipeBookManager.Instance.IsMaterialResearched(specimen)) return;
        var studied = specimen;
        window.ShowExperiment(studied, RecipeResearch.Tests(studied)[index], () => RecordObservation(studied, index));
    }

    private void RecordObservation(Item studied, int index)
    {
        var book = RecipeBookManager.Instance;
        if (!book.RecordResearchObservation(studied, index, inventory))
        {
            feedback = "가방에 시료를 챙겨 다시 실험해 주세요.";
            window.BackToNotebook();
            Refresh();
            return;
        }

        feedback = "관찰 결과를 연구 노트에 기록했어요.";
        if (GameplayTestSettings.UsesRestaurantProgression && book.IsMaterialResearched(studied))
        {
            int count = 0, pending = 0;
            foreach (var dish in book.ResearchRecipes(studied))
            {
                if (book.IsUnlocked(dish)) count++;
                else if (RecipeBookManager.KitchenLock(dish) != null) pending++;
            }
            feedback = $"{studied.itemName} 연구 완료 · 요리 {count}종 해금" +
                (pending > 0 ? $" · {pending}종은 해당 랭크 달성 시 자동 해금" : "");
            window.BackToNotebook();
            Refresh();
            return;
        }
        int observed = book.ResearchObservations(studied);
        var tests = RecipeResearch.Tests(studied);
        int next = 0;
        while (next < tests.Length && (observed & (1 << next)) != 0) next++;
        bool hasNext = next < tests.Length;
        CookingRecipe trial = null;
        CookingRecipe revealed = null;
        foreach (var recipe in book.ResearchRecipes(studied))
        {
            if (book.IsUnlocked(recipe)) continue;
            int needed = RecipeResearch.RequiredTest(studied, recipe);
            bool firstDish = recipe.RecipeId == RecipeResearch.Grilled;
            if (needed == index && (revealed == null || firstDish)) revealed = recipe;
            if (!book.IsTrialRecipe(recipe) && RecipeResearchProgress.HasEvidence(observed, needed) &&
                (trial == null || firstDish)) trial = recipe;
        }

        string message = tests[index].Result;
        if (trial != null)
            message = trial.DisplayName + " · 시험 조리 가능\n" + FormatRequirements(trial, inventory, ActiveTools());
        else if (revealed != null)
            message += "\n" + RecipeResearch.CookingClue(studied, revealed);

        window.Experiment.ShowRecorded(message, hasNext ? tests[next].Name : null,
            hasNext ? () => BeginTest(next) : null, trial != null ? () => TrackAndCook(studied, trial) : null);
    }

    private void TrackAndCook(Item studied, CookingRecipe recipe)
    {
        if (RecipeBookManager.Instance.TryApproveTrial(studied, recipe, out feedback)) Close();
        else
        {
            window.BackToNotebook();
            Refresh();
        }
    }

    private void Approve(CookingRecipe recipe)
    {
        var book = RecipeBookManager.Instance;
        if (GameplayTestSettings.UsesRestaurantProgression && book.IsUnlocked(recipe))
        {
            book.ToggleTrackedRecipe(recipe);
            feedback = book.TrackedRecipe == recipe ? "필요 재료와 조리 도구를 추적합니다." : "추적을 해제했어요.";
            Refresh();
            return;
        }
        if (book.IsTrialRecipe(recipe))
        {
            book.ToggleTrackedRecipe(recipe);
            feedback = book.TrackedRecipe == recipe ? "시험 조리 길잡이를 화면에 표시했어요." : "시험 조리 추적을 해제했어요.";
        }
        else book.TryApproveTrial(specimen, recipe, out feedback);
        Refresh();
    }

    private void Refresh() => window.Refresh(RecipeBookManager.Instance, specimen, inventory, feedback);

    private static HashSet<ItemProcessType> ActiveTools()
    {
        var tools = new HashSet<ItemProcessType>();
        foreach (var station in CookingRecipeIngredients.ActiveStations()) tools.Add(station.JobProcess);
        return tools;
    }

    private static string FormatRequirements(CookingRecipe recipe, InventoryManager inventory, HashSet<ItemProcessType> stations)
    {
        var stock = CookingRecipeIngredients.InventoryStock(inventory);
        CookingRecipeIngredients.AddStock(stock, inventory?.ItemHolder?.HeldItem);
        var ingredients = new List<string>();
        foreach (var entry in recipe.Ingredients)
            if (entry?.Item != null)
            {
                int owned = CookingRecipeIngredients.Count(stock, entry.Item);
                string missing = owned >= entry.Amount ? "" : $" ({entry.Amount - owned}개 부족)";
                ingredients.Add($"{entry.Item.itemName} {entry.Amount}개{missing}");
            }
        var tools = new List<string>();
        foreach (var step in recipe.Steps)
            if (step != null)
            {
                string name = RecipeResearch.ToolName(step.ProcessType);
                tools.Add(stations.Contains(step.ProcessType) ? name : name + " (미설치)");
            }

        return "재료 · " + string.Join(", ", ingredients) + "\n도구 · " + string.Join(" → ", tools);
    }

    private sealed class ResearchWindow
    {
        private static readonly Color SelectedSpecimenColor = new Color32(255, 204, 124, 255);
        private static readonly Color TutorialBlinkColor = new Color32(95, 245, 120, 255);
        private readonly GameObject root;
        private readonly RectTransform page, specimenList, recipeList;
        private readonly ScrollRect recipeScroll;
        private readonly Text headline, status, specimenCount, recipeEmpty;
        private readonly Image sampleIcon;
        private readonly Font font;
        private readonly Action<Item> selectSpecimen;
        private readonly Action<CookingRecipe> approve;
        private readonly Dictionary<Item, Button> rows = new Dictionary<Item, Button>();
        private readonly Button[] tests = new Button[3];
        private readonly Text[] observations = new Text[3];
        private Button trialHighlightButton;
        private Item shownSpecimen;

        internal ResearchExperimentWindow Experiment { get; }
        internal bool IsOpen => root.activeSelf;

        internal ResearchWindow(Transform parent, Sprite notebook, Action<Item> selectSpecimen, Action<int> test,
            Action<CookingRecipe> approve, Action close, Action returnToNotebook)
        {
            this.selectSpecimen = selectSpecimen;
            this.approve = approve;
            root = new GameObject("RecipeResearchWindow", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 161;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 800);
            scaler.matchWidthOrHeight = .5f;
            TavernUiTheme.ConfigureCanvas(scaler);
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            dim.transform.SetParent(root.transform, false);
            var screen = dim.rectTransform;
            screen.anchorMin = Vector2.zero;
            screen.anchorMax = Vector2.one;
            screen.offsetMin = screen.offsetMax = Vector2.zero;
            TavernUiTheme.SkinModalBackdrop(dim, new Color(0.12f, 0.07f, 0.04f, .60f));

            font = GameFonts.Resolve(null);
            page = StoreEditorControls.Rect(screen, "ResearchBook", 0, 0, 944, 570);
            page.anchorMin = page.anchorMax = page.pivot = new Vector2(.5f,.5f);
            page.anchoredPosition = Vector2.zero;
            TavernUiTheme.SkinDark(page.gameObject.AddComponent<Image>());
            var paper = StoreEditorControls.Rect(page, "Paper", 11, 54, 922, 504);
            TavernUiTheme.SkinLedgerPaper(paper.gameObject.AddComponent<Image>());
            Art(page, "BookIcon", notebook, 21, 7, 41);
            StoreEditorControls.Label(page, "Title", "레시피 연구 노트", font, 71, 7, 620, 42, 25, TavernUiTheme.Cream);
            StoreEditorControls.Button(page, "Close", "닫기", font, 847, 12, 73, 31, close);
            specimenCount = StoreEditorControls.Label(paper, "Specimens", "", font, 20, 8, 216, 35, 18, TavernUiTheme.Ink);
            var specimens = StoreEditorControls.Rect(paper, "SpecimenList", 16, 53, 218, 403);
            StoreEditorControls.ScrollList(specimens, out specimenList);
            var divider = StoreEditorControls.Rect(paper, "Divider", 245, 20, 2, 437).gameObject.AddComponent<Image>();
            divider.color = new Color32(140, 98, 64, 155);
            divider.raycastTarget = false;

            sampleIcon = Art(paper, "Sample", null, 266, 12, 48);
            headline = StoreEditorControls.Label(paper, "ExperimentTitle", "", font, 326, 11, 572, 47, 20, TavernUiTheme.Ink);
            for (int i = 0; i < tests.Length; i++)
            {
                int index = i;
                int y = 72 + 51 * i;
                tests[i] = StoreEditorControls.Button(paper, "Test" + i, "", font, 266, y, 167, 43, () => test(index));
                observations[i] = StoreEditorControls.Label(paper, "Observation" + i, "", font, 445, y, 456, 43, 16, TavernUiTheme.Ink);
            }
            StoreEditorControls.Label(paper, "Directions", "요리 단서와 시험 조리", font, 270, 227, 624, 28, 18, TavernUiTheme.Ink);
            var recipes = StoreEditorControls.Rect(paper, "Recipes", 264, 260, 637, 196);
            recipeScroll = StoreEditorControls.ScrollList(recipes, out recipeList);
            recipeEmpty = StoreEditorControls.Label(paper, "Empty", "", font, 267, 264, 628, 68, 17, TavernUiTheme.Ink);
            status = StoreEditorControls.Label(paper, "Status", "", font, 21, 465, 880, 29, 15, TavernUiTheme.Ink);
            Experiment = new ResearchExperimentWindow(screen, font, returnToNotebook);
            root.SetActive(false);
        }

        internal void SetVisible(bool value)
        {
            if (!value)
            {
                Experiment.Hide();
                var events = EventSystem.current;
                var selected = events?.currentSelectedGameObject;
                if (selected != null && selected.transform.IsChildOf(root.transform)) events.SetSelectedGameObject(null);
            }
            page.gameObject.SetActive(value);
            root.SetActive(value);
        }

        internal void ShowExperiment(Item item, RecipeResearch.Test test, Action record)
        {
            page.gameObject.SetActive(false);
            Experiment.Begin(item, test, record);
        }

        internal void BackToNotebook()
        {
            Experiment.Hide();
            page.gameObject.SetActive(true);
        }

        internal void SetSpecimens(List<Item> items)
        {
            ClearRows(specimenList);
            rows.Clear();
            foreach (var item in items)
            {
                var row = StoreEditorControls.Button(specimenList, "Specimen-" + item.itemId, item.itemName, font,
                    0, 0, 209, 42, () => selectSpecimen(item));
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
                var label = row.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = 15;
                label.rectTransform.anchoredPosition = new Vector2(38, 0);
                label.rectTransform.sizeDelta = new Vector2(168, 42);
                Art(row.transform, "Icon", item.icon, 7, 7, 28);
                rows.Add(item, row);
            }
            specimenCount.text = $"발견 시료  {items.Count}/{RecipeResearch.Specimens.Count}";
        }

        internal void Refresh(RecipeBookManager book, Item chosen, InventoryManager inventory, string feedback)
        {
            foreach (var pair in rows)
                pair.Value.image.color = pair.Key == chosen ? SelectedSpecimenColor : Color.white;
            bool visible = chosen != null;
            bool held = RecipeResearch.HasSpecimen(chosen, inventory);
            var observationsMask = book.ResearchObservations(chosen);
            var profiles = RecipeResearch.Tests(chosen);
            sampleIcon.sprite = visible ? chosen.icon : null;
            sampleIcon.enabled = sampleIcon.sprite != null;
            headline.text = visible ? chosen.itemName : "동굴에서 얻은 몬스터 재료를 가져와 보세요.";
            for (int i = 0; i < tests.Length; i++)
            {
                tests[i].gameObject.SetActive(visible);
                observations[i].gameObject.SetActive(visible);
                if (!visible) continue;
                bool logged = (observationsMask & (1 << i)) != 0;
                tests[i].interactable = held && (!GameplayTestSettings.UsesRestaurantProgression ||
                    (!logged && !book.IsMaterialResearched(chosen)));
                tests[i].GetComponentInChildren<Text>().text = profiles[i].Name;
                observations[i].text = logged ? profiles[i].Result : "미관찰";
                observations[i].color = logged ? TavernUiTheme.Ink : TavernUiTheme.MutedInk;
            }

            float scroll = shownSpecimen == chosen ? recipeScroll.verticalNormalizedPosition : 1f;
            shownSpecimen = chosen;
            trialHighlightButton = null;
            ClearRows(recipeList);
            var stationTypes = ActiveTools();
            bool any = false;
            foreach (var recipe in book.ResearchRecipes(chosen))
            {
                AddRecipe(book, chosen, recipe, observationsMask, inventory, stationTypes);
                any = true;
            }
            recipeEmpty.gameObject.SetActive(!any);
            recipeEmpty.text = visible ? "시료를 관찰하면 성질을 노트에 기록할 수 있어요." : "";
            LayoutRebuilder.ForceRebuildLayoutImmediate(recipeList);
            recipeScroll.verticalNormalizedPosition = scroll;
            status.text = feedback ?? (GameplayTestSettings.UsesRestaurantProgression && book.IsMaterialResearched(chosen)
                ? "연구 완료 · 랭크가 필요한 요리는 승급할 때 자동으로 배워요."
                : held ? (GameplayTestSettings.UsesRestaurantProgression
                    ? "서로 다른 관찰 두 가지로 재료를 연구하세요. 시료는 보존됩니다."
                    : "실험에 사용한 시료는 보존돼요. 재료는 주방에서 요리할 때 사용합니다.") :
                "관찰 기록은 다시 읽을 수 있어요. 직접 실험하려면 가방에 시료를 챙기세요.");
            TickHighlight(book, chosen, inventory);
        }

        internal void TickHighlight(RecipeBookManager book, Item chosen, InventoryManager inventory)
        {
            Color blink = Color.Lerp(Color.white, TutorialBlinkColor, 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 5f));
            Item target = FirstDayTutorial.ResearchTarget;
            bool active = target != null && book != null && RecipeResearch.HasSpecimen(target, inventory);
            bool onTarget = active && chosen == target;
            foreach (var pair in rows)
            {
                pair.Value.image.color = active && !onTarget && pair.Key == target ? blink :
                    pair.Key == chosen ? SelectedSpecimenColor : Color.white;
            }
            int mask = onTarget ? book.ResearchObservations(chosen) : 0;
            bool progression = GameplayTestSettings.UsesRestaurantProgression;
            bool needsMore = progression ? !book.IsMaterialResearched(chosen) : !RecipeResearchProgress.HasEvidence(mask, 0);
            for (int i = 0; i < tests.Length; i++)
            {
                bool shouldBlink = onTarget && needsMore && tests[i].gameObject.activeSelf && tests[i].interactable &&
                    (mask & (1 << i)) == 0 && (progression || (mask & 1) != 0 || i == 0);
                tests[i].image.color = shouldBlink ? blink : Color.white;
            }
            if (trialHighlightButton != null)
                trialHighlightButton.image.color = onTarget && !progression && trialHighlightButton.interactable ? blink : Color.white;
        }

        private void AddRecipe(RecipeBookManager book, Item item, CookingRecipe recipe, int observed,
            InventoryManager inventory, HashSet<ItemProcessType> stations)
        {
            int evidence = RecipeResearch.RequiredTest(item, recipe);
            bool learned = book.IsUnlocked(recipe);
            if (GameplayTestSettings.UsesRestaurantProgression)
            {
                var card = StoreEditorControls.Rect(recipeList, "Recipe-" + recipe.RecipeId, 0, 0, 628, 105);
                card.gameObject.AddComponent<LayoutElement>().preferredHeight = 105;
                var rankLock = RecipeBookManager.KitchenLock(recipe);
                var action = StoreEditorControls.Button(card, "Track", learned
                    ? (book.TrackedRecipe == recipe ? "추적 해제" : "요리 추적") : (rankLock ?? "재료 연구 필요"), font, 4, 7, 209, 46, () => approve(recipe));
                action.interactable = learned;
                if (learned) Art(card, "Dish", recipe.Icon, 87, 59, 36);
                StoreEditorControls.Label(card, "Details", recipe.DisplayName + (learned ? " · 해금 완료\n" : rankLock == null
                    ? " · 관찰 두 가지 완료 시 해금\n"
                    : book.HasResearchedIngredient(recipe) ? " · 승급 시 자동 해금\n" : " · 관찰 2종과 승급 필요\n") +
                    FormatRequirements(recipe, inventory, stations), font, 222, 3, 392, 99, 15, TavernUiTheme.Ink);
                return;
            }
            bool trial = book.IsTrialRecipe(recipe);
            bool ready = RecipeResearchProgress.HasEvidence(observed, evidence);
            bool clueKnown = (observed & (1 << evidence)) != 0;
            int height = !learned && (ready || trial) ? 100 : 67;
            var row = StoreEditorControls.Rect(recipeList, "Recipe-" + recipe.RecipeId, 0, 0, 628, height);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
            string caption = learned ? "기록 완료" : trial ? (book.TrackedRecipe == recipe ? "추적 해제" : "시험 조리 추적") :
                ready ? "시험 조리 준비" : RecipeResearch.DirectionName(recipe);
            var button = StoreEditorControls.Button(row, "Trial", caption, font, 4, 7, 209, 46, () => approve(recipe));
            button.GetComponentInChildren<Text>().fontSize = 15;
            button.interactable = !learned && (ready || trial);
            if (!learned && ready && !trial && recipe.RecipeId == RecipeResearch.Grilled) trialHighlightButton = button;
            string details;
            if (learned)
                details = recipe.DisplayName + " · 레시피북에 기록됨" +
                    (clueKnown ? "\n" + RecipeResearch.CookingClue(item, recipe) : "");
            else if (ready || trial)
                details = recipe.DisplayName + "\n" + RecipeResearch.CookingClue(item, recipe) + "\n" +
                    FormatRequirements(recipe, inventory, stations);
            else if (clueKnown)
                details = RecipeResearch.CookingClue(item, recipe) + "\n다른 실험 결과를 하나 더 기록하세요.";
            else
                details = $"‘{RecipeResearch.Tests(item)[evidence].Name}’을 관찰하면 조리 단서를 얻어요.";
            StoreEditorControls.Label(row, "Details", details, font, 222, 3, 392, height - 6, 15, TavernUiTheme.Ink);
        }

        private static void ClearRows(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        private static Image Art(Transform target, string name, Sprite sprite, int x, int y, int size)
        {
            var image = StoreEditorControls.Rect(target, name, x, y, size, size).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.enabled = sprite != null;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }
}
