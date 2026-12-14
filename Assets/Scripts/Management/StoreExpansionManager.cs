using System;
using UnityEngine;

public partial class StoreExpansionManager : MonoBehaviour
{
    public static StoreExpansionManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private MoneyManager moneyManager;
    [SerializeField] private Transform storeRoot;
    [SerializeField] private StoreStageLayout initialStageLayout;

    [Header("Store Stages")]
    [Tooltip("0번은 1단계, 1번은 2단계처럼 순서대로 가게 프리팹을 넣습니다.")]
    [SerializeField] private StoreStageLayout[] stagePrefabs;
    [Tooltip("각 단계에 도달할 때 필요한 가격입니다. 1단계 가격은 보통 0으로 둡니다.")]
    [SerializeField] private int[] expansionCosts;
    [Tooltip("기존 씬의 상점 타일을 유지하고, 확장 프리팹에서는 테이블/조리 도구 배치만 사용합니다.")]
    [SerializeField] private bool preserveSceneMapOnStageSwap;
    [Min(1)]
    [SerializeField] private int startingStage = 1;
    [Min(0)]
    [SerializeField] private int startingPurchasedTableCount = 1;

    [Header("Cooking Tool Purchases")]
    [Tooltip("목록 순서대로 조리 도구를 구매합니다.")]
    [SerializeField] private PurchasableCookingTool[] cookingTools;
    [Min(0)]
    [SerializeField] private int startingPurchasedCookingToolCount;

    private StoreStageLayout activeLayout;
    private int currentStage;
    private int purchasedTableCount;
    private int purchasedCookingToolCount;
    private bool stovePurchasedFirst;

    public int CurrentStage => currentStage;
    public int PurchasedTableCount => purchasedTableCount;
    public int CurrentTableCapacity => activeLayout != null ? activeLayout.TableCapacity : 0;
    public int PurchasedCookingToolCount => purchasedCookingToolCount;
    public int CookingToolCount => cookingTools != null ? cookingTools.Length : 0;
    public PurchasableCookingTool GetCookingTool(int index) =>
        index >= 0 && index < CookingToolCount ? cookingTools[index] : null;
    internal bool StovePurchasedFirst => stovePurchasedFirst;
    // The first two asset indices keep their legacy meanings for saves, placement, and upgrades.
    internal bool CanBuyStoveFirst => CookingStationIndicator.UseWorldControls &&
        GetCookingTool(1)?.ToolRoot?.GetComponentInChildren<Stove>(true) != null;
    public int NextCookingToolIndex => purchasedCookingToolCount == 0 && CanBuyStoveFirst ? 1 :
        stovePurchasedFirst ? 0 : purchasedCookingToolCount;
    internal static bool WasToolPurchased(int index, int count, bool stoveFirst) =>
        stoveFirst ? index == 1 : index >= 0 && index < count;
    public bool IsCookingToolPurchased(int index) =>
        WasToolPurchased(index, purchasedCookingToolCount, stovePurchasedFirst) && GetCookingTool(index) != null;
    public StoreStageLayout ActiveLayout => activeLayout;
    internal StoreBedroom Bedroom => activeLayout != null ? activeLayout.Bedroom : null;
    public bool IsMaxStage => stagePrefabs == null || currentStage >= stagePrefabs.Length;

    public event Action StateChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (moneyManager == null)
        {
            moneyManager = FindAnyObjectByType<MoneyManager>();
        }

        currentStage = Mathf.Max(1, startingStage);
        purchasedTableCount = Mathf.Max(0, startingPurchasedTableCount);
        purchasedCookingToolCount = Mathf.Clamp(
            startingPurchasedCookingToolCount,
            0,
            CookingToolCount
        );
        CaptureCookingToolDefaults();
        CaptureTestCookingToolTemplates();
        activeLayout = initialStageLayout;

        if (activeLayout == null && storeRoot != null)
        {
            activeLayout = storeRoot.GetComponentInChildren<StoreStageLayout>(true);
        }

        if (activeLayout == null || activeLayout.StageNumber != currentStage)
        {
            LoadStage(currentStage);
        }
        else
        {
            activeLayout.ApplyPurchasedTableCount(purchasedTableCount);
        }

