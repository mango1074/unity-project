using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

[Serializable]
public sealed class ExpansionDeliveredDish
{
    public int itemId;
    public DishGrade grade;
}

[Serializable]
public sealed class ExpansionProgressSaveData
{
    public int targetStage;
    public List<ExpansionDeliveredDish> delivered = new List<ExpansionDeliveredDish>();
    public int pendingStage;
    public int requestYear, requestSeason, requestMonth, requestDay;
}

public partial class StoreExpansionManager
{
    [Header("Expansion Contracts")]
    [SerializeField] private StoreExpansionContractCatalog expansionContracts;

    private readonly List<ExpansionDeliveredDish> deliveredDishes = new List<ExpansionDeliveredDish>();
    private int pendingExpansionStage;
    private int requestYear, requestSeason, requestMonth, requestDay;
    private TimeManager constructionClock;

    internal bool IsRankMonsterDish(int itemId) => expansionContracts != null &&
        Array.Exists(expansionContracts.monsterDishes, dish => dish != null && dish.itemId == itemId);

    public bool IsConstructionPending => pendingExpansionStage > currentStage;
    public int DeliveredDishCount => Mathf.Min(deliveredDishes.Count, RequiredDeliveryCount);
    internal int RequiredDeliveryCount => NextContract is StoreExpansionContract contract ? DeliveryCount(contract) : 0;

    private int DeliveryCount(StoreExpansionContract contract) =>
        contract.targetStage == 2 && gameObject.scene.path == TavernUiTheme.MainScenePath ? 2 : contract.dishCount;
    public StoreExpansionContract NextContract => IsMaxStage || expansionContracts == null
        ? null : expansionContracts.Find(currentStage + 1);

    private void Start()
    {
        constructionClock = TimeManager.Instance;
        if (constructionClock != null) constructionClock.OnDayChanged += CompleteConstructionOnNewDay;
    }

    private void ResetExpansionProgress()
    {
        deliveredDishes.Clear();
        pendingExpansionStage = 0;
        requestYear = requestSeason = requestMonth = requestDay = 0;
    }

    public bool TryDeliverHeldDish(out string message)
    {
        var contract = NextContract;
        if (contract == null || IsConstructionPending || deliveredDishes.Count >= DeliveryCount(contract))
        {
            message = IsConstructionPending ? "공사 중입니다. 다음 게임 날짜에 완료됩니다." : "현재 납품할 요리가 없습니다.";
            return false;
        }
        var holder = Manager.Instance != null && Manager.Instance.player != null
            ? Manager.Instance.player.GetComponentInChildren<PlayerFoodHolder>() : null;
        Item dish = holder != null ? holder.HeldItem : null;
        var grade = holder != null ? DishGradeUtility.NormalizeForItem(dish, holder.HeldDishGrade) : DishGrade.None;
        if (!expansionContracts.Accepts(contract, dish, grade))
        {
            message = dish == null ? "납품할 요리를 인벤토리에서 손에 들어 주세요."
                : "이 요리는 현재 증축의 종류 또는 등급 조건에 맞지 않습니다.";
            return false;
        }
        if (contract.deliveryKind == ExpansionDeliveryKind.DifferentMonsterDishes &&
            deliveredDishes.Exists(x => x.itemId == dish.itemId))
        {
            message = "이미 납품한 종류입니다. 다른 몬스터 요리를 준비해 주세요.";
            return false;
        }
        Item consumed; DishGrade consumedGrade; int adjustment;
        if (!holder.TryTakeItem(out consumed, out consumedGrade, out adjustment))
        {
            message = "손에 든 요리를 가져오지 못했습니다.";
            return false;
        }
        deliveredDishes.Add(new ExpansionDeliveredDish { itemId = consumed.itemId, grade = grade });
        message = $"{consumed.itemName} 1접시 납품 완료 ({DeliveredDishCount}/{RequiredDeliveryCount})";
        StateChanged?.Invoke();
        return true;
    }

