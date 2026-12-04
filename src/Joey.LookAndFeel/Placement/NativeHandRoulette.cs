namespace Joey.LookAndFeel;

/// <summary>
/// The random hand pick shown before a random discard (visual queue opcode 021,
/// handler 0040AF10). While its counter c (00A558AC &amp; 0x7F) is below 0x21, each
/// update focuses hand card (c &gt;&gt; 1) % count of the affected side through
/// 005F2FDC with 005F2FE0 = 1, which draws the selection frame only (no lift), then
/// increments c; at c = 0x21 it releases the queue. It is skipped with fewer than
/// two cards. Probe 91 (White Magical Hat, 3-card hand) saw 34 updates between 021
/// and the discard (008) and the frame stepping every two updates. Indices follow
/// the hand order: on the far side index 0 is the rightmost card.
/// </summary>
public static class NativeHandRoulette
{
    public const int FocusUpdates = 0x21;
    public const int Updates = FocusUpdates + 1;

    public static bool Shown(int handCount) => handCount >= 2;

    /// <summary>The framed hand index after this many updates, or -1.</summary>
    public static int Focus(int handCount, int elapsedUpdates) =>
        !Shown(handCount) || elapsedUpdates < 0 || elapsedUpdates >= FocusUpdates
            ? -1 : (elapsedUpdates >> 1) % handCount;
}
