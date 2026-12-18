using System;
using System.Collections;
using Audio;
using UnityEngine;
using UnityEngine.UI;

namespace Book
{
    public class BookPager : MonoBehaviour
    {
        [Header("Content")]
        [SerializeField] private BookContent content;
        [SerializeField, Tooltip("Number printed on the first page.")]
        private int firstPageNumber = 1;

        [Header("Sides")]
        [SerializeField] private BookPageSlot leftSlot;
        [SerializeField] private BookPageSlot rightSlot;
        [SerializeField, Tooltip("Turns around the spine: rotation 0 lies over the right page, 180 over the left page.")]
        private RectTransform flipPage;
        [SerializeField, Tooltip("Leaf side seen while the leaf lies over the right page.")]
        private BookPageSlot pageFront;
        [SerializeField, Tooltip("Leaf side seen while the leaf lies over the left page (rotated 180 on Y inside the leaf).")]
        private BookPageSlot pageBack;

        [Header("Flip")]
        [SerializeField, Min(0.01f), Tooltip("Seconds per page turn (unscaled time).")]
        private float flipDuration = 0.5f;
        [SerializeField, Tooltip("Turn progress over time, both 0 to 1.")]
        private AnimationCurve flipCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Navigation")]
        [SerializeField] private Button nextButton;
        [SerializeField] private Button previousButton;

        [Header("SFX")]
        [SerializeField] private AudioCue flipCue;

        private readonly BookPage[] _shownPages = new BookPage[4];
        private int _spread;
        private int _targetSpread;
        private Coroutine _flip;
        private bool _flipInterrupted;

        public bool IsFlipping => _flip != null;
        // The spread being turned to while a page turns, the spread shown otherwise.
        public int TargetSpread => _targetSpread;
        private int LastSpread => content.Pages.Count / 2;

        // (from spread, to spread)
        public event Action<int, int> FlipStarted;
        // Leaf angle in degrees: 0 = over the right page, 180 = over the left page.
        public event Action<float> LeafAngleChanged;
        // Raised whenever a spread is shown at rest: at the end of every turn and on instant jumps.
        public event Action<int> SpreadShown;

        private static int LeftPageOf(int spread) => spread * 2 - 1;
        private static int RightPageOf(int spread) => spread * 2;
        private static int SpreadOf(int pageIndex) => (pageIndex + 1) / 2;

        private void Awake()
        {
            if (nextButton) nextButton.onClick.AddListener(Next);
            if (previousButton) previousButton.onClick.AddListener(Previous);
            content.Changed += OnContentChanged;
        }

        private void Start() => ShowSpread(_spread);

        // Coroutines die with the GameObject, and the hierarchy can't be changed while it is being
        // deactivated, so an interrupted turn lands when the book is enabled again.
        private void OnDisable()
        {
            if (!IsFlipping) return;
            _flip = null;
            _flipInterrupted = true;
        }

        private void OnEnable()
        {
            if (!_flipInterrupted) return;
            _flipInterrupted = false;
            ShowSpread(_targetSpread);
        }

        private void OnDestroy()
        {
            if (nextButton) nextButton.onClick.RemoveListener(Next);
            if (previousButton) previousButton.onClick.RemoveListener(Previous);
            if (content) content.Changed -= OnContentChanged;
        }

        public void Next()
        {
            if (IsFlipping || _spread >= LastSpread) return;
            _flip = StartCoroutine(Flip(_spread + 1));
        }

        public void Previous()
        {
            if (IsFlipping || _spread <= 0) return;
            _flip = StartCoroutine(Flip(_spread - 1));
        }

        // One page turn straight to the spread showing that page, however far it is.
        public void FlipToPage(int pageIndex)
        {
            if (IsFlipping || !IsInBook(pageIndex)) return;
            int spread = SpreadOf(pageIndex);
            if (spread != _spread) _flip = StartCoroutine(Flip(spread));
        }

        public void ShowPage(int pageIndex)
        {
            if (IsFlipping) StopFlip();
            ShowSpread(SpreadOf(Mathf.Clamp(pageIndex, 0, Mathf.Max(0, content.Pages.Count - 1))));
        }

