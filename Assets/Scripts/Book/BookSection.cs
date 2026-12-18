using UnityEngine;

namespace Book
{
    public readonly struct BookSection
    {
        public readonly string Title;
        public readonly Color TabColor;
        public readonly float TabOffset;
        public readonly int FirstPage;

        public BookSection(string title, Color tabColor, float tabOffset, int firstPage)
        {
            Title = title;
            TabColor = tabColor;
            TabOffset = tabOffset;
            FirstPage = firstPage;
        }
    }
}
