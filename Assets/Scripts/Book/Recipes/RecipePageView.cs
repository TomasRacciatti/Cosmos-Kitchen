using Interfaces;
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

        private BookPage _page;

        // Pages are made inside an inactive container, so Awake may not have run yet: cache lazily.
        public BookPage Page => _page ? _page : _page = GetComponent<BookPage>();

        public void Show(SoPlate plate, SoPlanetCatalog planets, IRecipeProgress progress)
        {
            recipeName.text = plate.ItemName;

            int usedRows = 0;
            for (int i = 0; i < plate.IngredientsProcess.Length; i++)
            {
                if (!plate.HasIngredient(i)) continue;
                if (usedRows == ingredientRows.Length)
                {
                    Debug.LogWarning($"[RecipePageView] {plate.name} has more ingredients than the page has rows.", plate);
                    break;
                }

                var ingredient = plate.IngredientsProcess[i];
                planets.TryGetOrigin(ingredient.baseItem, out var origin);
                ingredientRows[usedRows++].Show(ingredient, origin, textFormat, progress.IsIngredientRevealed(plate, i));
            }

            for (int i = usedRows; i < ingredientRows.Length; i++)
                ingredientRows[i].Hide();
        }
    }
}
