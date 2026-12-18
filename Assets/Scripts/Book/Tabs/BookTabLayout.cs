using System;
using System.Collections.Generic;

namespace Book.Tabs
{
    public static class BookTabLayout
    {
        // Page p is printed on leaf p / 2 (front = page 2k, back = page 2k + 1), and spread s has turned
        // leaves 0..s-1 over to the left, so a section's tab sits on the left once its first leaf is turned.
        public static bool IsOnLeft(int firstPage, int spread) => spread > firstPage / 2;

        // Left edges of tabs laid out across a width starting at 0. Tabs that fit are spread evenly, with the
        // same gap at both ends and between them (a single tab is centred), but never closer than minSpacing.
        // Tabs that don't fit overlap, all by the same proportion, so the last one still ends at the edge.
        public static void GetLefts(IReadOnlyList<float> widths, float availableWidth, float minSpacing, List<float> lefts)
        {
            lefts.Clear();
            int count = widths.Count;
            if (count == 0) return;

            float totalWidth = 0f;
            for (int i = 0; i < count; i++) totalWidth += widths[i];
            float free = availableWidth - totalWidth;

            float margin, gap, squeeze = 1f;
            if (free >= minSpacing * (count - 1))
            {
                gap = free / (count + 1);
                margin = gap;
                if (gap < minSpacing)
                {
                    gap = minSpacing;
                    margin = (free - minSpacing * (count - 1)) / 2f;
                }
            }
            else
            {
                margin = 0f;
                gap = minSpacing;
                float advances = totalWidth - widths[count - 1] + minSpacing * (count - 1);
                if (advances > 0f) squeeze = Math.Max(0f, (availableWidth - widths[count - 1]) / advances);
            }

            float x = margin;
            for (int i = 0; i < count; i++)
            {
                lefts.Add(x);
                x += (widths[i] + gap) * squeeze;
            }
        }

        // The turning page is a flat leaf hinged on the spine (x = 0) and seen from the front, so a point at
        // distance d from the spine appears at d * cos(angle). A tab riding it goes from its spot on the right
        // (angle 0) to its spot on the left (angle 180), squeezed to |cos| of its width on the way.
        public static float RideX(float rightX, float leftX, float leafAngleDegrees)
        {
            float cos = Cos(leafAngleDegrees);
            return cos >= 0f ? rightX * cos : -leftX * cos;
        }

        public static float RideWidthScale(float leafAngleDegrees) => Math.Abs(Cos(leafAngleDegrees));

        // 0 over the right page, 1 over the left page.
        public static float RideProgress(float leafAngleDegrees) => (1f - Cos(leafAngleDegrees)) / 2f;

        private static float Cos(float degrees) => (float)Math.Cos(degrees * Math.PI / 180.0);
    }
}
