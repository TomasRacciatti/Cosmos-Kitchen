using System.Collections.Generic;
using System.Linq;
using Items.Core;
using Planets;
using UnityEditor;
using UnityEngine;

// Warns about recipes the book would silently leave out, every time the game is played from the editor.
[InitializeOnLoad]
public static class RecipeBookCheck
{
    static RecipeBookCheck()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) Check();
        };
    }

    [MenuItem("Custom Tools/Check Recipe Book")]
    private static void CheckFromMenu()
    {
        if (Check()) Debug.Log("[Recipe Book] Every recipe is in the book.");
    }

    private static bool Check()
    {
        var catalog = LoadAll<SoPlanetCatalog>().FirstOrDefault();
        if (catalog == null)
        {
            Debug.LogWarning("[Recipe Book] There is no Planet Catalog asset (Create > ScriptableObject > Planet Catalog).");
            return false;
        }

        bool allGood = true;

        foreach (var planet in LoadAll<SoPlanet>().Except(catalog.Planets))
            Warn($"Planet '{planet.name}' is not in '{catalog.name}', so its recipes are not in the book.", planet);

        var platesInBook = new HashSet<SoPlate>(catalog.Planets.Where(planet => planet != null).SelectMany(planet => planet.Plates));

        foreach (var plate in LoadAll<SoPlate>().Where(plate => plate.IsRecipe))
        {
            if (!platesInBook.Contains(plate))
            {
                Warn($"Plate '{plate.name}' is not in any planet's Plates list, so it is not in the book.", plate);
                continue;
            }

            foreach (var ingredient in plate.IngredientsProcess)
            {
                if (ingredient == null || ingredient.baseItem == null) continue;
                if (!catalog.TryGetOrigin(ingredient.baseItem, out _))
                    Warn($"'{ingredient.baseItem.name}' (used by '{plate.name}') is not in any planet's Ingredients list, so its page shows no origin.", ingredient.baseItem);
            }
        }

        return allGood;

        void Warn(string message, Object context)
        {
            allGood = false;
            Debug.LogWarning($"[Recipe Book] {message}", context);
        }
    }

    private static IEnumerable<T> LoadAll<T>() where T : Object =>
        AssetDatabase.FindAssets($"t:{typeof(T).Name}")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<T>);
}
