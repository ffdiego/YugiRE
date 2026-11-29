namespace Joey.LookAndFeel;

/// <summary>
/// Static HUD subcontracts supported by 0047C660 (LP Draw) and
/// 004803C0/00480200 (numeric atlas Draw). Positions come from
/// `j\duel\life\lifepoint.txt` (see <see cref="NativeLifePointLayout"/>).
/// </summary>
public static class NativeLifeHud
{
    public const int BarFullAtLife = 8000;

    /// <summary>
    /// `j\duel\life\lp_123.bmp`: the LP digits. 0047C660 sets the glyph count
    /// (obj+1Ch) to 10 before calling 004803C0, so each glyph is width/10 and
    /// is drawn 1:1, right to left from the manifest X.
    /// </summary>
    public const int DigitGlyphCount = 10;

    /// <summary>
    /// 0047C69A..0047C6AB: negative slot selects region 5, slot 2;
    /// nonnegative slot selects that monster (region 0 + slot).
    /// Resolve the proven descriptor using the client's existing field
    /// centers. Recipe 33 confirmed the absolute table bytes in v4-visuals;
    /// paired frame validation of the renderer is still pending.
    /// </summary>
    public static CardPoint FloatingNumberAnchor(bool nearSide, int slot = -1) =>
        slot == -1 ? DuelCardLayout.Center(DuelCardZone.Spell, nearSide, 2) :
        NativeDuelLayout.MonsterCenter(slot, nearSide);

    /// <summary>
    /// 0047C6FD..0047C748 calls 00480230(delta,1,0) to measure the
    /// entire signed number, including sign for 12-column atlases.
    /// Pass right = center.X + totalWidth/2 and top = center.Y - height/2
    /// to the right-to-left digit helper 004806F0. Both halves truncate.
    /// </summary>
    public static CardPoint FloatingNumberOrigin(CardPoint center, int delta,
        int glyphWidth, int glyphHeight, int columns)
    {
        if (glyphWidth <= 0 || glyphHeight <= 0)
            throw new ArgumentOutOfRangeException(nameof(glyphWidth));
        if (columns is < 10 or > 12)
            throw new ArgumentOutOfRangeException(nameof(columns));
        int count = 0;
        int remaining = delta;
        do { count++; remaining /= 10; } while (remaining != 0);
        if (columns == 12) count++;
        return new(center.X + checked(count * glyphWidth) / 2, center.Y - glyphHeight / 2);
    }

    /// <summary>
    /// 0047C660 limits obj+24h to 8000 before multiplying by bar width and
    /// dividing by 8000. Use 64-bit intermediates to avoid overflow.
    /// </summary>
    public static int FilledBarPixels(int displayedLife, int barWidth)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(barWidth);
        int clamped = Math.Clamp(displayedLife, 0, BarFullAtLife);
        return (int)((long)clamped * barWidth / BarFullAtLife);
    }

    /// <summary>
    /// The native numeric Draw reads the atlas glyph count at object+8 and
    /// selects glyphs by source X = (value % 10) * (textureWidth / count).
    /// The glyph count is loaded from duel/font/number.txt in the original
    /// resource loader. Do not guess it when the manifest is unavailable.
    /// </summary>
    public static int? TryFontColumns(string manifest, string bitmapName)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentException.ThrowIfNullOrWhiteSpace(bitmapName);
        string expected = System.IO.Path.GetFileName(bitmapName.Replace('\\', '/'));
        foreach (string raw in manifest.Split('\n'))
        {
            string line = raw.Split("//", 2)[0].Trim();
            string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length < 2) continue;
            string file = System.IO.Path.GetFileName(words[0].Replace('\\', '/'));
            if (!file.Equals(expected, StringComparison.OrdinalIgnoreCase)) continue;

            // Native atlases have decimal glyphs 0..9 and optionally +/−.
            // Unrecognized descriptors are deliberately not treated as proof.
            if (int.TryParse(words[1], out int count) && count is >= 10 and <= 12)
                return count;
        }
        return null;
    }

    public static int GlyphWidth(int textureWidth, int glyphColumns)
    {
        if (textureWidth <= 0)
            throw new ArgumentOutOfRangeException(nameof(textureWidth));
        if (glyphColumns is < 10 or > 12 || textureWidth % glyphColumns != 0)
            throw new ArgumentException("The DAT bitmap must be a horizontal 10..12-glyph atlas.",
                                        nameof(glyphColumns));
        return textureWidth / glyphColumns;
    }

    public static int[] DecimalGlyphs(int displayedLife)
    {
        int value = Math.Clamp(displayedLife, 0, NativeLifePointPresentation.MaximumDisplayed);
        if (value == 0) return [0];
        List<int> result = [];
        while (value != 0)
        {
            result.Add(value % 10);
            value /= 10;
        }
        result.Reverse();
        return [.. result];
    }
}

/// <summary>
/// `j\duel\life\lifepoint.txt`, loaded by 0044C3E0 and read by 0047C660.
/// Entry 0 (`LP_123.bmp`) packs the digits' right X and the two tops as
/// X*10^6 + far*10^3 + near (186001528); the meters pack X*1000 + Y
/// (entries 3/4 base, 5/6 fill, near before far). Bars draw first, digits on top.
/// </summary>
public sealed record NativeLifePointLayout(
    int DigitRightX, int DigitNearY, int DigitFarY,
    (int X, int Y) MeterNear, (int X, int Y) MeterFar,
    (int X, int Y) FillNear, (int X, int Y) FillFar)
{
    public static NativeLifePointLayout Parse(IReadOnlyList<(string Name, int Value)> entries)
    {
        if (entries.Count < 7) throw new InvalidDataException("Unexpected lifepoint.txt layout.");
        static (int, int) Point(int value) => (value / 1000, value % 1000);
        int digits = entries[0].Value;
        return new(digits / 1_000_000, digits % 1000, digits / 1000 % 1000,
            Point(entries[3].Value), Point(entries[4].Value),
            Point(entries[5].Value), Point(entries[6].Value));
    }
}
