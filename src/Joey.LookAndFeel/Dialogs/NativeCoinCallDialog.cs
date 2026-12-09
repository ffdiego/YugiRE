namespace Joey.LookAndFeel;

/// <summary>
/// The native type-7 coin call window (UI dispatcher 005BF9A0(7) → constructor 004409F0, vtable 005DAE18), as a
/// presentation model independent of raylib and of the Core. Read from joey_pc.exe (SHA256 db8fe7b7…, VA):
///
/// - The frame, opening drop, text reveal and closing rise are the shared dialog base of the type-1 yes/no window
///   (00487E70, Update 004880E0, Draw 00488100, offset 004884C0): see <see cref="NativeYesNoDialog"/>. The text is
///   dlg 0x38 "Coin-toss Selection:"; the window has no buttons (00487E70(text, 0)), so 00488140 adds no 0x28
///   band, and the constructor asks for the text block + 0x32.
/// - Two coins from `duel\effect\coin.txt` key 0, `coin_rotate.bmp`, a 14-frame strip: frame 6 for call 0 (left)
///   and frame 13 for call 1 (right) (00441089: (i ? 7 : 0) + 6), centred at X 525 - 50 + 100·i and 25 pixels
///   above the frame's bottom (00441119..0044113B), drawn only once the window has settled (00441012).
/// - The coin under the pointer (+174h, 00440D70 hit test on the frame's opaque pixels) is drawn at full
///   intensity (+4Ch); the other, and the hovered one while bit 1 of the blink counter is set, at intensity 0x80
///   (+48h) (004410B6..004411DE).
/// - A click (or the confirm key) on the hovered coin writes the call at +10h and sets +19h (00440F2F); from then
///   on each Update adds 1 to +178h (00440F8F) and the window is done at 16 (00440F70). 0044EF40 ignores the codes
///   0 and 1 it sends: there is no sound.
/// - Left/right keys put the pointer on the left/right coin (00440FA5..00440FEC).
/// </summary>
public sealed class NativeCoinCallDialog
{
    public const int CoinFrames = 14;
    public const int SpacingX = 0x64;
    public const int FirstOffsetX = -0x32;
    public const int BottomInset = 0x19;
    public const int ExtraHeight = 0x32;
    public const int DoneUpdates = 16;
    public const int DimIntensity = 0x80;

    public int Counter { get; private set; } = NativeYesNoDialog.OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    /// <summary>Text units revealed: one per Update with the counter at 0 (004880E0).</summary>
    public int RevealedUnits { get; private set; }
    /// <summary>+174h: the coin under the pointer (0 left, 1 right), kept once a call is made.</summary>
    public int? Hovered { get; private set; }
    /// <summary>+10h: the call (0 left, 1 right).</summary>
    public int? Call { get; private set; }
    /// <summary>+178h: Updates since the call.</summary>
    public int ChosenUpdates { get; private set; }

    /// <summary>One native Update. Returns true on the Update that ends the window with the call.</summary>
    public bool Update()
    {
        if (Closed) return false;
        if (Counter > 0)
        {
            Counter -= NativeYesNoDialog.CounterStep;
            if (Counter == 0) RevealedUnits++;
            return false;
        }
        if (Counter < 0)
        {
            Counter -= NativeYesNoDialog.CounterStep;
            if (Counter < -0xFF) Closed = true;
            return false;
        }
        RevealedUnits++;
        if (Call is null) return false;
        if (++ChosenUpdates < DoneUpdates) return false;
        Counter = -1; // done (00440F70): the dispatcher takes the call and the base closes the window
        return true;
    }

    public bool AcceptsInput => Settled && Call is null;

    public void SetHover(int? coin)
    {
        if (AcceptsInput) Hovered = coin is 0 or 1 ? coin : null;
    }

    /// <summary>00440F05: the click lands on the coin under the pointer.</summary>
    public bool Click()
    {
        if (!AcceptsInput || Hovered is not int coin) return false;
        Call = coin;
        return true;
    }

    public static int Frame(int coin) => coin == 0 ? 6 : 13;

    /// <summary>Full intensity for the hovered coin, except on blink Updates after the call.</summary>
    public bool Bright(int coin) => Hovered == coin && (ChosenUpdates & 2) == 0;

    /// <summary>00488140 for this window: no button band; even height.</summary>
    public static int FrameHeight(int textBlockHeight)
    {
        int height = textBlockHeight + ExtraHeight;
        return height + (height & 1);
    }

    /// <summary>Top-left of coin <paramref name="coin"/> on screen for a strip frame of the given size.</summary>
    public static (int X, int Y) CoinOrigin(int coin, int frameHeight, int frameWidth, int height) =>
        (NativeYesNoDialog.CenterX - frameWidth / 2 + FirstOffsetX + SpacingX * coin,
         frameHeight / 2 - height / 2 + NativeYesNoDialog.CenterY - BottomInset);
}
