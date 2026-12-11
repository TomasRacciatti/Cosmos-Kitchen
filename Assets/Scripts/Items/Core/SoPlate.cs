using System;
using Stations.Serving;
using Cooking;
using UnityEngine;

namespace Items.Core
{
    [CreateAssetMenu(menuName = "ScriptableObject/Items/Plate", fileName = "Plate")]
    public sealed class SoPlate : SoItem
    {
        [Header("Required Ingredients")]
        [SerializeField] private IngredientProcessRecipe[] ingredientProcess = new IngredientProcessRecipe[3];
        [Header("Recipe Book")]
        [SerializeField, Tooltip("On: the whole recipe is in the book from the start. Off: it stays out of the book until it is revealed.")]
        private bool knownAtStart = true;

        public IngredientProcessRecipe[] IngredientsProcess => ingredientProcess;
        public bool KnownAtStart => knownAtStart;

        // The garbage plate is an SoPlate with every ingredient slot empty.
        public bool IsRecipe
        {
            get
            {
                for (int i = 0; i < ingredientProcess.Length; i++)
                    if (HasIngredient(i)) return true;
                return false;
            }
        }

        public bool HasIngredient(int index) =>
            index >= 0 && index < ingredientProcess.Length &&
            ingredientProcess[index] != null && ingredientProcess[index].baseItem != null;
    }
}
