using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Book.Tabs
{
    // The tab sits behind the page with its lower part hidden; on hover the whole tab slides up until it is
    // fully visible. The visible art is the hover area: the raised tab covers everything the resting tab
    // showed, so rising never moves it out from under the mouse.
    [RequireComponent(typeof(RectTransform))]
    public class BookTab : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [SerializeField] private Button button;
        [SerializeField, Tooltip("Everything that rises on hover (background and label).")]
        private RectTransform visual;
        [SerializeField, Tooltip("Greyscale tab art, tinted with the section's tab colour (white parts take the colour as is). Keep Raycast Target on: it is the hover and click area.")]
        private Graphic background;
        [SerializeField] private TMP_Text label;

        [Header("Size")]
        [SerializeField, Min(0f)] private float minWidth = 110f;
        [SerializeField, Min(0f), Tooltip("Added to the label width.")]
        private float labelPadding = 30f;

        [Header("Hover")]
        [SerializeField, Tooltip("How far the tab slides up on hover: the height of the part hidden behind the page, so the raised tab still touches the page.")]
        private float raiseHeight = 50f;
        [SerializeField, Min(1f), Tooltip("Optional growth on hover, from the tab's bottom.")]
        private float hoverScale = 1f;
        [SerializeField, Min(0.01f), Tooltip("How quickly the tab rises and moves between sides (higher = snappier).")]
        private float smoothing = 14f;

        private RectTransform _rect;
        private Vector2 _visualRest;
        private Vector3 _targetPosition;
        private float _lift;
        private bool _hovered;
        private bool _placed;
        private bool _animating;

        public event Action Clicked;
        public event Action<BookTab, bool> HoverChanged;

        // Tabs may be made while the book is inactive, before Awake runs: cache lazily.
        private RectTransform Rect => _rect ? _rect : _rect = (RectTransform)transform;
        public float Width => Rect.rect.width;

        private void Awake()
        {
            _visualRest = visual.anchoredPosition;
            button.onClick.AddListener(OnClick);
        }

        private void OnDestroy() => button.onClick.RemoveListener(OnClick);

        // A hidden tab snaps into place next time instead of sliding in from where it was.
        private void OnDisable()
        {
            _hovered = false;
            _lift = 0f;
            _placed = false;
            _animating = false;
            ApplyLift();
            EndRide();
        }

        public void Show(string title, Color color)
        {
            gameObject.SetActive(true);
            label.text = title;
            background.color = color;
            float width = Mathf.Max(minWidth, label.GetPreferredValues(title).x + labelPadding);
            Rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        }

        public void Hide() => gameObject.SetActive(false);

        public Vector3 RestPosition => _targetPosition;

        public Vector3 PositionFor(Vector2 bottomLeft)
        {
            var size = Rect.rect.size;
            var pivot = Rect.pivot;
            return new Vector3(bottomLeft.x + size.x * pivot.x, bottomLeft.y + size.y * pivot.y, 0f);
        }

        // Slides there, or snaps if the tab was just shown.
        public void MoveTo(Vector3 position)
        {
            _targetPosition = position;

            if (_placed)
            {
                _animating = true;
                return;
            }

            Rect.localPosition = position;
            _placed = true;
        }

        // Follows a turning page: placed directly each frame, squeezed like the page seen edge-on.
        public void Ride(Vector3 position, float widthScale)
        {
            _targetPosition = position;
            _placed = true;
            Rect.localPosition = position;
            Rect.localScale = new Vector3(widthScale, 1f, 1f);
        }

        public void EndRide() => Rect.localScale = Vector3.one;

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        private void SetHovered(bool hovered)
        {
            if (_hovered == hovered) return;
            _hovered = hovered;
            _animating = true;
            HoverChanged?.Invoke(this, hovered);
        }

        private void OnClick() => Clicked?.Invoke();

        private void Update()
        {
            if (!_animating) return;

            float blend = 1f - Mathf.Exp(-smoothing * Time.unscaledDeltaTime);
            float liftGoal = _hovered ? 1f : 0f;
            Rect.localPosition = Vector3.Lerp(Rect.localPosition, _targetPosition, blend);
            _lift = Mathf.Lerp(_lift, liftGoal, blend);

            if ((Rect.localPosition - _targetPosition).sqrMagnitude < 0.01f && Mathf.Abs(_lift - liftGoal) < 0.001f)
            {
                Rect.localPosition = _targetPosition;
                _lift = liftGoal;
                _animating = false;
            }

            ApplyLift();
        }

        private void ApplyLift()
        {
            visual.anchoredPosition = _visualRest + Vector2.up * (raiseHeight * _lift);
            visual.localScale = Vector3.one * Mathf.LerpUnclamped(1f, hoverScale, _lift);
        }
    }
}
