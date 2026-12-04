namespace Joey.LookAndFeel;

/// <summary>
/// The native type-6 window "Select display position of card." (dlg 0xF7): UI dispatcher
/// 005BF9C0 case 6 → 004404E0, vtable 005DADE0, on the same dialog base 00487E70 as the
/// yes/no window (opening/closing counter and vertical slide of <see cref="NativeYesNoDialog"/>).
/// Shown for the human by the generic Special Summon processor (005AB830 kinds 2 and 5 →
/// 005AC870/005AD210); the answer is the card index: 0 Attack, 1 Defense.
///
/// Two field card objects (0xB8 bytes, ctor 00440690) replace the buttons: card 0 face-up in
/// Attack, card 1 in Defense, face-up unless the summon allows face-down (descriptor bit 15
/// from the request's face-up flag, 005BF9C0). Their centres are (525 − 50 + 100·i,
/// 300 + height/2 − 50), height = text + 100 (004404E0, 00440970).
/// A click (00440820) or Enter marks the card (obj+18h = 1, obj+1Ch = 0x100, decide.wav);
/// the card Update 00418B60 lowers obj+1Ch by 0x10 per Update, so the window waits 16
/// Updates (004408D0) before closing with that answer. While marked, the card blinks with
/// a 0x40 white overlay when bit 5 of obj+1Ch is set (00418EF0); a hovered card shows the
/// field selection frame. Left/right keys (00440900) warp the pointer to a card (cursor.wav).
/// </summary>
public sealed class NativePositionDialog
{
    public const int CardSpacing = 100, CardOffset = 50, CardBand = 100;
    public const int SelectCounter = 0x100, SelectStep = 0x10;

    public int Counter { get; private set; } = NativeYesNoDialog.OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    public bool DrawsContents => Counter == 0;
    public int? Hovered { get; private set; }
    public int? Selected { get; private set; }
    public int SelectRemaining { get; private set; }
    public int RevealedUnits { get; private set; }

    /// <summary>The chosen index once closing starts: 0 Attack, 1 Defense.</summary>
    public int? Answer => Closing ? Selected : null;

    public static int FrameHeight(int textBlockHeight)
    {
        int height = textBlockHeight + CardBand;
        return height + (height & 1);
    }

    public static (int X, int Y) CardCenter(int index, int centerY, int frameHeight) =>
        (NativeYesNoDialog.CenterX - CardOffset + CardSpacing * index, centerY + frameHeight / 2 - CardOffset);

    public bool Blinking(int index) => Selected == index && SelectRemaining > 0 && ((SelectRemaining >> 5) & 1) != 0;

    public void SetHover(int? index)
    {
        if (Settled && Selected is null) Hovered = index;
    }

    public bool Select(int index)
    {
        if (!Settled || Selected is not null || index is < 0 or > 1) return false;
        Selected = index;
        SelectRemaining = SelectCounter;
        return true;
    }

    /// <summary>One native Update. Returns true on the Update that starts closing (answer written).</summary>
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
        if (Selected is null) return false;
        SelectRemaining = Math.Max(0, SelectRemaining - SelectStep);
        if (SelectRemaining > 0) return false;
        Counter = -1;
        return true;
    }
}
