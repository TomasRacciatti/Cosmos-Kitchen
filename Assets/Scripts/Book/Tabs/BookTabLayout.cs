using System;
using System.Collections.Generic;

namespace Book.Tabs
{
    public static class BookTabLayout
    {
        // Page p is printed on leaf p / 2 (front = page 2k, back = page 2k + 1), and spread s has turned
        // leaves 0..s-1 over to the left, so a section's tab sits on the left once its first leaf is turned.
        public static bool IsOnLeft(int firstPage, int spread) => spread > firstPage / 2;

        // Lays the tabs left to right from 0. Tabs that don't fit the width overlap, all by the same
        // proportion, so the last one still ends at the edge.
        public static void GetLefts(IReadOnlyList<float> widths, float availableWidth, float spacing, List<float> lefts)
        {
            lefts.Clear();
            int count = widths.Count;
            if (count == 0) return;

            float advances = 0f;
            for (int i = 0; i < count - 1; i++) advances += widths[i] + spacing;

            float lastWidth = widths[count - 1];
            float squeeze = 1f;
            if (advances + lastWidth > availableWidth && advances > 0f)
                squeeze = Math.Max(0f, (availableWidth - lastWidth) / advances);

            float x = 0f;
            for (int i = 0; i < count; i++)
            {
                lefts.Add(x);
                x += (widths[i] + spacing) * squeeze;
            }
        }
    }
}
