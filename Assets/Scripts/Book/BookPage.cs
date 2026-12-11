using UnityEngine;

namespace Book
{
    public enum PageSide
    {
        Any,
        Left,
        Right
    }

    [RequireComponent(typeof(RectTransform))]
    public class BookPage : MonoBehaviour
    {
        [SerializeField, Tooltip("Side this page was drawn for. If it would land on the other side, the book inserts a blank page before it.")]
        private PageSide side = PageSide.Any;

        private RectTransform _rect;

        public PageSide Side => side;

        // Pages wait in an inactive container, so Awake may not have run yet: cache lazily.
        private RectTransform Rect => _rect ? _rect : _rect = (RectTransform)transform;

        public void PlaceIn(RectTransform parent)
        {
            var rect = Rect;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            gameObject.SetActive(true);
        }
    }
}
