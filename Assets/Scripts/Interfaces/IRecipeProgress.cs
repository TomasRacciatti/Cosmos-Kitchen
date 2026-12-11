using System;
using Items.Core;

namespace Interfaces
{
    public interface IRecipeProgress
    {
        bool IsInBook(SoPlate plate);

        bool IsIngredientRevealed(SoPlate plate, int ingredientIndex);

        event Action Changed;
    }
}
