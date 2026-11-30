namespace Joey.LookAndFeel;

/// <summary>
/// Deck and Graveyard card counts under their piles (pile Draw 0043C980, vtable 005DAC94).
/// Only regions 13 and 14 (Deck and Graveyard) print a count; an empty pile returns
/// before drawing anything. The count uses number.txt resource 0 (duel_fonts.bmp,
/// 11 columns of 6x8) through 004803C0 with a 7 px advance. The right edge is the pile
/// centre X + 7 and the top is the card's bottom edge (centre Y + height / 2).
/// Anchors observed under Proton (probe 84): (297,176) / (297,270) far Deck / Graveyard,
/// (767,496) / (767,402) near Deck / Graveyard.
/// </summary>
public static class NativePileCount
{
    public const int FontResourceIndex = 0;
    public const string FontResource = @"j\duel\font\duel_fonts.bmp";
    public const int Columns = 11;
    public const int Advance = 7;
    public const int RightOffset = 7;
    public const int CardHeight = 72;

    /// <summary>Glyph passes, units first as 004803C0 emits them; none for an empty pile.</summary>
    public static NativeCardStatusDigitPass[] Passes(CardPoint pileCenter, int count, int atlasWidth, int atlasHeight)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (count == 0) return [];
        int x = checked(pileCenter.X + RightOffset);
        int top = checked(pileCenter.Y + CardHeight / 2);
        var passes = new List<NativeCardStatusDigitPass>();
        do
        {
            x -= Advance;
            int digit = count % 10;
            passes.Add(new(digit, NativeCardStatusGeometry.SourceFrame(atlasWidth, atlasHeight, Columns, digit),
                new CardPoint(x, top)));
            count /= 10;
        } while (count != 0);
        return [.. passes];
    }
}