    private bool MeetsContract(StoreExpansionContract contract, out string message)
    {
        if (DeliveredDishCount < RequiredDeliveryCount)
        {
            message = $"먼저 요리를 납품해 주세요. ({DeliveredDishCount}/{RequiredDeliveryCount})";
            return false;
        }
        var rating = StoreRatingManager.Instance;
        if ((contract.minimumRating > 0f || contract.minimumRatingSamples > 0) &&
            (rating == null || rating.CurrentRating < contract.minimumRating || rating.RatedDishCount < contract.minimumRatingSamples))
        {
            message = $"평판 {contract.minimumRating:0.#}/10 이상, 최근 평가 {contract.minimumRatingSamples}건 이상이 필요합니다.";
            return false;
        }
        message = string.Empty;
        return true;
    }

    public bool CanRequestExpansion
    {
        get
        {
            if (IsMaxStage || IsConstructionPending || moneyManager == null || !moneyManager.CanAfford(GetNextExpansionCost())) return false;
            var contract = NextContract;
            string message;
            return contract == null || (TimeManager.Instance != null && MeetsContract(contract, out message));
        }
    }

    public bool CanDeliverDish => NextContract != null && !IsConstructionPending && DeliveredDishCount < RequiredDeliveryCount;

    public string GetExpansionDescription()
    {
        if (IsMaxStage) return "모든 가게 증축을 완료했습니다.";
        var contract = NextContract;
        if (contract == null) return $"다음 단계 공사비: {GetNextExpansionCost():N0}원";
        var text = new StringBuilder();
        text.AppendLine($"<b>{currentStage + 1}단계 · {contract.title}</b>");
        if (IsConstructionPending)
        {
            text.AppendLine("공사비 결제 완료 · 증축 공사 중");
            text.AppendLine("다음 게임 날짜가 시작되면 자동으로 완료됩니다.");
        }
        else
        {
            int cost = GetNextExpansionCost();
            text.AppendLine($"{Condition(moneyManager != null && moneyManager.CanAfford(cost))} 공사비  {cost:N0}원");
            string kind = contract.deliveryKind == ExpansionDeliveryKind.SpecificDish
                ? (contract.specificDish != null ? contract.specificDish.itemName : "지정 요리")
                : contract.deliveryKind == ExpansionDeliveryKind.DifferentMonsterDishes ? "서로 다른 몬스터 요리" : "요리";
            text.AppendLine($"{Condition(DeliveredDishCount >= RequiredDeliveryCount)} {kind} 납품  {DeliveredDishCount}/{RequiredDeliveryCount}접시 · {DishGradeUtility.GetName(contract.minimumGrade)} 이상");
            if (contract.minimumRating > 0f || contract.minimumRatingSamples > 0)
            {
                var rating = StoreRatingManager.Instance;
                float reputation = rating?.CurrentRating ?? 0f;
                int samples = rating?.RatedDishCount ?? 0;
                text.AppendLine($"{Condition(reputation >= contract.minimumRating)} 평판 {reputation:0.#}/{contract.minimumRating:0.#}");
                text.AppendLine($"{Condition(samples >= contract.minimumRatingSamples)} 평가 {samples}/{contract.minimumRatingSamples}건");
            }

        }
        if (contract.targetStage == 2)
            text.AppendLine("첫 증축 보상 · 테이블 2개까지 바로 배치");
        if (deliveredDishes.Count > 0)
        {
            text.Append("납품: ");
            for (int i = 0; i < deliveredDishes.Count; i++)
            {
                if (i > 0) text.Append(", ");
                var dish = expansionContracts.FindDish(deliveredDishes[i].itemId);
                text.Append(dish != null ? dish.itemName : "요리");
            }
        }
        return text.ToString();
    }

    internal string GetExpansionRequestHint()
    {
        if (IsMaxStage || IsConstructionPending) return string.Empty;
        var missing = new List<string>();
        int shortfall = GetNextExpansionCost() - (moneyManager != null ? moneyManager.CurrentMoney : 0);
        if (shortfall > 0) missing.Add($"공사비 {shortfall:N0}원 부족");
        var contract = NextContract;
        if (contract != null)
        {
            int dishes = RequiredDeliveryCount - DeliveredDishCount;
            if (dishes > 0) missing.Add($"요리 {dishes}접시 더 납품");
            var rating = StoreRatingManager.Instance;
            if (contract.minimumRating > 0f && (rating == null || rating.CurrentRating < contract.minimumRating))
                missing.Add($"평판 {contract.minimumRating:0.#} 필요");
            if (contract.minimumRatingSamples > 0 && (rating == null || rating.RatedDishCount < contract.minimumRatingSamples))
                missing.Add($"평가 {contract.minimumRatingSamples}건 필요");
            if (TimeManager.Instance == null) missing.Add("게임 날짜를 확인할 수 없음");
        }
        if (missing.Count > 0) return string.Join(" · ", missing);
        return contract?.targetStage == 2
            ? "다음 게임 날짜에 공사가 끝나고 테이블을 2개까지 바로 이용할 수 있어요."
            : "신청하면 다음 게임 날짜에 공사가 완료됩니다.";
    }

