namespace Joey.LookAndFeel.Enhanced.Sprites;

/// <summary>
/// Pixel rules of upscaled (HD) sprites, independent of the GPU. An HD sprite replaces a DAT BMP at a
/// uniform whole-number factor; the App draws it with the original's dimensions, so every position,
/// atlas cell and vertex stays in native units and only the texel density grows.
///
/// Transparency never comes from the upscaler: the native preparation (key colours, RGB565 compares)
/// decides it on the original, and <see cref="ApplyNativeAlpha"/> resamples that mask. Before upscaling,
/// <see cref="Bleed"/> paints transparent pixels with their nearest opaque colour so the model does not
/// blend key colours into the edges (and mipmaps do not darken them).
/// </summary>
public static class HighResolutionSprite
{
    /// <summary>The factor of an HD image over its original (±1 px per axis), or null when not uniform.</summary>
    public static int? Factor(int nativeWidth, int nativeHeight, int width, int height)
    {
        if (nativeWidth <= 0 || nativeHeight <= 0 || width <= 0 || height <= 0) return null;
        int factor = (int)Math.Round(width / (double)nativeWidth);
        if (factor < 2) return null;
        return Math.Abs(width - nativeWidth * factor) <= 1 && Math.Abs(height - nativeHeight * factor) <= 1
            ? factor : null;
    }

    /// <summary>True when any pixel of an RGBA8 image is not fully opaque.</summary>
    public static bool HasTransparency(ReadOnlySpan<byte> rgba)
    {
        for (int i = 3; i < rgba.Length; i += 4)
            if (rgba[i] != 255) return true;
        return false;
    }

    /// <summary>
    /// Gives every transparent pixel the colour of its nearest opaque pixel (4-neighbour breadth-first,
    /// deterministic) and makes the image opaque. Fully transparent images are left unchanged.
    /// </summary>
    public static void Bleed(Span<byte> rgba, int width, int height)
    {
        int count = width * height;
        if (rgba.Length != count * 4) throw new ArgumentException("Expected width * height RGBA8 pixels.", nameof(rgba));
        var filled = new bool[count];
        var queue = new Queue<int>();
        for (int i = 0; i < count; i++)
            if (rgba[i * 4 + 3] != 0) { filled[i] = true; queue.Enqueue(i); }
        if (queue.Count == 0) return;
        while (queue.Count > 0)
        {
            int i = queue.Dequeue(), x = i % width, y = i / width;
            Span<int> neighbours = [x > 0 ? i - 1 : -1, x < width - 1 ? i + 1 : -1,
                y > 0 ? i - width : -1, y < height - 1 ? i + width : -1];
            foreach (int n in neighbours)
            {
                if (n < 0 || filled[n]) continue;
                filled[n] = true;
                rgba.Slice(i * 4, 3).CopyTo(rgba.Slice(n * 4, 3));
                queue.Enqueue(n);
            }
        }
        for (int i = 0; i < count; i++) rgba[i * 4 + 3] = 255;
    }

    /// <summary>
    /// Replaces the HD image's alpha by the native alpha, bilinearly resampled (pixel centres aligned),
    /// so edges follow the original mask with a smooth one-native-pixel ramp.
    /// </summary>
    public static void ApplyNativeAlpha(ReadOnlySpan<byte> native, int nativeWidth, int nativeHeight,
        Span<byte> hd, int width, int height)
    {
        if (native.Length != nativeWidth * nativeHeight * 4 || hd.Length != width * height * 4)
            throw new ArgumentException("Expected RGBA8 pixels of the given sizes.");
        float sx = nativeWidth / (float)width, sy = nativeHeight / (float)height;
        for (int y = 0; y < height; y++)
        {
            float fy = Math.Clamp((y + 0.5f) * sy - 0.5f, 0, nativeHeight - 1);
            int y0 = (int)fy, y1 = Math.Min(y0 + 1, nativeHeight - 1);
            float ty = fy - y0;
            for (int x = 0; x < width; x++)
            {
                float fx = Math.Clamp((x + 0.5f) * sx - 0.5f, 0, nativeWidth - 1);
                int x0 = (int)fx, x1 = Math.Min(x0 + 1, nativeWidth - 1);
                float tx = fx - x0;
                float top = Alpha(native, nativeWidth, x0, y0) * (1 - tx) + Alpha(native, nativeWidth, x1, y0) * tx;
                float bottom = Alpha(native, nativeWidth, x0, y1) * (1 - tx) + Alpha(native, nativeWidth, x1, y1) * tx;
                hd[(y * width + x) * 4 + 3] = (byte)MathF.Round(top * (1 - ty) + bottom * ty);
            }
        }
    }

    static float Alpha(ReadOnlySpan<byte> rgba, int width, int x, int y) => rgba[(y * width + x) * 4 + 3];
}
