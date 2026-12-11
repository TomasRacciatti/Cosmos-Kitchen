using System.Collections.Generic;
using Items.Core;
using UnityEngine;

namespace Planets
{
    [CreateAssetMenu(menuName = "ScriptableObject/Planet Catalog", fileName = "PlanetCatalog")]
    public class SoPlanetCatalog : ScriptableObject
    {
        [SerializeField, Tooltip("Every planet of the game, in order. The recipe book follows this order.")]
        private SoPlanet[] planets;

        public IReadOnlyList<SoPlanet> Planets => planets;

        public bool TryGetOrigin(SoItem ingredient, out SoPlanet origin)
        {
            foreach (var planet in planets)
            {
                if (planet == null) continue;
                foreach (var planetIngredient in planet.Ingredients)
                {
                    if (planetIngredient != ingredient) continue;
                    origin = planet;
                    return true;
                }
            }

            origin = null;
            return false;
        }
    }
}
