using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public struct SavedTestCookingTool
{
    public int id;
    public Vector3 position;
    public bool packed;
}

internal sealed class StoreTestCookingTool
{
    internal readonly int Id;
    internal readonly Transform Root;
    internal readonly Component Component;
    internal readonly ICookingJobStation Station;
    internal readonly Collider2D Interaction;
    internal bool Placed;
    internal SavedCookingJob PackedJob;

    internal int ToolIndex => Id / StoreExpansionManager.TestCopiesPerTool;
    internal string SaveKey => Key(Id);
    internal static string Key(int id) => "TestCookingTool/" + id;

    internal StoreTestCookingTool(int id, Transform root, Component component, ICookingJobStation station, Collider2D interaction)
    {
        Id = id;
        Root = root;
        Component = component;
        Station = station;
        Interaction = interaction;
    }
}

public partial class StoreExpansionManager
{
    // 기존 저장의 ID 간격(종류당 4칸)과 조리 작업 키를 유지한다. 첫 기기는 씬 오브젝트다.
    public int CookingToolLimit => Mathf.Clamp(currentStage, 1, 4);

    public int OwnedCookingTools(int index)
    {
        int count = IsCookingToolPurchased(index) ? 1 : 0;
        foreach (var tool in testTools.Values)
            if (tool.ToolIndex == index) count++;
        return count;
    }

    internal static int ToolBaseCost(int price, int owned) => owned switch
    {
        0 => price, 1 => (price * 3 + 1) / 2, 2 => (price * 5 + 1) / 2, 3 => price * 4, _ => 0
    };

    internal bool AdditionalToolQuote(int index, out int cost, out string reason)
    {
        cost = 0;
        if (!IsCookingToolPurchased(index)) { reason = "첫 설비 구매 필요"; return false; }
        int count = OwnedCookingTools(index);
        if (count >= CookingToolLimit)
        {
            reason = CookingToolLimit == 4 ? "최대 보유" : $"{CookingToolLimit + 1}단계 증축 필요";
            return false;
        }
        reason = GetCookingToolPurchaseRequirements(index);
        if (!string.IsNullOrEmpty(reason)) return false;
        if (!HasTestCookingToolTemplate(index)) { reason = "배치 정보 없음"; return false; }
        cost = Quote(ToolBaseCost(GetCookingTool(index).Price, count), StorePurchaseKind.CookingTool);
        return cost > 0;
    }

    private bool purchasingCopy;
    public bool TryPurchaseExtraCookingTool(int index, out string message)
    {
        if (!AdditionalToolQuote(index, out int cost, out message) || purchasingCopy) return false;
        var source = GetCookingTool(index);
        int owned = OwnedCookingTools(index);
        int id = index * TestCopiesPerTool;
        while (testTools.ContainsKey(id)) id++;
        purchasingCopy = true;
        try
        {
            if (moneyManager == null || !moneyManager.CanAfford(cost))
            { message = $"소지금이 부족합니다. {cost:N0}원이 필요합니다."; return false; }
            var copy = CreateTestCookingTool(id, source.ToolRoot.transform.position);
            if (!moneyManager.TrySpendMoney(cost))
            {
                testTools.Remove(id);
                Destroy(copy.Root.gameObject);
                message = "구매를 완료할 수 없습니다.";
                return false;
            }
            PlayerProgression.Current?.Skills?.PurchaseCompleted(ToolBaseCost(source.Price, owned), StorePurchaseKind.CookingTool);
            message = $"{source.DisplayName} {owned + 1}대째 구매 완료 · 인테리어의 조리 도구 탭에서 배치하세요.";
            StateChanged?.Invoke();
            return true;
        }
        finally { purchasingCopy = false; }
    }

    internal const int TestCopiesPerTool = 4;

    private Transform testTemplatesRoot;
    private Transform testToolsRoot;
    private Transform[] testToolTemplates;
    private readonly SortedDictionary<int, StoreTestCookingTool> testTools = new SortedDictionary<int, StoreTestCookingTool>();

    internal IEnumerable<StoreTestCookingTool> TestCookingTools => testTools.Values;
    private bool HasTestCookingToolTemplate(int index) =>
        testToolTemplates != null && index >= 0 && index < testToolTemplates.Length && testToolTemplates[index] != null;

