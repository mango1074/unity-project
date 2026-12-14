using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Management/Store Rank Catalog")]
public sealed class StoreRankCatalog : ScriptableObject
{
    [Serializable]
    internal sealed class Rank
    {
        [SerializeField] internal string title;
        [Min(0)] [SerializeField] internal int sales, varieties, days, rushServes, highMonsterVarieties;
        [Min(0)] [SerializeField] internal int bossDishVarieties;
        [Range(0f, 10f)] [SerializeField] internal float rating;
        [Range(0, StoreStaff.MaximumEmployees)] [SerializeField] internal int staffLimit;
        [SerializeField] internal bool staffServing;
        [SerializeField] internal int[] toolIndices = Array.Empty<int>();
        [SerializeField] internal CookingRecipe[] recipes = Array.Empty<CookingRecipe>();
    }

    [SerializeField] private Rank[] ranks = Array.Empty<Rank>();
    internal IReadOnlyList<Rank> Ranks => ranks;

    internal static StoreRankCatalog Load() => Resources.Load<StoreRankCatalog>("StoreRankCatalog");

    internal int RequiredRankForTool(int index)
    {
        for (int i = 0; i < ranks.Length; i++)
            if (Array.IndexOf(ranks[i].toolIndices, index) >= 0) return i;
        return 0;
    }
}
