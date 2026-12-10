namespace Joey.LookAndFeel;

/// <summary>
/// The native type-8 window of the end-of-turn discard (005A90E0: dlg 0xEB "Discard from your hand." +
/// 005BF9A0(8, 0) → constructor 00441210, vtable 005DAE50), as a presentation model independent of raylib and of
/// the Core. Read from joey_pc.exe (SHA256 db8fe7b7…, VA):
///
/// - The frame, opening drop, text reveal and closing rise are the shared dialog base (00487E70, Update 004880E0,
///   Draw 00488100): see <see cref="NativeYesNoDialog"/>. No buttons; the constructor asks for the text block
///   + 0x28 (00441442) and 00488140 rounds the height up to even.
/// - The window only informs: the cards are picked in the hand. Draw 00441620 adds, once settled, one card back
///   (data/mini/list_card.txt entry 0, card_ura.bmp) per discard left (005A9050, low byte of 00A55D3C), drawn at
///   half the mini size (pivot pair W/2, H/2). Step = H/2, or (window width − 2W) / n when the row would not fit;
///   card i is centred at X = left + W + i·step and at Y = bottom − 0x19.
/// - Update 004415E0: once the count reaches 0 (005A9060) the window closes itself (0043E0A0).
/// - Slot 5 is the shared drag 0043E140.
/// </summary>
public sealed class NativeDiscardCountDialog
{
    public const int ExtraHeight = 0x28;
    public const int BottomInset = 0x19;
    public const string DialogText = "Discard from your hand."; // dlg 0xEB

    public int Counter { get; private set; } = NativeYesNoDialog.OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    public int RevealedUnits { get; private set; }

    /// <summary>One native Update with the discards still owed.</summary>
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

    /// <summary>
    /// Card effects that discard from the hand reuse this window through 005BCC70 (kind 1, 005BCDC0 → 005A90E0;
    /// kind 2, cost 005BCE00 → 005A91F0): Graceful Charity (00588260), Tribute to the Doomed and Magic Jammer
    /// (0057D7C0, 1), Darkness Approaches (2), Return of the Doomed (0057DC10, 1). The Cheerful Coffin (00589030)
    /// asks one card per window: dlg 0x29 with OK first, then after each discard, while a Monster is left, the
    /// yes/no dlg 0x28 to go on. Evidence: RE/docs/evidence/v48-handpick*.txt.
    /// </summary>
    public const int CheerfulCoffin = 1025;
    public const int CoffinIntroText = 0x29;
    public const int CoffinContinueText = 0x28;

    /// <summary>True when the card discards one card per window and asks before each further one.</summary>
    public static bool AsksBeforeEachDiscard(int resourceId) => resourceId == CheerfulCoffin;

    public static int FrameHeight(int textBlockHeight)
    {
        int height = textBlockHeight + ExtraHeight;
        return height + (height & 1);
    }

    /// <summary>Centre of card back <paramref name="index"/> of <paramref name="count"/>, for a mini sprite W×H.</summary>
    public static (int X, int Y) CardCenter(int index, int count, int windowWidth, int frameHeight,
        int miniWidth, int miniHeight, int centerX = NativeYesNoDialog.CenterX, int centerY = NativeYesNoDialog.CenterY)
    {
        int step = miniHeight / 2;
        int room = windowWidth - 2 * miniWidth;
        if (count > 0 && room < count * step) step = room / count;
        return (centerX - windowWidth / 2 + miniWidth + index * step, centerY + frameHeight / 2 - BottomInset);
    }
}