        private void OnContentChanged()
        {
            if (IsFlipping) StopFlip();
            ShowSpread(Mathf.Clamp(_targetSpread, 0, LastSpread));
        }

        private IEnumerator Flip(int toSpread)
        {
            _targetSpread = toSpread;
            int fromSpread = _spread;
            bool forward = toSpread > fromSpread;

            // Forward: the leaf lifts the current right page and lands the next left page on top of the left side.
            // Backward: the leaf lifts the current left page and lands the previous right page on the right side.
            if (forward)
                ShowSides(LeftPageOf(fromSpread), RightPageOf(toSpread), RightPageOf(fromSpread), LeftPageOf(toSpread));
            else
                ShowSides(LeftPageOf(toSpread), RightPageOf(fromSpread), RightPageOf(toSpread), LeftPageOf(fromSpread));

            float startAngle = forward ? 0f : 180f;
            float endAngle = forward ? 180f : 0f;
            FlipStarted?.Invoke(fromSpread, toSpread);
            SetLeafAngle(startAngle);
            flipPage.gameObject.SetActive(true);
            PlayFlipSfx();

            float progress = 0f;
            while (progress < 1f)
            {
                yield return null;
                progress = Mathf.Min(1f, progress + Time.unscaledDeltaTime / flipDuration);
                SetLeafAngle(Mathf.LerpUnclamped(startAngle, endAngle, flipCurve.Evaluate(progress)));
            }

            _flip = null;
            ShowSpread(toSpread);
        }

        private void StopFlip()
        {
            StopCoroutine(_flip);
            _flip = null;
        }

        private void ShowSpread(int spread)
        {
            _flipInterrupted = false;
            _spread = spread;
            _targetSpread = spread;
            ShowSides(LeftPageOf(spread), RightPageOf(spread), -1, -1);
            flipPage.gameObject.SetActive(false);
            UpdateButtons();
            SpreadShown?.Invoke(spread);
        }

        private void ShowSides(int left, int right, int front, int back)
        {
            _shownPages[0] = PageAt(left);
            _shownPages[1] = PageAt(right);
            _shownPages[2] = PageAt(front);
            _shownPages[3] = PageAt(back);

            ParkIfUnused(leftSlot);
            ParkIfUnused(rightSlot);
            ParkIfUnused(pageFront);
            ParkIfUnused(pageBack);

            Fill(leftSlot, left);
            Fill(rightSlot, right);
            Fill(pageFront, front);
            Fill(pageBack, back);
        }

        private void ParkIfUnused(BookPageSlot slot)
        {
            var page = slot.Page;
            if (page == null) return;
            for (int i = 0; i < _shownPages.Length; i++)
                if (_shownPages[i] == page) return;
            content.Park(page);
        }

        private void Fill(BookPageSlot slot, int pageIndex)
        {
            if (IsInBook(pageIndex))
                slot.Show(content.Pages[pageIndex], pageIndex + firstPageNumber);
            else
                slot.Hide();
        }

        private bool IsInBook(int pageIndex) => pageIndex >= 0 && pageIndex < content.Pages.Count;

        private BookPage PageAt(int pageIndex) => IsInBook(pageIndex) ? content.Pages[pageIndex] : null;

        // UI materials draw both faces, so the face turned away from the viewer is hidden past 90 degrees.
        private void SetLeafAngle(float angle)
        {
            flipPage.localRotation = Quaternion.Euler(0f, angle, 0f);
            bool backTowardViewer = angle > 90f;
            pageFront.SetFacingViewer(!backTowardViewer);
            pageBack.SetFacingViewer(backTowardViewer);
            LeafAngleChanged?.Invoke(angle);
        }

        private void UpdateButtons()
        {
            if (nextButton) nextButton.gameObject.SetActive(_spread < LastSpread);
            if (previousButton) previousButton.gameObject.SetActive(_spread > 0);
        }

        private void PlayFlipSfx()
        {
            if (flipCue == null) return;
            var clip = AudioCue.GetRandomClip(flipCue.Clips);
            if (clip != null) AudioManager.instance?.PlaySFX(clip);
        }
    }
}
