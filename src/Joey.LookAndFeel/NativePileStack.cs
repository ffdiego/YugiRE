namespace Joey.LookAndFeel;

/// <summary>
/// Pile thickness of the pile Draw 0043C980 (Deck, Graveyard and the third pile).
/// The step is min((n - 1) / 4, 10) (0043C870 keeps the same value). With d = 10 - step,
/// the pile draws from duel/card/deck.txt: deck_shadow.bmp at alpha 0x80, then the
/// side band of deck.bmp (120x82: the left half for piles right of x = 400, the right
/// half for piles left of it), then the top card with its centre shifted by the step.
/// Every rectangle below was logged under Proton at 0043CBAD/0043CC0C/0043CCAA/0043CD0B
/// (probe 85) for counts 1 and 35-42 on both sides.
/// </summary>
public static class NativePileStack
{
    public const string Manifest = @"j\duel\card\deck.txt";
    public const string Side = @"j\duel\card\deck.bmp";
    public const string Shadow = @"j\duel\card\deck_shadow.bmp";
    public const int MaxStep = 10;
    public const int ShadowAlpha = 0x80;
    public const int CardWidth = 50;
    public const int CardHeight = 72;
    // 0043CAFB picks the blits by left edge > 0x190; 0043CD2C shifts the top card
    // right when its centre is >= 0x190, left otherwise.
    public const int SplitX = 0x190;

    /// <summary>
    /// Pile count drawn while the Deck is shuffled (mode 6). 00408B90 sets the Deck pile
    /// to mode 6 with counter 0x140 (0043C720); 0043C870 lowers it by 8 per update and
    /// ends the mode at 0. Draw 0043C980 (0043CA99) shows count * (c - 0x100) / 64 while
    /// c >= 0x100, nothing for 0x40 <= c < 0x100, then count * (0x40 - c) / 64: the pile
    /// shrinks for 8 updates, is hidden for 24 and grows back for 8. The printed count
    /// is the scaled one.
    /// </summary>
    public static int ShuffleCount(int count, int elapsedUpdates)
    {
        int c = 0x140 - 8 * Math.Max(0, elapsedUpdates);
        if (c <= 0) return count;
        int k = c < 0x40 ? 0x40 - c : c >= 0x100 ? c - 0x100 : 0;
        return k * count / 64;
    }

    public static int Step(int count) => count <= 0 ? 0 : count < 40 ? (count - 1) / 4 : MaxStep;

    /// <summary>
    /// Where a card travelling to or from the pile starts or lands: the shifted top
    /// centre for the current count, the plain centre for an empty pile. 0045C140
    /// returns this (x +/- step, y - step) from the step 0043C870 stores per side
    /// (005F32E0 Graveyard, 005F32D8 Deck); probe 88 saw the Graveyard travels ask
    /// for it with the card's pile index and the Deck draws with index 0.
    /// </summary>
    public static CardPoint TopCenter(CardPoint center, int count)
    {
        int step = Step(count);
        return new(center.X >= SplitX ? center.X + step : center.X - step, center.Y - step);
    }

    /// <summary>The blits under the top card, in native order, and the top card centre.</summary>
    public static NativePileStackFrame Compose(CardPoint center, int count)
    {
        if (count <= 0) throw new ArgumentOutOfRangeException(nameof(count));
        int step = Step(count), d = MaxStep - step;
        int left = center.X - CardWidth / 2, top = center.Y - CardHeight / 2;
        var topCenter = TopCenter(center, count);
        if (left <= SplitX)
            return new(
                new(new(0, 0, 60 - d, 82 - d), new(left, top)),
                new(new(60, 0, 60 - d, 82 - d), new(left - MaxStep + d, top - MaxStep + d)),
                topCenter);
        return new(
            new(new(0, 62 + d, 60 - d, 20 - 2 * d), new(left, top + 62 + d)),
            new(new(d, 0, 60 - d, 82 - d), new(left, top - MaxStep + d)),
            topCenter);
    }
}

/// <summary>One source crop and its destination top-left; an empty crop draws nothing.</summary>
public readonly record struct NativePileBlit(CardBounds Source, CardPoint Destination)
{
    public bool IsEmpty => Source.Width <= 0 || Source.Height <= 0;
}

public readonly record struct NativePileStackFrame(NativePileBlit Shadow, NativePileBlit Side, CardPoint TopCenter);
