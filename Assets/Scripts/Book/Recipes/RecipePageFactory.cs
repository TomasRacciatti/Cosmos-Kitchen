using System.Collections.Generic;
using Interfaces;
using Items.Core;
using Planets;
using UnityEngine;

namespace Book.Recipes
{
    public class RecipePageFactory : MonoBehaviour
    {
        [SerializeField, Tooltip("Its planets' plates become the recipe pages, in order.")]
        private SoPlanetCatalog planets;
        [SerializeField, Tooltip("Recipe page prefab. One copy is made per recipe.")]
        private RecipePageView pageTemplate;

        private readonly Dictionary<SoPlate, RecipePageView> _views = new();

        public IReadOnlyList<BookPage> GetPages(IRecipeProgress progress, RectTransform parentForNewPages)
        {
            var pages = new List<BookPage>();
            var added = new HashSet<SoPlate>();

            foreach (var planet in planets.Planets)
            {
                if (planet == null) continue;
                foreach (var plate in planet.Plates)
                {
                    if (plate == null || !plate.IsRecipe || !progress.IsInBook(plate) || !added.Add(plate)) continue;

                    var view = GetView(plate, parentForNewPages);
                    view.Show(plate, planets, progress);
                    pages.Add(view.Page);
                }
            }

            return pages;
        }

        private RecipePageView GetView(SoPlate plate, RectTransform parentForNewPages)
        {
            if (_views.TryGetValue(plate, out var view)) return view;

            view = Instantiate(pageTemplate, parentForNewPages);
            view.name = $"Recipe {plate.name}";
            _views.Add(plate, view);
            return view;
        }
    }
}
