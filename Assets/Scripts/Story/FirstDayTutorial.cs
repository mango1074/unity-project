using System;
using System.Collections;
using System.Linq;
using UnityEngine;

[DisallowMultipleComponent]
public class FirstDayTutorial : MonoBehaviour
{
    private enum Goal
    {
        LeaveStore, TakeScroll, LearnRecipe, TakeIngredient, Gather, BuyTools, ConfirmMenu,
        Cook, OpenStore, Serve, Hunt, PickUp, Settle, ResearchSpecimen, PrepareTrial, Sleep
    }

    private enum Zone { Yard, Store, CaveHall, Cave, Farm, Forest }

    [Serializable]
    private class Step
    {
        public string title;
        [TextArea(1, 3)] public string detail;
        [HideInInspector] public Goal goal;

        public Step(Goal goal, string title, string detail)
        {
            this.goal = goal;
            this.title = title;
            this.detail = detail;
        }
    }

    [SerializeField] private bool playOnNewGame = true;
    [Range(0, 23)] [SerializeField] private int startHour = 9;

    [Header("첫 요리")]
    [SerializeField] private CookingRecipe recipe;
    [SerializeField] private Item scroll;
    [Min(1)] [SerializeField] private int ingredientCount = 3;
    [Min(1)] [SerializeField] private int requiredTools = 2;

    [Header("길 안내")]
    [SerializeField] private Transform storeExit;
    [SerializeField] private Transform storeEntrance;
    [SerializeField] private Transform caveEntrance;
    [SerializeField] private Transform caveHallExit;
    [SerializeField] private Transform caveGate;
    [SerializeField] private Transform caveExit;
    [SerializeField] private Transform farmExit;
    [SerializeField] private Transform forestExit;
    [SerializeField] private Transform scrollChest;
    [SerializeField] private Transform ingredientChest;
    [SerializeField] private Transform managementNpc;

    [Header("안내 문구")]
    [SerializeField] private Step[] steps =
    {
        new Step(Goal.LeaveStore, "가게 밖으로 나가기", "WASD로 움직여 아래쪽 문으로 나가세요."),
        new Step(Goal.TakeScroll, "레시피 두루마리 꺼내기", "두루마리 상자를 좌클릭해 열고 '밤빛 버섯구이 레시피'를 클릭하세요.{0}"),
        new Step(Goal.LearnRecipe, "레시피 배우기", "I로 인벤토리를 열어 두루마리를 클릭해 손에 들고, 창을 닫은 뒤 F를 누르세요."),
        new Step(Goal.TakeIngredient, "재료 챙기기", "몬스터 재료 상자를 열고 '밤빛 버섯'을 Shift+클릭해 모두 꺼내세요."),
        new Step(Goal.Gather, "재료 직접 채집하기", "열매나 둥지에 다가가 마우스 왼쪽 버튼을 꾹 누르고 있으세요. 다 자라면 다시 채집할 수 있어요."),
        new Step(Goal.BuyTools, "조리 도구 사기", "'경영' 담당을 좌클릭하고 '설비 구매'에서 도마와 화로를 사세요."),
        new Step(Goal.ConfirmMenu, "오늘의 메뉴 정하기", "E로 수첩을 열고 레시피북 목록을 내려 밤빛 버섯구이를 고른 뒤, '오늘의 메뉴'에서 등록하고 확정하세요."),
        new Step(Goal.Cook, "첫 요리 만들기", "가게 안 화로를 좌클릭하고 E로 가열, 노란 온도에서 다시 E를 누르고 E로 꺼내세요."),
        new Step(Goal.OpenStore, "가게 열기", "오전 6시에 문이 열립니다. 가게 안에 있어야 손님이 들어와요."),
        new Step(Goal.Serve, "손님에게 서빙하기", "주문한 손님의 테이블에 요리를 들고 다가가 좌클릭하세요."),
        new Step(Goal.Hunt, "몬스터 사냥하기", "손님을 다 맞았으면 사다리 아래 동굴에서 몬스터를 잡으세요. 좌클릭 베기 · 우클릭 칼 던지기"),
        new Step(Goal.PickUp, "재료 줍기", "몬스터가 떨어뜨린 재료에 몸이 닿으면 자동으로 주워요."),
        new Step(Goal.Settle, "하루 정산하기", "영업은 20시에 끝나고, 남은 손님이 나가면 정산표가 나옵니다. 그때까지 장사하거나 사냥하세요.")
    };
    [SerializeField] private string endTitle = "첫날 안내 끝!";
    [TextArea(1, 3)] [SerializeField] private string endDetail =
        "낮에는 장사, 밤에는 사냥. 몬스터 요리로 최고의 식당을 만들어 보세요.";