        ApplyPurchasedCookingTools();
        if (TavernUiTheme.Active) PlacementMode = gameObject.AddComponent<TablePlacementMode>();
    }

    public bool TryExpandStore(out string message)
    {
        if (IsConstructionPending)
        {
            message = "이미 증축 공사 중입니다. 다음 게임 날짜에 완료됩니다.";
            return false;
        }
        if (!TryGetNextStage(out int nextStage, out message)) return false;
        var contract = NextContract;
        var clock = TimeManager.Instance;
        if (contract != null)
        {
            if (clock == null) { message = "공사 완료 날짜를 확인할 수 없습니다."; return false; }
            if (!MeetsContract(contract, out message)) return false;
        }
        int baseCost = GetExpansionCost(nextStage);
        int cost = Quote(baseCost, StorePurchaseKind.Expansion);
        if (moneyManager == null || !moneyManager.TrySpendMoney(cost))
        {
            message = $"가게 확장에 {cost:N0}원이 필요합니다.";
            return false;
        }
        PlayerProgression.Current?.Skills?.PurchaseCompleted(baseCost, StorePurchaseKind.Expansion);
        if (contract != null)
        {
            pendingExpansionStage = nextStage;
            requestYear = clock.CurrentYear; requestSeason = (int)clock.CurrentSeason;
            requestMonth = clock.CurrentMonth; requestDay = clock.CurrentDay;
            message = $"{nextStage}단계 증축 신청 완료! 다음 게임 날짜에 공사가 끝납니다.";
        }
        else
        {
            LoadStage(nextStage, carryDesign: true);
            message = $"가게가 {currentStage}단계로 확장되었습니다.";
        }
        StateChanged?.Invoke();
        return true;
    }

    private bool TryGetNextStage(out int nextStage, out string message)
    {
        nextStage = currentStage + 1;
        if (IsMaxStage)
        {
            message = "이미 최대 확장 단계입니다.";
            return false;
        }
        if (storeRoot == null || stagePrefabs[nextStage - 1] == null)
        {
            message = "다음 단계의 가게 배치를 찾을 수 없습니다.";
            return false;
        }
        message = string.Empty;
        return true;
    }

    public bool TryPurchaseNextTable(out string message)
    {
        if (activeLayout == null)
        {
            message = "현재 가게 배치를 찾을 수 없습니다.";
            return false;
        }

        if (!activeLayout.TryGetNextTablePrice(purchasedTableCount, out int price))
        {
            message = IsMaxStage
                ? "현재 구매할 수 있는 테이블이 없습니다."
                : "테이블을 더 놓으려면 먼저 가게를 확장해야 합니다.";
            return false;
        }

        int basePrice = price;
        price = Quote(basePrice, StorePurchaseKind.Table);
        if (moneyManager == null || !moneyManager.TrySpendMoney(price))
        {
            message = $"테이블 구매에 {price:N0}원이 필요합니다.";
            return false;
        }

        PlayerProgression.Current?.Skills?.PurchaseCompleted(basePrice, StorePurchaseKind.Table);
        purchasedTableCount++;
        activeLayout.ApplyPurchasedTableCount(purchasedTableCount);
        message = $"테이블을 구매했습니다. 현재 {purchasedTableCount}개입니다.";
        StateChanged?.Invoke();
        return true;
    }

    public int GetNextExpansionCost()
    {
        return IsMaxStage ? 0 : Quote(GetExpansionCost(currentStage + 1), StorePurchaseKind.Expansion);
    }

    public bool TryPurchaseNextCookingTool(out string message)
    {
        if (!TryGetNextCookingTool(out PurchasableCookingTool tool))
        {
            message = "모든 조리 도구를 구매했습니다.";
            return false;
        }

        if (currentStage < tool.RequiredStage)
        {
            message = $"{tool.DisplayName} 구매에는 가게 {tool.RequiredStage}단계가 필요합니다.";
            return false;
        }

        if (GetCookingToolRankLock(NextCookingToolIndex) is string lockedRank)
        {
            message = $"{tool.DisplayName} 구매에는 {lockedRank} 랭크가 필요합니다.";
            return false;
        }

        int cost = Quote(tool.Price, StorePurchaseKind.CookingTool);
        if (moneyManager == null || !moneyManager.PayForTool(cost))
        {
            message = $"{tool.DisplayName} 구매에 {cost:N0}원이 필요합니다.";
            return false;
        }

        PlayerProgression.Current?.Skills?.PurchaseCompleted(tool.Price, StorePurchaseKind.CookingTool);
        message = $"{tool.DisplayName} 구매 완료!";
        UnlockNextCookingTool();
        return true;
    }

    private void UnlockNextCookingTool()
    {
        stovePurchasedFirst = purchasedCookingToolCount == 0 && NextCookingToolIndex == 1;
        purchasedCookingToolCount++;
        ApplyPurchasedCookingTools();
        RecipeBookManager.Instance?.RefreshKitchenUnlocks();
        StateChanged?.Invoke();
    }

