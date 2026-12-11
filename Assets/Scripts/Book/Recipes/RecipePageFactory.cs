using System.Collections.Generic;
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

        public IReadOnlyList<BookPage> CreatePages(RectTransform parent)
        {
            var pages = new List<BookPage>();
            var added = new HashSet<SoPlate>();

            foreach (var planet in planets.Planets)
            {
                if (planet == null) continue;
                foreach (var plate in planet.Plates)
                {
                    if (plate == null || !plate.IsRecipe || !added.Add(plate)) continue;
                    pages.Add(CreatePage(plate, parent));
                }
            }

            return pages;
        }

        private BookPage CreatePage(SoPlate plate, RectTransform parent)
        {
            var view = Instantiate(pageTemplate, parent);
            view.name = $"Recipe {plate.name}";
            view.Show(plate, planets);
            return view.GetComponent<BookPage>();
        }
    }
}
