using Items.Core;
using Planets;
using TMPro;
using UnityEngine;

namespace Book.Recipes
{
    [RequireComponent(typeof(BookPage))]
    public class RecipePageView : MonoBehaviour
    {
        [SerializeField] private TMP_Text recipeName;
        [SerializeField, Tooltip("From top to bottom. Rows the recipe doesn't need are hidden.")]
        private RecipeIngredientRow[] ingredientRows;
        [SerializeField] private RecipeTextFormat textFormat;

        public void Show(SoPlate plate, SoPlanetCatalog planets)
        {
            recipeName.text = plate.ItemName;

            int usedRows = 0;
            foreach (var ingredient in plate.IngredientsProcess)
            {
                if (ingredient == null || ingredient.baseItem == null) continue;
                if (usedRows == ingredientRows.Length)
                {
                    Debug.LogWarning($"[RecipePageView] {plate.name} has more ingredients than the page has rows.", plate);
                    break;
                }

                planets.TryGetOrigin(ingredient.baseItem, out var origin);
                ingredientRows[usedRows++].Show(ingredient, origin, textFormat);
            }

            for (int i = usedRows; i < ingredientRows.Length; i++)
                ingredientRows[i].Hide();
        }
    }
}
