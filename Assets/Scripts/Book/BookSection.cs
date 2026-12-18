using UnityEngine;

namespace Book
{
    public readonly struct BookSection
    {
        public readonly string Title;
        public readonly Color TabColor;
        public readonly int FirstPage;

        public BookSection(string title, Color tabColor, int firstPage)
        {
            Title = title;
            TabColor = tabColor;
            FirstPage = firstPage;
        }
    }
}
