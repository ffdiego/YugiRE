namespace Joey.LookAndFeel;

/// <summary>
/// The native type-9 window of a human Ritual Summon (005999D0 state 0x80: dlg 0xCF + 005BF9A0(9, level) →
/// constructor 00441780, vtable 005DAE88, bank duel/dialog/ritualdlg.txt), as a presentation model independent of
/// raylib and of the Core. Read from joey_pc.exe (SHA256 db8fe7b7…, VA); evidence in
/// RE/docs/evidence/v48-ritual-window*.txt.
///
/// - The frame, opening drop, text reveal and closing rise are the shared dialog base (00487E70, Update 004880E0,
///   Draw 00488100): see <see cref="NativeYesNoDialog"/>. No buttons; the height is the text block + 0x28.
/// - The window only informs: Update 00441AD0 calls 005995E0 each frame, which pays every legal click on the own
///   field or hand at once, and closes the window (0043E0A0) when the stars still owed (00599840) reach 0.
/// - Draw 00441B10 adds, once settled, one star per level of the Ritual Monster (+0x174): sprite 1 for the
///   stars still owed (i ≥ required − remaining), sprite 0 for the paid ones. Step = star width + 2, or
///   (text width − star width) / required when the row would not fit; star i's top-left is at
///   X = centre − text width / 2 + i·step, its centre at Y = bottom − 0x19.
/// </summary>
public sealed class NativeRitualDialog
{
    public const int ExtraHeight = 0x28;
    public const int BottomInset = 0x19;
    public const int StarGap = 2;
    public const int DialogTextId = 0xCF;
    public const int PaidStar = 0;
    public const int OwedStar = 1;

    public int Counter { get; private set; } = NativeYesNoDialog.OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    public int RevealedUnits { get; private set; }

    /// <summary>One native Update with the stars still owed.</summary>
    public void Update(int remaining)
    {
        if (Closed) return;
        if (Counter > 0)
        {
            Counter -= NativeYesNoDialog.CounterStep;
            if (Counter == 0) RevealedUnits++;
            return;
        }
        if (Counter < 0)
        {
            Counter -= NativeYesNoDialog.CounterStep;
            if (Counter < -0xFF) Closed = true;
            return;
        }
        RevealedUnits++;
        if (remaining <= 0) Counter = -1;
    }

    public static int FrameHeight(int textBlockHeight)
    {
        int height = textBlockHeight + ExtraHeight;
        return height + (height & 1);
    }

    /// <summary>The star sprite of star <paramref name="index"/>: owed (1) or paid (0).</summary>
    public static int StarSprite(int index, int required, int remaining) =>
        index >= required - remaining ? OwedStar : PaidStar;

    /// <summary>Top-left of star <paramref name="index"/> of <paramref name="required"/>, for a star sprite W×H.</summary>
    public static (int X, int Y) StarOrigin(int index, int required, int textWidth, int frameHeight,
        int starWidth, int starHeight, int centerX = NativeYesNoDialog.CenterX, int centerY = NativeYesNoDialog.CenterY)
    {
        int step = starWidth + StarGap;
        if (required > 0 && textWidth - starWidth < required * step) step = (textWidth - starWidth) / required;
        return (centerX - textWidth / 2 + index * step,
            centerY + frameHeight / 2 - starHeight / 2 - BottomInset);
    }
}