    private const float PollSeconds = 0.2f;
    private const int ChestColumns = 6;
    private const string NoIngredientHint = "재료가 떨어졌어요. 몬스터 재료 상자에서 밤빛 버섯을 더 꺼내세요.";
    private const string NoDishHint = "낼 요리가 없어요. 화로에서 밤빛 버섯구이를 더 구우세요.";
    private const string DishInBagHint = "요리가 인벤토리에 있어요. I를 눌러 클릭하면 손에 듭니다.";
    private const string WaitGuestHint = "손님이 자리에 앉아 주문할 때까지 기다리세요.";

    private bool guideStarted;

    private TutorialPanel panel;
    private Step[] activeSteps;
    private bool researchStart;
    private InventoryManager inventory;
    private int index = -1;
    private int itemsBeforePickUp;
    private float stepStartedAt;
    private bool holdingClock;
    private int sleepCountBeforeSettlement;
    private bool RestaurantProgression => GameplayTestSettings.UsesRestaurantProgression;

    private string ManagementLocation => TavernUiTheme.IsMainScene(gameObject.scene.path)
        ? "마을 동쪽 연못 맞은편 목공소 안의 '경영' 담당" : "'경영' 담당";

    public bool IsRunning => index >= 0;

    private static FirstDayTutorial current;
    internal static bool Guided => current != null && current.IsRunning && current.RestaurantProgression &&
        IsFirstDay && TavernUiTheme.IsMainScene(current.gameObject.scene.path);
    internal static bool BuyingBasics => Guided && current.activeSteps[current.index].goal == Goal.BuyTools &&
        StoreExpansionManager.Instance != null && StoreExpansionManager.Instance.PurchasedCookingToolCount < current.requiredTools;
    internal static bool FirstService => Guided && Report != null && Report.CompletedServiceDays == 0;
    internal static bool FirstGuest => FirstService && Report.LifetimeSales == 0;
    internal static bool GuidedGrill(CookingRecipe dish) => FirstService && dish != null && dish == current.recipe &&
        GameSaveManager.Instance?.Discoveries.GuidedGrills < 3;
    internal static bool Hunting => Guided && current.activeSteps[current.index].goal == Goal.ResearchSpecimen &&
        GameSaveManager.Instance?.Discoveries.FirstHuntCompleted == false;
    internal static bool Researching => current != null && current.IsRunning && current.activeSteps != null &&
        current.index < current.activeSteps.Length && current.activeSteps[current.index].goal == Goal.PrepareTrial;
    internal static Item ResearchTarget => Researching ? current.Ingredient : null;
    internal static bool ConfirmingMenu => current != null && current.IsRunning && current.activeSteps != null &&
        current.index < current.activeSteps.Length && current.activeSteps[current.index].goal == Goal.ConfirmMenu;
    internal static CookingRecipe MenuTarget => ConfirmingMenu ? current.recipe : null;
    internal static Color BlinkColor(Color baseColor) =>
        Color.Lerp(baseColor, new Color32(95, 245, 120, 255), 0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 5f));

    internal static Item HoldTarget
    {
        get
        {
            if (current == null || !current.IsRunning || current.activeSteps == null ||
                current.index >= current.activeSteps.Length || current.inventory == null) return null;
            var held = current.inventory.ItemHolder?.HeldItem;
            return current.activeSteps[current.index].goal switch
            {
                Goal.Cook => !current.IsCooking && !current.HasDish && held != current.Ingredient &&
                    current.Count(current.Ingredient) > 0 ? current.Ingredient : null,
                Goal.Serve => CustomerNPC.OrderingCustomers.Count > 0 && held != current.Dish &&
                    current.Count(current.Dish) > 0 ? current.Dish : null,
                Goal.LearnRecipe => held != current.scroll && current.Count(current.scroll) > 0 ? current.scroll : null,
                _ => null
            };
        }
    }

    internal static bool ShouldCloseInventory
    {
        get
        {
            if (current == null || !current.IsRunning || current.activeSteps == null ||
                current.index >= current.activeSteps.Length || current.inventory == null ||
                !current.inventory.IsJournalVisible) return false;
            var held = current.inventory.ItemHolder?.HeldItem;
            return current.activeSteps[current.index].goal switch
            {
                Goal.Cook => !current.IsCooking && !current.HasDish && held == current.Ingredient,
                Goal.Serve => CustomerNPC.OrderingCustomers.Count > 0 && held == current.Dish,
                Goal.LearnRecipe => held == current.scroll,
                _ => false
            };
        }
    }

    private int FangCount
    {
        get
        {
            int count = inventory.ItemHolder?.HeldItem?.itemId == 3103 ? 1 : 0;
            foreach (var slot in inventory.items)
                if (slot?.item?.itemId == 3103) count += slot.count;
            return count;
        }
    }

    internal static bool NeedsDrop(int id)
    {
        if (!Hunting) return false;
        if (id == 3103) return current.FangCount < 2;
        return id == 3000 && current.Count(current.Ingredient) < current.ingredientCount;
    }

    // 저장 시 진행 중이던 영업을 복원할 때 이미 사용한 재료를 다시 요구하지 않는다.
    private int ResumeStep()
    {
        if (!RestaurantProgression || StoreManager.Instance == null ||
            StoreExpansionManager.Instance == null || StoreExpansionManager.Instance.PurchasedCookingToolCount < requiredTools) return 0;
        var store = StoreManager.Instance;
        Goal resume;
        if (Report?.CompletedServiceDays > 0)
        {
            sleepCountBeforeSettlement = TimeManager.Instance.CompletedSleeps;
            resume = Goal.Sleep;
        }
        else if (Report?.LifetimeSales > 0 || store.ServiceEndedToday) resume = Goal.Settle;
        else if (store.IsStoreOpen) resume = Goal.Serve;
        else if (GameSaveManager.Instance.Discoveries.FirstHuntCompleted && !store.DailyMenuConfirmed)
            resume = Goal.PrepareTrial;
        else if (store.DailyMenuConfirmed) resume = Goal.OpenStore;
        else return 0;
        return Mathf.Max(0, Array.FindIndex(activeSteps, step => step.goal == resume));
    }

    private static DailyReportManager Report => DailyReportManager.Instance;
    private Transform Player => Manager.Instance != null && Manager.Instance.player != null ? Manager.Instance.player.transform : null;
    private Item Dish => recipe.ResultItem;
    private Item Ingredient => recipe.Ingredients[0].Item;

    private void OnEnable()
    {
        if (playOnNewGame && recipe != null && recipe.IsValid && recipe.Ingredients.Length > 0)
            StartCoroutine(RunGuide());
    }

    private IEnumerator RunGuide()
    {
        var opening = FindAnyObjectByType<OpeningStory>();
        while (!IsSessionReady || opening?.IsPlaying == true || Player == null || TimeManager.Instance == null ||
               (inventory = FindAnyObjectByType<InventoryManager>()) == null)
            yield return null;

        var save = GameSaveManager.Instance;
        if (save.FirstDayGuideFinished || !IsFirstDay) yield break;
        if (!guideStarted && save.CurrentSlot == 0) SetStartTime();
        guideStarted = true;

        researchStart = !RestaurantProgression && RecipeBookManager.Instance?.RequiresResearch(recipe) == true;
        activeSteps = RestaurantProgression ? BuildRestaurantSteps() : researchStart ? BuildResearchSteps() : steps;
        panel = TutorialPanel.Create(transform, Skip);
        current = this;
        for (index = ResumeStep(); index < activeSteps.Length; index++)
        {
            BeginStep();
            if (IsDone(activeSteps[index].goal)) continue;
            while (!IsDone(activeSteps[index].goal))
            {
                Refresh();
                yield return new WaitForSecondsRealtime(PollSeconds);
            }
            panel.ShowDone(activeSteps[index].title);
            Sfx.Play(SfxId.StepDone);
            yield return new WaitForSecondsRealtime(0.9f);
        }

        index = -1;
        save.FirstDayGuideFinished = true;
        ReleaseClock();
        ProtectRating(false);
        panel.Show(null, endTitle, RestaurantProgression
            ? "대장간에서 송곳니 2개와 200원으로 흉갑을 만드세요. E 수첩의 가게 경영에서 다음 성장 목표를 확인할 수 있어요." : endDetail, null);
        float closeAt = Time.time + 10f;
        while (Time.time < closeAt) yield return null;
        panel.Close();
    }

    private void LateUpdate()
    {
        if (!IsRunning) return;
        ProtectRating(true);
        Goal goal = activeSteps[index].goal;
        // 준비하는 동안과 첫 손님을 맞을 때는 시간을 멈춘다.
        bool hold = goal < Goal.OpenStore || goal == Goal.Serve ||
            goal == Goal.ResearchSpecimen || goal == Goal.PrepareTrial;
        TimeManager clock = TimeManager.Instance;
        if (clock == null || (Report != null && Report.IsClosingOrShowing)) return;

        if (hold && !clock.IsPaused)
        {
            clock.SetPaused(true);
            holdingClock = true;
        }
        else if (!hold) ReleaseClock();
    }

    private void OnDisable()
    {
        if (current == this) current = null;
        StopAllCoroutines();
        index = -1;
        if (panel != null) panel.Close();
        panel = null;
        ReleaseClock();
        ProtectRating(false);
    }

    private static void ProtectRating(bool protect)
    {
        if (StoreRatingManager.Instance != null) StoreRatingManager.Instance.PreventDrop = protect;
    }

    private static bool IsSessionReady
    {
        get
        {
            GameSaveManager save = GameSaveManager.Instance;
            return save != null && save.HasSession && !save.IsBusy && !save.MenuVisible;
        }
    }

    private static bool IsFirstDay
    {
        get
        {
            TimeManager clock = TimeManager.Instance;
            return clock != null && clock.CurrentYear == 1 &&
                   clock.CurrentSeason == Season.Spring && clock.CurrentMonth == 1 && clock.CurrentDay == 1;
        }
    }

    private void SetStartTime()
    {
        TimeManager clock = TimeManager.Instance;
        clock.LoadTime(0, startHour, clock.CurrentDay, clock.CurrentMonth, clock.CurrentSeason, clock.CurrentYear);
    }

    private void ReleaseClock()
    {
        if (!holdingClock) return;
        holdingClock = false;
        if (TimeManager.Instance != null) TimeManager.Instance.SetPaused(false);
    }

    private void Skip()
    {
        if (GameSaveManager.Instance != null) GameSaveManager.Instance.FirstDayGuideFinished = true;
        StopAllCoroutines();
        index = -1;
        ReleaseClock();
        ProtectRating(false);
        panel.Close();
    }

    private Step[] BuildResearchSteps()
    {
        var result = new System.Collections.Generic.List<Step>();
        foreach (var step in steps)
        {
            switch (step.goal)
            {
                case Goal.TakeScroll:
                    result.Add(new Step(Goal.ResearchSpecimen, "밤빛 버섯 챙기기",
                        "동굴에서 얻은 밤빛 버섯을 가져오세요. 테스트 중에는 개인 방의 몬스터 재료 상자를 이용할 수 있어요."));
                    break;
                case Goal.LearnRecipe:
                    result.Add(new Step(Goal.PrepareTrial, "개인 방에서 연구하기",
                        "개인 방 연구대에서 '약한 열'과 다른 실험을 기록하세요. 작업대의 '다음'으로 이어서 실험하고 '시험 조리 추적'을 누르세요."));
                    break;
                case Goal.BuyTools:
                    result.Add(new Step(Goal.BuyTools, "화로 설치하기",
                        $"{ManagementLocation}을 클릭하고 설비 구매에서 화로를 사세요. 화로가 설치되면 첫 시험 조리를 시작할 수 있어요."));
                    break;
                case Goal.OpenStore:
                    result.Add(new Step(Goal.OpenStore, "가게 열기",
                        "오늘의 메뉴를 확정하고 가게 안으로 들어가세요. 영업 중에는 가게 안에서 새 주문을 받아요."));
                    break;
                case Goal.TakeIngredient:
                case Goal.Cook:
                    break;
                case Goal.ConfirmMenu:
                    result.Add(new Step(Goal.Cook, "첫 시험 요리 완성하기",
                        "밤빛 버섯을 들고 화로를 좌클릭하세요. 화로 게이지가 표시 구간에 들어오면 다시 클릭해 요리를 꺼내세요."));
                    result.Add(step);
                    break;
                default:
                    result.Add(step);
                    break;
            }
        }
        return result.ToArray();
    }

    private Step[] BuildRestaurantSteps() => new[]
    {
        new Step(Goal.BuyTools, "시작 자금으로 도구 사기", $"시작 자금은 1,000원이에요. {ManagementLocation}을 클릭하고 설비 구매에서 화로(600원)와 도마(300원)를 사세요."),
        new Step(Goal.LeaveStore, "재료를 찾아 밖으로", "WASD로 이동해 가게 아래쪽 문으로 나가세요. 첫 준비 중에는 시간이 흐르지 않아요."),
        new Step(Goal.ResearchSpecimen, "사냥해서 밤빛 버섯 모으기", "좀비 3마리에게서 밤빛 버섯 3개와 장비용 송곳니 2개를 모으세요. 좌클릭 베기 · 우클릭 투척 · 닿으면 자동 획득"),
        new Step(Goal.PrepareTrial, "새 재료 연구하기", "가게 개인 방의 연구대를 누르세요. 밤빛 버섯의 서로 다른 관찰 두 가지를 마치면 관련 요리가 모두 영구 해금돼요. 재료는 소모되지 않아요."),
        new Step(Goal.Cook, "첫 몬스터 요리 만들기", $"I로 인벤토리를 열고 밤빛 버섯을 {(inventory.UsesCursorSelection ? "우클릭(또는 휠 클릭)" : "좌클릭")}해 손에 드세요. 화로를 눌러 가열하고 게이지가 표시 구간에 들어오면 다시 클릭해 꺼내세요."),
        new Step(Goal.ConfirmMenu, "오늘의 메뉴 확정하기", "E 수첩의 레시피북에서 밤빛 버섯구이를 오늘의 메뉴로 등록하고 확정하세요. 준비가 끝나면 첫 저녁 영업 시간으로 이동해요."),
        new Step(Goal.OpenStore, "저녁 영업 시작", "17~20시 첫 영업이에요. 가게에 들어가 첫 손님을 기다리세요."),
        new Step(Goal.Serve, "첫 손님에게 서빙하기", "밤빛 버섯구이를 손에 들고 주문한 손님의 자리를 좌클릭하세요. 요리 가격과 품질에 따라 돈을 받아요."),
        new Step(Goal.Settle, "첫 영업 마무리", "마감까지 남은 재료로 요리하고 판매하세요. 손님이 떠나면 정산표를 확인하세요."),
        new Step(Goal.Sleep, "침대에서 다음 날 준비", "개인 방 침대를 눌러 6시간 이상 자세요. 18시간 이상 깨어 있으면 이동·채집 속도가 20% 느려져요. 다음 날도 낮 사냥, 저녁 영업을 이어가세요.")
    };

    private void BeginStep()
    {
        stepStartedAt = Time.time;
        itemsBeforePickUp = CountAllItems();
        if (BuyingBasics)
        {
            // 구 버전에서 자금을 먼저 써 버린 저장 파일도 안내를 계속할 수 있게 한다.
            var wallet = MoneyManager.Instance;
            var store = StoreExpansionManager.Instance;
            int required = 0;
            for (int i = 0; i < requiredTools; i++)
                if (!store.IsCookingToolPurchased(i)) required += store.GetCookingTool(i)?.Price ?? 0;
            if (wallet != null && wallet.CurrentMoney < required)
            {
                wallet.AddMoney(required - wallet.CurrentMoney);
                GameSaveManager.Instance?.SetNotice("첫 설비 구입에 부족한 금액을 지원받았어요.");
            }
        }
        if (activeSteps[index].goal == Goal.Settle)
            sleepCountBeforeSettlement = TimeManager.Instance.CompletedSleeps;
        if (RestaurantProgression && activeSteps[index].goal == Goal.OpenStore)
        {
            var clock = TimeManager.Instance;
            int remaining = StoreManager.Instance.PlannedOpenHour * 60 - clock.CurrentHour * 60 - clock.CurrentMinute;
            if (remaining > 0) clock.AdvanceMinutes(remaining);
        }
    }

    private void Refresh()
    {
        Step step = activeSteps[index];
        string detail = step.detail;
        Transform target = null;

        switch (step.goal)
        {
            case Goal.LeaveStore: target = storeExit; break;
            case Goal.TakeScroll:
                target = scrollChest;
                detail = detail.Replace("{0}", ScrollSlotHint);
                break;
            case Goal.ResearchSpecimen:
                if (Guided) detail = $"밤빛 버섯 {Count(Ingredient)}/{ingredientCount}개  ·  마수 송곳니 {FangCount}/2개\n좀비를 잡고 떨어진 재료에 닿으세요. 좌클릭 베기 · 우클릭 투척";
                target = RestaurantProgression ? (NearestPickUp() ?? HuntTarget()) : ingredientChest;
                break;
            case Goal.TakeIngredient: target = ingredientChest; break;
            case Goal.Sleep:
                var bedroom = FindAnyObjectByType<StoreBedroom>();
                target = bedroom != null ? bedroom.transform : storeEntrance;
                break;
            case Goal.PrepareTrial:
                if (Guided && Count(Ingredient) == 0)
                {
                    detail = "연구용 밤빛 버섯을 다시 챙기세요. 동굴의 좀비에게서 얻을 수 있어요.";
                    target = NearestPickUp() ?? HuntTarget();
                    break;
                }
                var desk = FindAnyObjectByType<RecipeResearchDesk>();
                target = desk != null ? desk.transform : storeEntrance;
                break;
            case Goal.Gather: target = NearestGatherable(); break;
            case Goal.BuyTools:
                target = managementNpc;
                if (BuyingBasics && StoreExpansionManager.Instance.PurchasedCookingToolCount == 1)
                    detail = "설비 구매에서 도마(300원)를 구매하세요. 두 설비를 갖춘 뒤 강화할 수 있어요.";
                break;
            case Goal.Cook: target = CookTarget(ref detail); break;
            case Goal.ConfirmMenu: detail = ConfirmMenuDetail(); break;
            case Goal.OpenStore: target = IsInStore ? null : storeEntrance; break;
            case Goal.Serve:
                target = ServeTarget(ref detail);
                if (FirstGuest && StoreManager.Instance.IsOrderIntakePaused)
                    detail = "수첩에서 오늘의 메뉴를 열고 주문 접수를 재개하세요.";
                if (FirstService && StoreManager.Instance.MayFinishFirstDinner())
                    detail = "재료가 떨어졌어요. 정상 마감하거나 버섯을 더 모아 오세요.";
                break;
            case Goal.Settle:
                if (FirstService)
                {
                    int sold = Report.LifetimeSales;
                    detail = $"판매 {sold}/3접시 · " + (StoreManager.Instance.MayFinishFirstDinner()
                        ? "정상 마감을 누르면 평점 차감 없이 정산해요."
                        : "주문한 자리에 음식을 놓아 주세요. 20시에 마감해요.");
                }
                break;
            case Goal.Hunt: target = HuntTarget(); break;
            case Goal.PickUp: target = NearestPickUp(); break;
        }

        panel.ShowFinish(FirstService && (step.goal == Goal.Settle || step.goal == Goal.Serve) &&
            StoreManager.Instance.MayFinishFirstDinner());
        panel.Show($"첫날 안내 {index + 1} / {activeSteps.Length}", step.title, detail, NextStop(target));
    }

    private string ConfirmMenuDetail()
    {
        var store = StoreManager.Instance;
        bool registered = store != null && store.DailyMenu.Contains(recipe);
        var journal = FindAnyObjectByType<JournalMenu>();
        var book = FindAnyObjectByType<RecipeBookUI>();

        if (journal != null && !journal.IsOpen) return "E 키를 눌러 수첩을 여세요.";
        if (journal != null && journal.CurrentPage != JournalMenu.Page.Recipes)
            return "위쪽 깜박이는 '레시피북' 탭을 클릭하세요.";
        if (book == null || !book.IsOpen) return "R 키를 눌러 레시피북을 여세요.";

        if (!registered)
        {
            if (book.SelectedRecipe != recipe)
                return $"왼쪽 요리 목록에서 깜박이는 '{recipe.DisplayName}' 항목을 클릭하세요.";
            if (!book.IsShowingDailyMenu)
                return "오른쪽 위 깜박이는 '오늘의 메뉴' 버튼을 클릭하세요.";
            return "깜박이는 '메뉴에 등록' 버튼을 클릭하세요.";
        }

        if (!book.IsShowingDailyMenu) return "오른쪽 위 깜박이는 '오늘의 메뉴' 버튼을 클릭하세요.";
        string issue = store.DailyMenuConfirmationIssue(store.GetMenuSupply());
        if (issue != null) return issue;
        return RestaurantProgression
            ? "깜박이는 '메뉴 확정' 버튼을 클릭하세요. 확정하면 첫 저녁 영업 시간으로 이동해요."
            : "깜박이는 '메뉴 확정' 버튼을 클릭하세요.";
    }

    private bool IsDone(Goal goal)
    {
        StoreManager store = StoreManager.Instance;
        switch (goal)
        {
            case Goal.LeaveStore:
                return !IsInStore;
            case Goal.TakeScroll:
                return IsDone(Goal.LearnRecipe) || Count(scroll) > 0;
            case Goal.LearnRecipe:
                return RecipeBookManager.Instance != null && RecipeBookManager.Instance.IsUnlocked(recipe);
            case Goal.ResearchSpecimen:
                if (Guided)
                {
                    var journal = GameSaveManager.Instance.Discoveries;
                    if (!journal.FirstHuntCompleted && Count(Ingredient) >= ingredientCount && FangCount >= 2)
                        journal.FirstHuntCompleted = true;
                    return journal.FirstHuntCompleted;
                }
                return Count(Ingredient) >= (RestaurantProgression ? ingredientCount : 1) || HasDish || RecipeBookManager.Instance?.IsUnlocked(recipe) == true ||
                    RecipeBookManager.Instance?.IsTrialRecipe(recipe) == true;
            case Goal.PrepareTrial:
                return RecipeBookManager.Instance?.IsUnlocked(recipe) == true ||
                    RecipeBookManager.Instance?.IsTrialRecipe(recipe) == true;
            case Goal.TakeIngredient:
                return Count(Ingredient) >= ingredientCount || HasDish || IsCooking;
            case Goal.Gather:
                return StoreExpansionManager.Instance.PurchasedCookingToolCount > 0 || HasGathered;
            case Goal.BuyTools:
                return researchStart ? Station != null : StoreExpansionManager.Instance.PurchasedCookingToolCount >= requiredTools;
            case Goal.ConfirmMenu:
                return store.IsStoreOpen || store.DailyMenuConfirmed;
            case Goal.Cook:
                return HasDish;
            case Goal.OpenStore:
                return store.IsStoreOpen;
            case Goal.Serve:
                return Report != null && (Report.LifetimeSales > 0 ||
                    (RestaurantProgression && (store.ServiceEndedToday || Report.CompletedServiceDays > 0)));
            case Goal.Hunt:
                return HasDeadEnemy();
            case Goal.Settle:
                return Report != null && Report.History.Count > 0 && !Report.IsClosingOrShowing;
            case Goal.Sleep:
                return TimeManager.Instance.CompletedSleeps > sleepCountBeforeSettlement && !TimeManager.Instance.SleepFatigueStatus.IsActive;
            default:
                return CountAllItems() > itemsBeforePickUp ||
                       (Time.time - stepStartedAt > 2f && NearestPickUp() == null);
        }
    }

    private Transform CookTarget(ref string detail)
    {
        if (Count(Ingredient) == 0 && !IsCooking)
        {
            detail = RestaurantProgression ? "재료가 떨어졌어요. 동굴에서 밤빛 버섯을 더 모으세요." : NoIngredientHint;
            return RestaurantProgression ? (NearestPickUp() ?? HuntTarget()) : ingredientChest;
        }
        if (IsCooking)
        {
            if (CookingStationIndicator.UseWorldControls)
                detail = "화로 게이지가 표시 구간에 들어오면 다시 좌클릭해 꺼내세요.";
            return Station;
        }
        if (inventory.ItemHolder?.HeldItem != Ingredient)
        {
            detail = HoldItemDetail(Ingredient);
            return Station;
        }
        if (inventory.IsJournalVisible)
        {
            detail = "I 또는 ESC(닫기)로 인벤토리를 닫고 화로를 좌클릭하세요.";
            return Station;
        }
        if (CookingStationIndicator.UseWorldControls)
            detail = "화로를 좌클릭해 가열을 시작하세요.";
        return Station;
    }

    private Transform ServeTarget(ref string detail)
    {
        if (!HasDish) return RefillTarget(ref detail);
        foreach (CustomerNPC customer in CustomerNPC.OrderingCustomers)
        {
            if (customer == null || customer.OrderTable == null) continue;
            PlayerFoodHolder holder = inventory.ItemHolder;
            if (holder != null && holder.HeldItem != Dish && Count(Dish) > 0)
                detail = HoldItemDetail(Dish);
            else if (inventory.IsJournalVisible && holder != null && holder.HeldItem == Dish)
                detail = "I 또는 ESC(닫기)로 인벤토리를 닫고 손님의 자리를 좌클릭하세요.";
            return customer.OrderTable.transform;
        }
        detail = WaitGuestHint;
        return IsInStore ? null : storeEntrance;
    }

    private string HoldItemDetail(Item item)
    {
        var journal = FindAnyObjectByType<JournalMenu>();
        if (journal != null && journal.IsOpen && journal.CurrentPage != JournalMenu.Page.Inventory)
            return "위쪽 깜박이는 '인벤토리' 탭을 클릭하세요.";
        if (!inventory.IsJournalVisible)
        {
            int hotbarSlot = inventory.FindHotbarSlotIndex(item);
            if (hotbarSlot >= 0)
                return $"아래 핫바 {hotbarSlot + 1}번 키(또는 휠)로 '{item.itemName}' 항목을 손에 드세요.";
            return $"I 키를 눌러 인벤토리를 열고 '{item.itemName}' 항목을 손에 드세요.";
        }
        if (!inventory.UsesCursorSelection)
            return $"깜박이는 '{item.itemName}' 항목을 좌클릭해 손에 드세요.";
        if (inventory.CursorStack?.item == item)
            return "아래 깜박이는 '손에 들기' 버튼을 클릭하세요.";
        return $"깜박이는 '{item.itemName}' 항목을 우클릭(또는 휠 클릭)해 손에 드세요.";
    }

    private Transform RefillTarget(ref string detail)
    {
        if (Count(Ingredient) == 0 && !IsCooking)
        {
            detail = RestaurantProgression ? "동굴에서 밤빛 버섯을 더 모아 오세요." : NoIngredientHint;
            return RestaurantProgression ? (NearestPickUp() ?? HuntTarget()) : ingredientChest;
        }
        detail = NoDishHint;
        return Station;
    }

    private Transform HuntTarget()
    {
        if (ZoneOf(Player.position) != Zone.Cave) return caveGate;
        Transform nearest = null;
        float best = float.MaxValue;
        foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsInactive.Exclude))
        {
            float distance = Vector2.Distance(enemy.transform.position, Player.position);
            if (enemy.IsDead || distance >= best || (Hunting && enemy.Data?.EnemyId != 1)) continue;
            best = distance;
            nearest = enemy.transform;
        }
        return nearest;
    }

    private bool HasDeadEnemy()
    {
        foreach (Enemy enemy in FindObjectsByType<Enemy>(FindObjectsInactive.Exclude))
            if (enemy.IsDead && Vector2.Distance(enemy.transform.position, Player.position) < 20f) return true;
        return false;
    }

    private static bool HasGathered
    {
        get
        {
            foreach (GatherableResource resource in FindObjectsByType<GatherableResource>(FindObjectsInactive.Exclude))
                if (!resource.IsAvailable) return true;
            return false;
        }
    }

    private Transform NearestGatherable()
    {
        Transform nearest = null;
        float best = float.MaxValue;
        foreach (GatherableResource resource in FindObjectsByType<GatherableResource>(FindObjectsInactive.Exclude))
        {
            float distance = Vector2.Distance(resource.transform.position, Player.position);
            if (!resource.IsAvailable || ZoneOf(resource.transform.position) != Zone.Yard || distance >= best) continue;
            best = distance;
            nearest = resource.transform;
        }
        return nearest;
    }

    private Transform NearestPickUp()
    {
        Transform nearest = null;
        float best = 15f;
        foreach (ItemPickup pickup in FindObjectsByType<ItemPickup>(FindObjectsInactive.Exclude))
        {
            float distance = Vector2.Distance(pickup.transform.position, Player.position);
            if (pickup.HasBeenPickedUp || distance >= best ||
                (Hunting ? !NeedsDrop(pickup.ItemToGive?.itemId ?? 0) : RestaurantProgression && pickup.ItemToGive != Ingredient)) continue;
            best = distance;
            nearest = pickup.transform;
        }
        return nearest;
    }

    // 두루마리는 그림이 모두 같아서 칸 위치를 알려 준다.
    private string ScrollSlotHint
    {
        get
        {
            StorageChest chest = scrollChest.GetComponent<StorageChest>();
            for (int i = 0; chest != null && i < chest.Items.Count; i++)
                if (chest.Items[i] != null && chest.Items[i].item == scroll)
                    return $" ({i / ChestColumns + 1}번째 줄 {i % ChestColumns + 1}번째 칸)";
            return string.Empty;
        }
    }

    private Transform Station
    {
        get
        {
            Stove stove = FindAnyObjectByType<Stove>();
            return stove != null ? stove.transform : null;
        }
    }

    private bool IsCooking
    {
        get
        {
            foreach (ICookingJobStation station in CookingRecipeIngredients.ActiveStations())
                if (station.PendingOutput == Dish) return true;
            return false;
        }
    }

    private bool HasDish
    {
        get
        {
            if (Count(Dish) > 0) return true;
            foreach (TableSlot table in StoreExpansionManager.Instance.GetAvailableTableSlots())
                if (table != null && table.CurrentItem == Dish) return true;
            return false;
        }
    }

    private int Count(Item item)
    {
        int count = 0;
        foreach (InventorySlot slot in inventory.items)
            if (slot != null && slot.item == item) count += slot.count;
        PlayerFoodHolder holder = inventory.ItemHolder;
        if (holder != null && holder.HeldItem == item) count++;
        return count;
    }

    private int CountAllItems()
    {
        int count = 0;
        foreach (InventorySlot slot in inventory.items)
            if (slot != null && slot.item != null) count += slot.count;
        return count;
    }

    private bool IsInStore => ZoneOf(Player.position) == Zone.Store;

    private Zone ZoneOf(Vector2 point)
    {
        if (point.y > 150f) return Zone.Store;
        if (point.y < -45f) return point.x < 50f ? Zone.Farm : Zone.Forest;
        if (point.x > -27f) return Zone.Yard;
        return point.y > 0f ? Zone.Cave : Zone.CaveHall;
    }

    // 목적지가 다른 구역이면 거쳐 갈 문을 가리킨다.
    private Transform NextStop(Transform target)
    {
        if (target == null) return null;
        var hereRoom = WorkshopRoom.FindAt(Player.position);
        var targetRoom = WorkshopRoom.FindAt(target.position);
        if (hereRoom != targetRoom)
        {
            if (hereRoom != null) return hereRoom.Exit;
            if (targetRoom != null) target = targetRoom.Entrance;
        }
        Zone here = ZoneOf(Player.position);
        Zone there = ZoneOf(target.position);
        if (here == there) return target;

        switch (here)
        {
            case Zone.Store: return storeExit;
            case Zone.Cave: return caveExit;
            case Zone.CaveHall: return there == Zone.Cave ? caveGate : caveHallExit;
            case Zone.Farm: return farmExit;
            case Zone.Forest: return forestExit;
            default:
                return there == Zone.Store ? storeEntrance : there == Zone.Farm ? null : there == Zone.Forest ? null : caveEntrance;
        }
    }
}