    private static string Condition(bool met) => met ? "<color=#44683B>[충족]</color>" : "<color=#894F32>[필요]</color>";

    private void CompleteConstructionOnNewDay()
    {
        if (!IsConstructionPending || constructionClock == null) return;
        if (constructionClock.CurrentYear == requestYear && (int)constructionClock.CurrentSeason == requestSeason &&
            constructionClock.CurrentMonth == requestMonth && constructionClock.CurrentDay == requestDay) return;
        int stage = pendingExpansionStage;
        LoadStage(stage, carryDesign: true);
        if (currentStage != stage) return;
        ResetExpansionProgress();
        if (stage == 2)
        {
            int reachable = 0;
            var seats = GetAvailableTableSlots();
            foreach (var seat in seats)
                if (PlacementMode == null || PlacementMode.IsSeatOpenForService(seat)) reachable++;
            GameSaveManager.Instance?.SetNotice($"첫 증축 완료 · 이용 가능한 좌석 {reachable}/{seats.Length}석 · 인테리어에서 서빙 동선을 확인하세요.");
        }
        StateChanged?.Invoke();
    }

    public ExpansionProgressSaveData CaptureExpansionProgress()
    {
        var data = new ExpansionProgressSaveData
        {
            targetStage = IsMaxStage ? 0 : currentStage + 1, pendingStage = pendingExpansionStage,
            requestYear = requestYear, requestSeason = requestSeason, requestMonth = requestMonth, requestDay = requestDay
        };
        foreach (var dish in deliveredDishes)
            data.delivered.Add(new ExpansionDeliveredDish { itemId = dish.itemId, grade = dish.grade });
        return data;
    }

    public bool CanRestoreExpansionProgress(ExpansionProgressSaveData data, int stage, int year, int season, int month, int day)
    {
        if (data == null) return true; // Existing saves predate construction contracts.
        int target = stage < stagePrefabs.Length ? stage + 1 : 0;
        if (data.delivered == null) return false;
        // Older JSON can deserialize the missing contract field into an empty record.
        if (data.targetStage == 0 && data.delivered.Count == 0 && data.pendingStage == 0 &&
            data.requestYear == 0 && data.requestSeason == 0 && data.requestMonth == 0 && data.requestDay == 0)
            return true;
        if (data.targetStage != target) return false;
        var contract = expansionContracts != null ? expansionContracts.Find(target) : null;
        if (contract == null) return data.delivered.Count == 0 && data.pendingStage == 0;
        if (data.delivered.Count > contract.dishCount) return false;
        var ids = new HashSet<int>();
        foreach (var dish in data.delivered)
        {
            if (dish == null || !expansionContracts.Accepts(contract, expansionContracts.FindDish(dish.itemId), dish.grade)) return false;
            if (!ids.Add(dish.itemId) && contract.deliveryKind == ExpansionDeliveryKind.DifferentMonsterDishes) return false;
        }
        if (data.pendingStage == 0) return data.requestYear == 0 && data.requestSeason == 0 && data.requestMonth == 0 && data.requestDay == 0;
        return data.pendingStage == target && data.delivered.Count >= DeliveryCount(contract) &&
            data.requestYear == year && data.requestSeason == season && data.requestMonth == month && data.requestDay == day;
    }

    public void RestoreExpansionProgress(ExpansionProgressSaveData data)
    {
        ResetExpansionProgress();
        if (data != null)
        {
            foreach (var dish in data.delivered)
                deliveredDishes.Add(new ExpansionDeliveredDish { itemId = dish.itemId, grade = dish.grade });
            pendingExpansionStage = data.pendingStage;
            requestYear = data.requestYear; requestSeason = data.requestSeason;
            requestMonth = data.requestMonth; requestDay = data.requestDay;
        }
        StateChanged?.Invoke();
    }
}
