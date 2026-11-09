using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(menuName = "Cooking/Recipe Ingredient Sources")]
public sealed class RecipeIngredientSources : ScriptableObject
{
    [Serializable]
    private struct GatherSource
    {
        public Item item;
        public string location;
    }

    [Serializable]
    private struct DropSource
    {
        public EnemyData enemy;
        public string location;
    }

    [SerializeField] private GatherSource[] gathering = Array.Empty<GatherSource>();
    [SerializeField] private DropSource[] drops = Array.Empty<DropSource>();

    internal List<string> GetLocations(Item item)
    {
        var locations = new List<string>();
        foreach (var source in gathering)
            if (source.item == item && !string.IsNullOrWhiteSpace(source.location) && !locations.Contains(source.location))
                locations.Add(source.location);

        foreach (var source in drops)
        {
            if (source.enemy == null || source.enemy.deathDrops == null ||
                string.IsNullOrWhiteSpace(source.location) || locations.Contains(source.location)) continue;

            foreach (var drop in source.enemy.deathDrops)
            {
                if (drop == null || drop.item != item || drop.chancePercent <= 0) continue;
                locations.Add(source.location);
                break;
            }
        }
        return locations;
    }
}