#if UNITY_EDITOR
    public bool TryExpandImmediatelyForTest(out string message)
    {
        if (!CanRunStoreTest(out message) || !TryGetNextStage(out int nextStage, out message)) return false;
        LoadStageForTest(nextStage);
        message = $"테스트 증축 완료 · 가게 {currentStage}단계";
        return true;
    }

    public bool TryPurchaseToolImmediatelyForTest(out string message)
    {
        if (!CanRunStoreTest(out message)) return false;
        if (!TryGetNextCookingTool(out var tool))
        {
            message = "구매할 수 있는 다음 조리 도구가 없습니다.";
            return false;
        }
        if (tool.ToolRoot == null)
        {
            message = $"{tool.DisplayName} 배치가 연결되지 않았습니다.";
            return false;
        }

        UnlockNextCookingTool();
        message = $"테스트 구매 완료 · {tool.DisplayName}";
        return true;
    }

    private bool CanRunStoreTest(out string message)
    {
        bool ready = Application.isPlaying && isActiveAndEnabled && Instance == this;
        message = ready ? string.Empty : "Play 모드에서 활성 가게 관리자를 선택하세요.";
        return ready;
    }
#endif

    internal string GetCookingToolRankLock(int index)
    {
        var manager = DailyReportManager.Instance;
        var catalog = manager?.RankCatalog;
        if (catalog == null) return null;
        int required = catalog.RequiredRankForTool(index);
        return manager.RankIndex < required ? manager.RankTitle(required) : null;
    }

    internal string GetCookingToolPurchaseRequirements(int index)
    {
        var tool = GetCookingTool(index);
        if (tool == null) return string.Empty;
        string lockedRank = GetCookingToolRankLock(index);
        string stage = currentStage < tool.RequiredStage ? $"증축 {tool.RequiredStage}단계 필요" : null;
        if (lockedRank != null) return stage == null ? $"{lockedRank} 필요" : $"{lockedRank} · {stage}";
        if (stage == null) return string.Empty;
        return DailyReportManager.Instance?.RankCatalog?.RequiredRankForTool(index) > 0
            ? $"랭크 충족 · {stage}" : stage;
    }

    public bool TryGetNextCookingToolInfo(
        out string displayName,
        out int price,
        out int requiredStage,
        out bool stageUnlocked
    )
    {
        displayName = string.Empty;
        price = 0;
        requiredStage = 0;
        stageUnlocked = false;

        if (!TryGetNextCookingTool(out PurchasableCookingTool tool))
        {
            return false;
        }

        displayName = tool.DisplayName;
        price = Quote(tool.Price, StorePurchaseKind.CookingTool);
        requiredStage = tool.RequiredStage;
        stageUnlocked = currentStage >= requiredStage;
        return true;
    }

    public bool TryGetNextTablePrice(out int price)
    {
        price = 0;
        if (activeLayout == null || !activeLayout.TryGetNextTablePrice(purchasedTableCount, out price)) return false;
        price = Quote(price, StorePurchaseKind.Table);
        return true;
    }

    private static int Quote(int price, StorePurchaseKind kind) =>
        PlayerProgression.Current?.Skills?.GetCost(price, kind) ?? price;

    public TableSlot[] GetAvailableTableSlots()
    {
        return activeLayout != null ? activeLayout.GetPurchasedTableSlots() : Array.Empty<TableSlot>();
    }

    public void LoadStageForTest(int stageNumber)
    {
        ResetExpansionProgress();
        LoadStage(stageNumber, carryDesign: stageNumber > currentStage);
        StateChanged?.Invoke();
    }

    public bool CanRestoreState(int stage, int tables, int tools)
    {
        return stagePrefabs != null && stage >= 1 && stage <= stagePrefabs.Length &&
            stagePrefabs[stage - 1] != null && tables >= 0 && tables <= stagePrefabs[stage - 1].TableCapacity &&
            tools >= 0 && tools <= CookingToolCount;
    }

    public void RestoreState(int stage, int tables, int tools, bool stoveFirst = false)
    {
        ResetExpansionProgress();
        purchasedTableCount = tables;
        purchasedCookingToolCount = tools;
        stovePurchasedFirst = stoveFirst && tools == 1 && CanBuyStoveFirst;
        if (currentStage != stage) LoadStage(stage);
        activeLayout.ApplyPurchasedTableCount(tables);
        ApplyPurchasedCookingTools();
        StateChanged?.Invoke();
    }

    [ContextMenu("Test/Load Store Stage 1")]
    private void LoadStageOneForTest()
    {
        LoadStageForTest(1);
    }

    [ContextMenu("Test/Load Store Stage 2")]
    private void LoadStageTwoForTest()
    {
        LoadStageForTest(2);
    }

    [ContextMenu("Test/Load Store Stage 3")]
    private void LoadStageThreeForTest()
    {
        LoadStageForTest(3);
    }

    [ContextMenu("Test/Load Store Stage 4")]
    private void LoadStageFourForTest()
    {
        LoadStageForTest(4);
    }

    private int GetExpansionCost(int stageNumber)
    {
        int index = stageNumber - 1;

        if (expansionCosts == null || index < 0 || index >= expansionCosts.Length)
        {
            return 0;
        }

        return Mathf.Max(0, expansionCosts[index]);
    }

    private void LoadStage(int stageNumber, bool carryDesign = false)
    {
        if (stagePrefabs == null || stagePrefabs.Length == 0)
        {
            return;
        }

        int safeStage = Mathf.Clamp(stageNumber, 1, stagePrefabs.Length);
        StoreStageLayout prefab = stagePrefabs[safeStage - 1];

        if (prefab == null || storeRoot == null)
        {
            return;
        }

        var design = carryDesign ? CaptureExpansionDesign() : null;
        var testToolsToReplace = PackTestCookingTools();
        if (activeLayout != null)
        {
            activeLayout.gameObject.SetActive(false);
            Destroy(activeLayout.gameObject);
        }

        activeLayout = Instantiate(prefab, storeRoot);
        activeLayout.transform.localPosition = Vector3.zero;
        activeLayout.transform.localRotation = Quaternion.identity;

        if (preserveSceneMapOnStageSwap)
        {
            SetStageTilemapsVisible(activeLayout, false);
        }

        if (carryDesign && currentStage == 1 && safeStage == 2)
            purchasedTableCount = Mathf.Max(purchasedTableCount, Mathf.Min(2, activeLayout.TableCapacity));
        currentStage = safeStage;
        activeLayout.ApplyPurchasedTableCount(purchasedTableCount);
        ApplyTablePlacements();
        ApplyPurchasedCookingTools();
        ApplyStoreDesign();
        ApplyTableStyles();
        if (carryDesign) ApplyExpansionDesign(design);
        if (testToolsToReplace != null && PlacementMode != null)
        {
            activeLayout.CollisionTilemap?.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>()?.ProcessTilemapChanges();
            foreach (var tool in testToolsToReplace) PlacementMode.TryReplaceTestCookingTool(tool);
        }
    }

    private static void SetStageTilemapsVisible(StoreStageLayout layout, bool visible)
    {
        if (layout == null)
        {
            return;
        }

        foreach (var renderer in layout.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapRenderer>(true))
        {
            renderer.enabled = visible;
        }

        foreach (var collider in layout.GetComponentsInChildren<UnityEngine.Tilemaps.TilemapCollider2D>(true))
        {
            collider.enabled = visible;
        }
    }

    private bool TryGetNextCookingTool(out PurchasableCookingTool tool)
    {
        tool = null;

        if (cookingTools == null || purchasedCookingToolCount >= cookingTools.Length)
        {
            return false;
        }

        tool = GetCookingTool(NextCookingToolIndex);
        return tool != null;
    }

    private void ApplyPurchasedCookingTools()
    {
        if (cookingTools == null)
        {
            return;
        }

        for (int i = 0; i < cookingTools.Length; i++)
        {
            cookingTools[i]?.SetUnlocked(IsCookingToolPurchased(i));
        }
    }

    private void OnDestroy()
    {
        if (constructionClock != null) constructionClock.OnDayChanged -= CompleteConstructionOnNewDay;
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
