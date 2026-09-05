using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "Recipe Database", menuName = "Cooking/Recipe Database")]
public class RecipeDatabase : ScriptableObject
{
    [SerializeField] private List<CookingRecipe> recipes = new List<CookingRecipe>();

    public IReadOnlyList<CookingRecipe> Recipes => recipes;

    public bool TryGetRecipe(string recipeId, out CookingRecipe recipe)
    {
        recipe = null;

        if (string.IsNullOrWhiteSpace(recipeId))
        {
            return false;
        }

        for (int i = 0; i < recipes.Count; i++)
        {
            CookingRecipe candidate = recipes[i];

            if (candidate != null && candidate.RecipeId == recipeId)
            {
                recipe = candidate;
                return true;
            }
        }

        return false;
    }
}
