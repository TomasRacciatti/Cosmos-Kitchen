using System;
using Cooking;
using Planets;
using UnityEngine;

namespace Book.Recipes
{
    [Serializable]
    public class RecipeTextFormat
    {
        [Serializable]
        private struct MethodName
        {
            public CookingMethod method;
            public string displayName;
        }

        [SerializeField, Tooltip("{0} = planet name.")]
        private string origin = "Origin: <b>{0}</b>";
        [SerializeField, Tooltip("Step without a number of turns. {0} = cooking method.")]
        private string step = "<b>{0}</b>";
        [SerializeField, Tooltip("Step that takes one turn. {0} = cooking method, {1} = turns.")]
        private string stepOneTurn = "<b>{0}</b> for <b>{1}</b> turn";
        [SerializeField, Tooltip("Step that takes several turns. {0} = cooking method, {1} = turns.")]
        private string stepManyTurns = "<b>{0}</b> for <b>{1}</b> turns";
        [SerializeField, Tooltip("Optional. Methods not listed here use their name in code (Boil, Fry, Roast, Blend, Chop).")]
        private MethodName[] methodNames;

        public string Origin(SoPlanet planet) => string.Format(origin, planet.DisplayName);

        public string Step(ProcessStepReq requirement)
        {
            string method = NameOf(requirement.method);
            // Food gains one doneness level per turn cooked, so the target level is also the number of turns.
            int turns = requirement.useDoneness ? (int)requirement.targetDoneness : 0;

            if (turns <= 0) return string.Format(step, method);
            return string.Format(turns == 1 ? stepOneTurn : stepManyTurns, method, turns);
        }

        private string NameOf(CookingMethod method)
        {
            if (methodNames != null)
                foreach (var entry in methodNames)
                    if (entry.method == method) return entry.displayName;
            return method.ToString();
        }
    }
}
