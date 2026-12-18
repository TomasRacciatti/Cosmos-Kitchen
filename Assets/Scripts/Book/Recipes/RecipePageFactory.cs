using System.Collections.Generic;
using Interfaces;
using Items.Core;
using Planets;
using UnityEngine;

namespace Book.Recipes
{
    public readonly struct RecipeChapter
    {
        public readonly SoPlanet Planet;
        public readonly IReadOnlyList<BookPage> Pages;

        public RecipeChapter(SoPlanet planet, IReadOnlyList<BookPage> pages)
        {
            Planet = planet;
            Pages = pages;
        }
    }

    public class RecipePageFactory : MonoBehaviour
    {
        [SerializeField, Tooltip("Its planets' plates become the recipe pages, in order.")]
        private SoPlanetCatalog planets;
        [SerializeField, Tooltip("Recipe page prefab. One copy is made per recipe.")]
        private RecipePageView pageTemplate;

        private readonly Dictionary<SoPlate, RecipePageView> _views = new();

        // One chapter per planet that has at least one recipe in the book.
        public IReadOnlyList<RecipeChapter> GetChapters(IRecipeProgress progress, RectTransform parentForNewPages)
        {
            var chapters = new List<RecipeChapter>();
            var added = new HashSet<SoPlate>();

            foreach (var planet in planets.Planets)
            {
                if (planet == null) continue;

                List<BookPage> pages = null;
                foreach (var plate in planet.Plates)
                {
                    if (plate == null || !plate.IsRecipe || !progress.IsInBook(plate) || !added.Add(plate)) continue;

                    var view = GetView(plate, parentForNewPages);
                    view.Show(plate, planets, progress);
                    (pages ??= new List<BookPage>()).Add(view.Page);
                }

                if (pages != null) chapters.Add(new RecipeChapter(planet, pages));
            }

            return chapters;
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
