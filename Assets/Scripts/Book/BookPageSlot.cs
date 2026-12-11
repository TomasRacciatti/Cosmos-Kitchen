using TMPro;
using UnityEngine;

namespace Book
{
    public class BookPageSlot : MonoBehaviour
    {
        [SerializeField, Tooltip("Drawn over the page. Must be inside this object.")]
        private TMP_Text pageNumber;

        public BookPage Page { get; private set; }

        public void Show(BookPage page, int number)
        {
            gameObject.SetActive(true);
            if (pageNumber) pageNumber.text = number.ToString();

            if (page == Page && (page == null || page.transform.parent == transform)) return;
            Page = page;
            if (page == null) return;

            page.PlaceIn((RectTransform)transform);
            page.transform.SetAsFirstSibling();
        }

        public void Hide()
        {
            Page = null;
            gameObject.SetActive(false);
        }

        public void SetFacingViewer(bool facing) => gameObject.SetActive(facing);
    }
}
