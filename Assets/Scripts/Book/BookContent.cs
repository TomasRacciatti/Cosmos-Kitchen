using System;
using System.Collections.Generic;
using UnityEngine;

namespace Book
{
    public class BookContent : MonoBehaviour
    {
        [SerializeField, Tooltip("Hand-made pages in reading order. The first one is shown on the right page when the book opens.")]
        private BookPage[] handmadePages;
        [SerializeField, Tooltip("Container holding the pages that are not shown. It is turned off on play.")]
        private RectTransform storage;

        private readonly List<BookPage> _pages = new();

        // Null entries are blank pages inserted to put a page on the side it was drawn for.
        public IReadOnlyList<BookPage> Pages => _pages;

        public event Action Changed;

        public static PageSide SideOf(int pageIndex) => pageIndex % 2 == 0 ? PageSide.Right : PageSide.Left;

        private void Awake()
        {
            storage.gameObject.SetActive(false);
            Rebuild();
        }

        public void Park(BookPage page) => page.transform.SetParent(storage, false);

        private void Rebuild()
        {
            _pages.Clear();
            foreach (var page in handmadePages)
                Add(page);

            Changed?.Invoke();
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
