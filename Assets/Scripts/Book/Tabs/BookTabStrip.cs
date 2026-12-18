using System.Collections.Generic;
using UnityEngine;

namespace Book.Tabs
{
    // Lives on an object centred on the book's spine, so a tab riding the turning page can be mirrored
    // around x = 0. Give it a RectMask2D covering only the space above the page top: the tabs' lower part
    // is clipped there and can't be hovered, whatever is (or isn't) drawn in front of it.
    public class BookTabStrip : MonoBehaviour
    {
        private readonly struct Ride
        {
            public readonly BookTab Tab;
            public readonly Vector3 Right;
            public readonly Vector3 Left;

            public Ride(BookTab tab, Vector3 right, Vector3 left)
            {
                Tab = tab;
                Right = right;
                Left = left;
            }
        }

        [SerializeField] private BookContent content;
        [SerializeField] private BookPager pager;
        [SerializeField, Tooltip("Tab prefab. One copy is made per section.")]
        private BookTab tabTemplate;

        [Header("Layout")]
        [SerializeField, Tooltip("Where the tabs of sections still ahead sit, spread evenly across its width, bottoms on its bottom edge (below the page top, so their lower part is hidden). Must be a direct child of this object.")]
        private RectTransform rightArea;
        [SerializeField, Tooltip("Where the tabs of sections already passed sit. Must be a direct child of this object.")]
        private RectTransform leftArea;
        [SerializeField, Tooltip("Smallest gap between tabs. When even that doesn't fit, they overlap.")]
        private float spacing = 8f;

        private readonly List<BookTab> _tabs = new();
        private readonly List<int> _firstPages = new();
        private readonly List<float> _offsets = new();
        private readonly List<Vector3> _targets = new();
        private readonly List<int> _sideTabs = new();
        private readonly List<float> _sideWidths = new();
        private readonly List<float> _sideLefts = new();
        private readonly List<Ride> _rides = new();
        private int _shownCount;
        private BookTab _hoveredTab;

        private void Awake()
        {
            content.Changed += Rebuild;
            pager.FlipStarted += OnFlipStarted;
            pager.LeafAngleChanged += OnLeafAngleChanged;
            pager.SpreadShown += OnSpreadShown;
        }

        private void OnDestroy()
        {
            if (content) content.Changed -= Rebuild;
            if (!pager) return;
            pager.FlipStarted -= OnFlipStarted;
            pager.LeafAngleChanged -= OnLeafAngleChanged;
            pager.SpreadShown -= OnSpreadShown;
        }

        private void Rebuild()
        {
            EndRides();
            var sections = content.Sections;
            _firstPages.Clear();
            _offsets.Clear();

            for (int i = 0; i < sections.Count; i++)
            {
                if (i == _tabs.Count) _tabs.Add(CreateTab(i));
                _tabs[i].Show(sections[i].Title, sections[i].TabColor);
                _firstPages.Add(sections[i].FirstPage);
                _offsets.Add(sections[i].TabOffset);
            }

            for (int i = sections.Count; i < _tabs.Count; i++)
                _tabs[i].Hide();

            _shownCount = sections.Count;
            RestoreOrder();
            MoveAll(pager.TargetSpread);
        }

        private BookTab CreateTab(int index)
        {
            var tab = Instantiate(tabTemplate, transform);
            tab.name = $"Tab {index}";
            tab.Clicked += () => pager.FlipToPage(_firstPages[index]);
            tab.HoverChanged += OnTabHoverChanged;
            return tab;
        }

        // Tabs whose section is on the turning leaf ride it to the other side; the rest slide to their new spots.
        private void OnFlipStarted(int fromSpread, int toSpread)
        {
            EndRides();
            ComputeTargets(toSpread);
            bool forward = toSpread > fromSpread;

            for (int i = 0; i < _shownCount; i++)
            {
                var tab = _tabs[i];
                bool wasOnLeft = BookTabLayout.IsOnLeft(_firstPages[i], fromSpread);
                if (wasOnLeft == BookTabLayout.IsOnLeft(_firstPages[i], toSpread))
                {
                    tab.MoveTo(_targets[i]);
                    continue;
                }

                var current = tab.RestPosition;
                _rides.Add(forward ? new Ride(tab, current, _targets[i]) : new Ride(tab, _targets[i], current));
            }
        }

        private void OnLeafAngleChanged(float angle)
        {
            if (_rides.Count == 0) return;

            float widthScale = BookTabLayout.RideWidthScale(angle);
            float progress = BookTabLayout.RideProgress(angle);
            foreach (var ride in _rides)
            {
                var position = new Vector3(
                    BookTabLayout.RideX(ride.Right.x, ride.Left.x, angle),
                    Mathf.Lerp(ride.Right.y, ride.Left.y, progress));
                ride.Tab.Ride(position, widthScale);
            }
        }

        private void OnSpreadShown(int spread)
        {
            EndRides();
            MoveAll(spread);
        }

        private void EndRides()
        {
            foreach (var ride in _rides) ride.Tab.EndRide();
            _rides.Clear();
        }

        private void MoveAll(int spread)
        {
            ComputeTargets(spread);
            for (int i = 0; i < _shownCount; i++)
                _tabs[i].MoveTo(_targets[i]);
        }

        private void ComputeTargets(int spread)
        {
            _targets.Clear();
            for (int i = 0; i < _shownCount; i++) _targets.Add(Vector3.zero);

            ArrangeSide(rightArea, spread, onLeft: false);
            ArrangeSide(leftArea, spread, onLeft: true);
        }

        private void ArrangeSide(RectTransform area, int spread, bool onLeft)
        {
            _sideTabs.Clear();
            _sideWidths.Clear();
            for (int i = 0; i < _shownCount; i++)
            {
                if (BookTabLayout.IsOnLeft(_firstPages[i], spread) != onLeft) continue;
                _sideTabs.Add(i);
                _sideWidths.Add(_tabs[i].Width);
            }

            BookTabLayout.GetLefts(_sideWidths, area.rect.width, spacing, _sideLefts);

            var areaOrigin = (Vector2)area.localPosition + area.rect.min;
            for (int i = 0; i < _sideTabs.Count; i++)
            {
                int tab = _sideTabs[i];
                _targets[tab] = _tabs[tab].PositionFor(areaOrigin + new Vector2(_sideLefts[i], _offsets[tab]));
            }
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
