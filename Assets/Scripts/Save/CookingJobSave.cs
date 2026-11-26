using System;
using System.Collections.Generic;
using UnityEngine;

internal interface ICookingJobStation
{
    bool SupportsBackgroundCooking { get; }
    ItemProcessType JobProcess { get; }
    bool HasPendingWork { get; }
    Item PendingOutput { get; }
    CookingRecipe PendingRecipe { get; }
    bool HasCompletedOutput { get; }
    float InteractionDistance { get; }
    void ClearLegacyUiForTestCopy();
    SavedCookingJob CaptureCookingJob(SaveAssetCatalog catalog);
    void RestoreCookingJob(SavedCookingJob job, SaveAssetCatalog catalog);
}

[Serializable]
public sealed class SavedCookingJob
{
    public string path;
    public SavedItem ingredient;
    public SavedItem result;
    public string recipeId;
    public float progress, duration, timingBonus;
    public bool complete, successful;
    // Completed jobs in older saves already granted progression and have no stored roll.
    public DishGrade uncollectedGradeRoll;
    public int requiredActions, completedActions, successfulActions, failedActions;
    public float waterDuration, waterElapsed;

    internal static SavedCookingJob Pack(SaveAssetCatalog catalog, Item source, DishGrade sourceGrade, int sourceAdjustment,
        Item output, DishGrade outputGrade, int outputAdjustment, CookingRecipe recipe)
    {
        return new SavedCookingJob
        {
            ingredient = new SavedItem { hasItem = true, id = catalog.GetId(source), grade = sourceGrade, adjustment = sourceAdjustment },
            result = new SavedItem { hasItem = true, id = catalog.GetId(output), grade = outputGrade, adjustment = outputAdjustment },
            recipeId = recipe != null ? recipe.RecipeId : null
        };
    }

    internal CookingRecipe ResolveRecipe()
    {
        CookingRecipe recipe = null;
        if (!string.IsNullOrEmpty(recipeId))
            RecipeBookManager.Instance?.Database?.TryGetRecipe(recipeId, out recipe);
        return recipe;
    }
}

public sealed partial class GameSaveManager
{
    private Dictionary<string, ICookingJobStation> CookingStationRegistry()
    {
        var stations = new Dictionary<string, ICookingJobStation>();
        RegisterCookingStations<TimedCookingStation>(stations);
        RegisterCookingStations<Stove>(stations);
        RegisterCookingStations<SliceUI>(stations);
        return stations;
    }

    private void RegisterCookingStations<T>(Dictionary<string, ICookingJobStation> stations)
        where T : MonoBehaviour, ICookingJobStation
    {
        foreach (var station in FindObjectsByType<T>(FindObjectsInactive.Include))
            if (station.SupportsBackgroundCooking &&
                !(StoreExpansionManager.Instance?.IsTestCookingToolHierarchy(station.transform) ?? false))
                stations.Add(ObjectPath(station.transform), station);
    }

    private List<SavedCookingJob> CaptureCookingJobs()
    {
        var jobs = new List<SavedCookingJob>();
        foreach (var station in CookingStationRegistry())
        {
            var job = station.Value.CaptureCookingJob(itemCatalog);
            if (job == null) continue;
            job.path = station.Key;
            jobs.Add(job);
        }
        foreach (var tool in StoreExpansionManager.Instance.TestCookingTools)
        {
            var job = tool.Placed ? CaptureTestCookingJob(tool.Station) : tool.PackedJob;
            if (job == null) continue;
            job.path = tool.SaveKey;
            jobs.Add(job);
        }
        return jobs;
    }

    internal SavedCookingJob CaptureTestCookingJob(ICookingJobStation station) => station.CaptureCookingJob(itemCatalog);
    internal void RestoreTestCookingJob(ICookingJobStation station, SavedCookingJob job) => station.RestoreCookingJob(job, itemCatalog);

    private void ValidateCookingJobs(List<SavedCookingJob> jobs, List<SavedTestCookingTool> testTools)
    {
        if (jobs == null || jobs.Count == 0) return;
        var stations = new Dictionary<string, ItemProcessType>();
        foreach (var station in CookingStationRegistry())
            stations.Add(station.Key, station.Value.JobProcess);
        if (testTools != null)
            foreach (var tool in testTools)
                if (StoreExpansionManager.Instance.TryGetSavedTestToolProcess(tool.id, out var processType))
                    stations.Add(StoreTestCookingTool.Key(tool.id), processType);
        foreach (var job in jobs)
        {
            Require(job != null && !string.IsNullOrEmpty(job.path), "저장된 조리 도구가 없습니다.");
            Require(stations.Remove(job.path, out var process), "저장된 조리 도구를 찾을 수 없거나 중복됩니다.");
            ValidateItem(job.ingredient);
            ValidateItem(job.result);
            Require(job.ingredient.count == 1 && job.result.count == 1 &&
                (!job.successful || job.complete) && (string.IsNullOrEmpty(job.recipeId) || job.ResolveRecipe() != null),
                "저장된 조리 재료 또는 레시피가 올바르지 않습니다.");
            Require(job.uncollectedGradeRoll == DishGrade.None ||
                (job.complete && job.uncollectedGradeRoll >= DishGrade.Failed && job.uncollectedGradeRoll <= DishGrade.Best &&
                    itemCatalog.Resolve(job.result.id)?.itemType == ItemType.Dish), "저장된 조리 등급이 올바르지 않습니다.");
            Require(IsValidCookingJobProgress(job, process), "저장된 조리 진행도가 올바르지 않습니다.");
        }
    }

    private static bool IsValidCookingJobProgress(SavedCookingJob job, ItemProcessType process)
    {
        if (process == ItemProcessType.Slice)
            return job.requiredActions > 0 && job.completedActions >= 0 &&
                (job.complete ? job.completedActions == job.requiredActions : job.completedActions < job.requiredActions);

        if (!Finite(job.progress) || job.progress < 0 || job.progress > 1 || (!job.complete && job.progress >= 1) ||
            !Finite(job.duration) || job.duration <= 0 || !Finite(job.timingBonus) || job.timingBonus < 0)
            return false;
        if (process == ItemProcessType.Stove) return job.timingBonus <= 20;
        if (job.timingBonus > 0.12f || job.successfulActions < 0 || job.failedActions < 0) return false;
        if (process == ItemProcessType.Fry)
            return job.requiredActions >= 1 && job.requiredActions <= 6 &&
                job.completedActions >= 0 && job.completedActions <= job.requiredActions;
        if (process == ItemProcessType.Boil)
            return Finite(job.waterDuration) && job.waterDuration > 0 && Finite(job.waterElapsed) &&
                job.waterElapsed >= 0 && job.waterElapsed <= job.waterDuration;
        return true;
    }

    private void RestoreCookingJobs(List<SavedCookingJob> jobs)
    {
        if (jobs == null || jobs.Count == 0) return;
        var stations = CookingStationRegistry();
        var packed = new Dictionary<string, StoreTestCookingTool>();
        foreach (var tool in StoreExpansionManager.Instance.TestCookingTools)
        {
            if (tool.Placed) stations.Add(tool.SaveKey, tool.Station);
            else packed.Add(tool.SaveKey, tool);
        }
        foreach (var job in jobs)
        {
            if (packed.TryGetValue(job.path, out var tool)) tool.PackedJob = job;
            else stations[job.path].RestoreCookingJob(job, itemCatalog);
        }
    }
}
