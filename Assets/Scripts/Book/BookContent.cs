using System;
using System.Collections.Generic;
using Book.Recipes;
using Interfaces;
using Managers;
using UnityEngine;

namespace Book
{
    public class BookContent : MonoBehaviour
    {
        [SerializeField, Tooltip("Hand-made pages in reading order. The first one is shown on the right page when the book opens.")]
        private BookPage[] handmadePages;
        [SerializeField, Tooltip("Makes the recipe pages, placed after the hand-made ones.")]
        private RecipePageFactory recipePages;
        [SerializeField, Tooltip("Optional hand-made pages placed after the recipes.")]
        private BookPage[] closingPages;
        [SerializeField, Tooltip("Container holding the pages that are not shown. It is turned off on play.")]
        private RectTransform storage;

        private readonly List<BookPage> _pages = new();
        private IRecipeProgress _recipeProgress;

        // Null entries are blank pages inserted to put a page on the side it was drawn for.
        public IReadOnlyList<BookPage> Pages => _pages;

        public event Action Changed;

        public static PageSide SideOf(int pageIndex) => pageIndex % 2 == 0 ? PageSide.Right : PageSide.Left;

        private void Awake() => storage.gameObject.SetActive(false);

        // Not in Awake: the GameManager may wake up after the book.
        private void Start()
        {
            _recipeProgress = GameManager.Recipes;
            _recipeProgress.Changed += Rebuild;
            Rebuild();
        }

        // The progress outlives the scene; the book doesn't.
        private void OnDestroy()
        {
            if (_recipeProgress != null) _recipeProgress.Changed -= Rebuild;
        }

        public void Park(BookPage page) => page.transform.SetParent(storage, false);

        private void Rebuild()
        {
            _pages.Clear();
            AddAll(handmadePages);
            if (recipePages) AddAll(recipePages.GetPages(_recipeProgress, storage));
            AddAll(closingPages);

            Changed?.Invoke();
        }

        private void AddAll(IReadOnlyList<BookPage> pages)
        {
            for (int i = 0; i < pages.Count; i++)
                Add(pages[i]);
        }

        private void Add(BookPage page)
        {
            if (page == null) return;
            if (page.Side != PageSide.Any && page.Side != SideOf(_pages.Count))
                _pages.Add(null);
            _pages.Add(page);
        }
    }
}