    private void CaptureTestCookingToolTemplates()
    {
        if (!CookingStationIndicator.UseWorldControls || CookingToolCount == 0) return;

        testTemplatesRoot = new GameObject("Test Cooking Tool Templates").transform;
        testTemplatesRoot.SetParent(transform, false);
        testTemplatesRoot.gameObject.SetActive(false);
        testToolsRoot = new GameObject("Test Cooking Tools").transform;
        testToolsRoot.SetParent(transform, false);

        testToolTemplates = new Transform[CookingToolCount];
        for (int index = 0; index < CookingToolCount; index++)
        {
            var source = GetCookingTool(index)?.ToolRoot;
            if (source == null) continue;

            // Copy the scene configuration before purchased stations initialize and add their runtime visuals.
            var template = Instantiate(source.transform, testTemplatesRoot, false);
            if (TablePlacementMode.TryGetStation(template, out _, out var station, out _, includeInactive: true))
            {
                station.ClearLegacyUiForTestCopy();
                template.localScale = source.transform.lossyScale;
                template.localRotation = source.transform.rotation;
                testToolTemplates[index] = template;
            }
            else Destroy(template.gameObject);
        }
    }

    internal bool IsTestCookingToolHierarchy(Transform candidate) =>
        (testTemplatesRoot != null && candidate.IsChildOf(testTemplatesRoot)) ||
        (testToolsRoot != null && candidate.IsChildOf(testToolsRoot));

    internal int GetTestCookingToolIndex(Transform candidate)
    {
        if (testToolsRoot == null || !candidate.IsChildOf(testToolsRoot)) return -1;
        foreach (var tool in testTools.Values)
            if (candidate.IsChildOf(tool.Root)) return tool.ToolIndex;
        return -1;
    }

    private StoreTestCookingTool CreateTestCookingTool(int id, Vector3 position)
    {
        var template = testToolTemplates[id / TestCopiesPerTool];
        // The parent stays inactive until the clone has its final name and position.
        var root = Instantiate(template, testTemplatesRoot, false);
        root.gameObject.SetActive(false);
        root.SetParent(testToolsRoot, false);
        root.name = $"{template.name} Copy {id}";
        root.position = position;
        TablePlacementMode.TryGetStation(root, out var component, out var station, out var interaction, includeInactive: true);
        var tool = new StoreTestCookingTool(id, root, component, station, interaction);
        testTools.Add(id, tool);
        return tool;
    }

    internal void PackCookingTool(StoreTestCookingTool tool)
    {
        // 회수는 보관으로 처리한다. 구매 수량과 다음 가격은 그대로 유지된다.
        tool.Placed = false;
        tool.Root.gameObject.SetActive(false);
    }

    private List<StoreTestCookingTool> PackTestCookingTools()
    {
        if (testTools.Count == 0) return null;
        var packed = new List<StoreTestCookingTool>();
        foreach (var tool in testTools.Values)
        {
            if (!tool.Placed) continue;
            tool.PackedJob = GameSaveManager.Instance?.CaptureTestCookingJob(tool.Station);
            tool.Placed = false;
            tool.Root.gameObject.SetActive(false);
            packed.Add(tool);
        }
        return packed;
    }

    internal void FinishTestCookingToolPlacement(StoreTestCookingTool tool)
    {
        tool.Placed = true;
        tool.Root.gameObject.SetActive(true);
        if (tool.PackedJob == null) return;
        GameSaveManager.Instance.RestoreTestCookingJob(tool.Station, tool.PackedJob);
        tool.PackedJob = null;
    }

    internal List<SavedTestCookingTool> CaptureTestCookingTools()
    {
        if (testTools.Count == 0) return null;
        var saved = new List<SavedTestCookingTool>(testTools.Count);
        foreach (var tool in testTools.Values)
            saved.Add(new SavedTestCookingTool { id = tool.Id, position = tool.Root.position, packed = !tool.Placed });
        return saved;
    }

    internal bool TryGetSavedTestToolProcess(int id, out ItemProcessType process)
    {
        process = default;
        if (id < 0 || !HasTestCookingToolTemplate(id / TestCopiesPerTool) ||
            !TablePlacementMode.TryGetStation(testToolTemplates[id / TestCopiesPerTool], out _, out var station, out _, includeInactive: true))
            return false;
        process = station.JobProcess;
        return true;
    }

    internal bool CanRestoreTestCookingTools(List<SavedTestCookingTool> saved)
    {
        if (saved == null) return true;
        var ids = new HashSet<int>();
        foreach (var entry in saved)
            if (!TryGetSavedTestToolProcess(entry.id, out _) || !ids.Add(entry.id) ||
                !float.IsFinite(entry.position.x) || !float.IsFinite(entry.position.y) || !float.IsFinite(entry.position.z))
                return false;
        return true;
    }

    internal void RestoreTestCookingTools(List<SavedTestCookingTool> saved)
    {
        foreach (var tool in testTools.Values)
        {
            tool.Root.gameObject.SetActive(false);
            Destroy(tool.Root.gameObject);
        }
        testTools.Clear();
        if (saved == null) return;
        foreach (var entry in saved)
        {
            var tool = CreateTestCookingTool(entry.id, entry.position);
            if (!entry.packed) FinishTestCookingToolPlacement(tool);
        }
        Physics2D.SyncTransforms();
    }
}
