using System.Collections.Generic;
using Cooking;
using Planets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Book.Recipes
{
    public class RecipeIngredientRow : MonoBehaviour
    {
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text originLine;
        [SerializeField, Tooltip("Line of the first step. It is copied, next to itself, for the other steps.")]
        private TMP_Text stepLine;
        [SerializeField, Tooltip("Art that hides this row while its ingredient is not revealed. Must be the last child, so it draws on top.")]
        private GameObject cover;

        private readonly List<TMP_Text> _stepLines = new();

        public void Show(IngredientProcessRecipe ingredient, SoPlanet origin, RecipeTextFormat format, bool revealed)
        {
            gameObject.SetActive(true);

            if (cover) cover.SetActive(!revealed);
            else if (!revealed) Debug.LogWarning("[RecipeIngredientRow] This row should be covered, but it has no Cover.", this);

            var visualSet = ingredient.baseItem.VisualSet;
            icon.sprite = visualSet != null ? visualSet.DefaultSprite : null;
            icon.enabled = icon.sprite != null;

            originLine.gameObject.SetActive(origin != null);
            if (origin != null) originLine.text = format.Origin(origin);

            ShowSteps(ingredient.steps, format);
        }

        public void Hide() => gameObject.SetActive(false);

        private void ShowSteps(List<ProcessStepReq> steps, RecipeTextFormat format)
        {
            if (_stepLines.Count == 0) _stepLines.Add(stepLine);
            while (_stepLines.Count < steps.Count)
                _stepLines.Add(Instantiate(stepLine, stepLine.transform.parent));

            for (int i = 0; i < _stepLines.Count; i++)
            {
                bool used = i < steps.Count;
                _stepLines[i].gameObject.SetActive(used);
                if (used) _stepLines[i].text = format.Step(steps[i]);
            }
        }
    }
}
