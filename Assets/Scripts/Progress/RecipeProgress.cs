using System;
using System.Collections.Generic;
using Interfaces;
using Items.Core;

namespace Progress
{
    // A recipe is in the book once any of its ingredients is revealed; the others are covered on its page.
    public sealed class RecipeProgress : IRecipeProgress
    {
        private const int Nothing = 0;
        private const int Everything = ~0;

        // One bit per ingredient slot of the plate. Plates that never changed are not stored.
        private readonly Dictionary<SoPlate, int> _revealed = new();

        public event Action Changed;

        public bool IsInBook(SoPlate plate) => RevealedOf(plate) != Nothing;

        public bool IsIngredientRevealed(SoPlate plate, int ingredientIndex) =>
            (RevealedOf(plate) & (1 << ingredientIndex)) != 0;

        public bool Reveal(SoPlate plate) => plate.IsRecipe && SetRevealed(plate, Everything);

        public bool RevealIngredient(SoPlate plate, int ingredientIndex) =>
            plate.HasIngredient(ingredientIndex) &&
            SetRevealed(plate, RevealedOf(plate) | (1 << ingredientIndex));

        public bool Hide(SoPlate plate) => SetRevealed(plate, Nothing);

        private int RevealedOf(SoPlate plate)
        {
            if (_revealed.TryGetValue(plate, out int revealed)) return revealed;
            return plate.KnownAtStart ? Everything : Nothing;
        }

        private bool SetRevealed(SoPlate plate, int revealed)
        {
            if (RevealedOf(plate) == revealed) return false;

            _revealed[plate] = revealed;
            Changed?.Invoke();
            return true;
        }
    }
}
