using System;
using UnityEngine;

namespace EditorTools.ItemIcons
{
    internal static class IconImageOps
    {
        // Colour is averaged weighted by alpha: the cleared background is transparent black,
        // so a plain average would darken every anti-aliased edge.
        public static Color32[] Downsample(Color32[] source, int sourceSize, int factor)
        {
            if (factor <= 1) return source;

            int size = sourceSize / factor;
            int samples = factor * factor;
            var result = new Color32[size * size];

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                long alpha = 0, red = 0, green = 0, blue = 0;
                for (int sy = 0; sy < factor; sy++)
                {
                    int row = (y * factor + sy) * sourceSize + x * factor;
                    for (int sx = 0; sx < factor; sx++)
                    {
                        Color32 pixel = source[row + sx];
                        alpha += pixel.a;
                        red += pixel.r * pixel.a;
                        green += pixel.g * pixel.a;
                        blue += pixel.b * pixel.a;
                    }
                }

                result[y * size + x] = alpha == 0
                    ? default
                    : new Color32((byte)(red / alpha), (byte)(green / alpha), (byte)(blue / alpha), (byte)(alpha / samples));
            }

            return result;
        }

        // Outline = the silhouette dilated by a disc of the given radius (soft by half a pixel),
        // drawn underneath the icon.
        public static Color32[] AddOutline(Color32[] source, int size, float width, Color color)
        {
            if (width <= 0.01f) return source;

            int radius = Mathf.CeilToInt(width);
            int kernelSide = radius * 2 + 1;
            var offsets = new int[kernelSide * kernelSide * 2];
            var weights = new float[kernelSide * kernelSide];
            int kernelCount = 0;
            for (int ky = -radius; ky <= radius; ky++)
            for (int kx = -radius; kx <= radius; kx++)
            {
                float weight = Mathf.Clamp01(width + 0.5f - Mathf.Sqrt(kx * kx + ky * ky));
                if (weight <= 0f) continue;
                offsets[kernelCount * 2] = kx;
                offsets[kernelCount * 2 + 1] = ky;
                weights[kernelCount] = weight;
                kernelCount++;
            }

            var result = new Color32[source.Length];
            Color32 outline = color;
            float outlineAlpha = color.a;

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int index = y * size + x;
                Color32 pixel = source[index];
                if (pixel.a == 255)
                {
                    result[index] = pixel;
                    continue;
                }

                float coverage = 0f;
                for (int k = 0; k < kernelCount && coverage < 1f; k++)
                {
                    int nx = x + offsets[k * 2];
                    int ny = y + offsets[k * 2 + 1];
                    if (nx < 0 || ny < 0 || nx >= size || ny >= size) continue;
                    coverage = Mathf.Max(coverage, source[ny * size + nx].a / 255f * weights[k]);
                }

                float under = coverage * outlineAlpha;
                float over = pixel.a / 255f;
                float alpha = over + under * (1f - over);
                if (alpha <= 0f)
                {
                    result[index] = default;
                    continue;
                }

                float underWeight = under * (1f - over);
                result[index] = new Color32(
                    (byte)Mathf.RoundToInt((pixel.r * over + outline.r * underWeight) / alpha),
                    (byte)Mathf.RoundToInt((pixel.g * over + outline.g * underWeight) / alpha),
                    (byte)Mathf.RoundToInt((pixel.b * over + outline.b * underWeight) / alpha),
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }

            return result;
        }

        public static void EnsureUsable(Color32[] pixels)
        {
            bool hasVisible = false, hasTransparent = false;
            foreach (Color32 pixel in pixels)
            {
                if (pixel.a > 0) hasVisible = true;
                if (pixel.a < 255) hasTransparent = true;
                if (hasVisible && hasTransparent) return;
            }

            if (!hasVisible)
                throw new InvalidOperationException("The render is empty (fully transparent). Check the model's materials and the framing.");
            throw new InvalidOperationException("The render has no transparent background. The model fills the whole frame, or its shader writes alpha into the background.");
        }
    }
}
