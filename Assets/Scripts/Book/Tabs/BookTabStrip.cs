using System.Collections.Generic;
using UnityEngine;

namespace Book.Tabs
{
    public class BookTabStrip : MonoBehaviour
    {
        [SerializeField] private BookContent content;
        [SerializeField] private BookPager pager;
        [SerializeField, Tooltip("Tab prefab. One copy is made per section.")]
        private BookTab tabTemplate;

        [Header("Layout")]
        [SerializeField, Tooltip("Where the tabs of sections still ahead sit, left to right from its left edge, bottoms on its bottom edge (below the page top, so the page hides their lower part). Must be a direct child of this object.")]
        private RectTransform rightArea;
        [SerializeField, Tooltip("Where the tabs of sections already passed sit. Must be a direct child of this object.")]
        private RectTransform leftArea;
        [SerializeField, Tooltip("Gap between tabs (negative overlaps them). Tabs overlap further when they don't fit their area.")]
        private float spacing = 8f;

        private readonly List<BookTab> _tabs = new();
        private readonly List<int> _firstPages = new();
        private readonly List<BookTab> _sideTabs = new();
        private readonly List<float> _sideWidths = new();
        private readonly List<float> _sideLefts = new();
        private int _shownCount;
        private BookTab _hoveredTab;

        private void Awake()
        {
            content.Changed += Rebuild;
            pager.TargetSpreadChanged += OnTargetSpreadChanged;
        }

        private void OnDestroy()
        {
            if (content) content.Changed -= Rebuild;
            if (pager) pager.TargetSpreadChanged -= OnTargetSpreadChanged;
        }

        private void Rebuild()
        {
            var sections = content.Sections;
            _firstPages.Clear();

            for (int i = 0; i < sections.Count; i++)
            {
                if (i == _tabs.Count) _tabs.Add(CreateTab(i));
                _tabs[i].Show(sections[i].Title, sections[i].TabColor);
                _firstPages.Add(sections[i].FirstPage);
            }

            for (int i = sections.Count; i < _tabs.Count; i++)
                _tabs[i].Hide();

            _shownCount = sections.Count;
            RestoreOrder();
            Layout();
        }

        private BookTab CreateTab(int index)
        {
            var tab = Instantiate(tabTemplate, transform);
            tab.name = $"Tab {index}";
            tab.Clicked += () => pager.FlipToPage(_firstPages[index]);
            tab.HoverChanged += OnTabHoverChanged;
            return tab;
        }

        // Tabs start sliding to their side as soon as a page turn starts, so they arrive about when it lands.
        private void OnTargetSpreadChanged(int spread) => Layout();

        private void Layout()
        {
            int spread = pager.TargetSpread;
            Arrange(rightArea, spread, onLeft: false);
            Arrange(leftArea, spread, onLeft: true);
        }

        private void Arrange(RectTransform area, int spread, bool onLeft)
        {
            _sideTabs.Clear();
            _sideWidths.Clear();
            for (int i = 0; i < _shownCount; i++)
            {
                if (BookTabLayout.IsOnLeft(_firstPages[i], spread) != onLeft) continue;
                _sideTabs.Add(_tabs[i]);
                _sideWidths.Add(_tabs[i].Width);
            }

            BookTabLayout.GetLefts(_sideWidths, area.rect.width, spacing, _sideLefts);

            var areaOrigin = (Vector2)area.localPosition + area.rect.min;
            for (int i = 0; i < _sideTabs.Count; i++)
                _sideTabs[i].MoveTo(areaOrigin + new Vector2(_sideLefts[i], 0f));
        }

        // The new tab's enter may arrive before the old tab's exit, so only the current one counts.
        private void OnTabHoverChanged(BookTab tab, bool hovered)
        {
            if (hovered) _hoveredTab = tab;
            else if (_hoveredTab == tab) _hoveredTab = null;
            RestoreOrder();
        }

        // Later tabs draw over earlier ones where they overlap; the hovered tab draws over all.
        private void RestoreOrder()
        {
            for (int i = 0; i < _shownCount; i++)
                _tabs[i].transform.SetAsLastSibling();
            if (_hoveredTab && _hoveredTab.isActiveAndEnabled) _hoveredTab.transform.SetAsLastSibling();
        }
    }
}
