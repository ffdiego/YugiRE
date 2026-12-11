using System.Globalization;

namespace Joey.LookAndFeel;

/// <summary>button_e.txt groups: 0 = OK (the type-0 one-button window, 0043F120), 1/2 = yes/no (0043F740). The option
/// buttons of the type-2/3 window (0043FD20) all use group 3 (`3taku_*`); <see cref="Option0"/> + i is option i.</summary>
public enum NativeYesNoButton { Ok = 0, Yes = 1, No = 2, Option0 = 0x100 }

public enum NativeYesNoButtonFace { Normal, Focus, Pressed }

public readonly record struct NativeDialogRect(int X, int Y, int Width, int Height);

/// <summary>
/// One `duel\dialog\*.txt` resource list: name and the optional integer that
/// the native 8-byte resource entry stores. `?` stays as written; the caller
/// substitutes the locale letter (`e` for the English Joey).
/// </summary>
public static class NativeDialogManifest
{
    public static IReadOnlyList<(string Name, int Value)> Parse(string text)
    {
        List<(string, int)> entries = [];
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Split("//", 2)[0].Trim();
            if (line.Length == 0) continue;
            string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            int value = words.Length > 1
                ? int.Parse(words[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture)
                : 0;
            entries.Add((words[0], value));
        }
        return entries;
    }
}

/// <summary>
/// The native type-1 yes/no window (UI dispatcher 005BF9C0 case 1 →
/// 0043F740; vtable 005DAD68), as a presentation model independent of raylib
/// and of the Core. Every constant below is read from joey_pc.exe
/// (SHA256 db8fe7b7…, VA) or from `j\duel\dialog\dialog.txt` and
/// `button_e.txt`; see docs/plans/VISUALS.md#v33.
///
/// Update order per native tick (0043FB80 → 004880E0 → 0043E280):
/// the counter at +14h starts at 0x100 and loses 0x20 per Update (8 Updates
/// to settle). A click arms the button press animation (+2Ch = 0x100, which
/// the button Draw 0043E9C0 decrements by 0x20 per Draw); the window waits for
/// both press counters to reach 0 (0043FB60) before 0043E0A0 writes the
/// answer and arms closing at -1. Closing loses 0x20 per Update and the
/// object deactivates below -0xFF. Right click / cancel (0043FAF0, input 0x14)
/// closes at once with answer 0 and no button animation.
/// </summary>
public sealed class NativeYesNoDialog
{
    // 00487E70: object+1Ch = DAT_005DB570 (525), object+20h = 300.
    public const int CenterX = 525;
    public const int CenterY = 300;
    public const int OpeningCounter = 0x100;
    public const int CounterStep = 0x20;
    public const int PressCounter = 0x100;
    // 00488140: +30h = text height + (has buttons ? 0x28 : 0), rounded up to even.
    public const int ButtonBand = 0x28;
    // 00488080: text bitmap Y = top + 6, X centered on CenterX.
    public const int TextTopInset = 6;

    /// <summary>0043FD20 creates each option button as `0043E2D0(3, i)`: button_e.txt group 3.</summary>
    public const int OptionGroup = 3;
    // 0043FD20: option i's centre Y offset is text height + 0xE + (i - count) * 0x17 - frame height / 2.
    public const int OptionSpacing = 0x17;
    public const int OptionBelowText = 0xE;

    public static NativeYesNoButton Option(int index) => NativeYesNoButton.Option0 + index;
    public static int? OptionIndex(NativeYesNoButton button) =>
        button >= NativeYesNoButton.Option0 ? button - NativeYesNoButton.Option0 : null;

    /// <summary>The button_e.txt group of a button (its entries are group*4 .. group*4+3).</summary>
    public static int Group(NativeYesNoButton button) => OptionIndex(button) is null ? (int)button : OptionGroup;

    public int Counter { get; private set; } = OpeningCounter;
    public bool Settled => Counter == 0;
    public bool Closing => Counter < 0;
    public bool Closed { get; private set; }
    public bool AnswerPending { get; private set; }
    public bool? Answer { get; private set; }
    /// <summary>The button whose click wrote the answer (an option window's answer is its index, 0043E0A0(i)).</summary>
    public NativeYesNoButton? Chosen { get; private set; }
    public NativeYesNoButton? Hovered { get; private set; }
    public NativeYesNoButton? Held { get; private set; }
    public NativeYesNoButton? Pressed { get; private set; }
    public int PressRemaining { get; private set; }
    /// <summary>Text units revealed: one per Update with the counter at 0 (004880E0).</summary>
    public int RevealedUnits { get; private set; }

    /// <summary>One native Update. Returns true on the Update that writes the answer.</summary>
    public bool Update()
    {
        if (Closed) return false;
        if (Counter > 0)
        {
            Counter -= CounterStep;
            if (Counter == 0) RevealedUnits++;
            return false;
        }
        if (Counter < 0)
        {
            Counter -= CounterStep;
            if (Counter < -0xFF) Closed = true;
            return false;
        }
        if (AnswerPending && PressRemaining == 0)
        {
            BeginClosing(Answer!.Value);
            return true;
        }
        RevealedUnits++;
        return false;
    }

    /// <summary>The button Draw consumes the press counter (0043EE4E).</summary>
    public void AfterButtonsDrawn()
    {
        if (PressRemaining > 0) PressRemaining -= CounterStep;
    }

    public void SetHover(NativeYesNoButton? button)
    {
        if (!Settled || AnswerPending) return;
        Hovered = button;
        if (button is null) Held = null;
    }

    /// <summary>0043E780: press over a button, release over the same button to click.</summary>
    public void PointerDown()
    {
        if (Settled && !AnswerPending && Hovered is { } button) Held = button;
    }

    public void PointerUp()
    {
        if (!Settled || AnswerPending || Held is not { } button) return;
        Held = null;
        if (Hovered == button) Click(button);
    }

    /// <summary>0043E5E0 + 0043FB80: click arms the press animation; answer waits for it.</summary>
    public void Click(NativeYesNoButton button)
    {
        if (!Settled || AnswerPending) return;
        Pressed = button;
        PressRemaining = PressCounter;
        Chosen = button;
        Answer = button == NativeYesNoButton.Yes;
        AnswerPending = true;
    }

    /// <summary>0043FAF0: cancel input closes immediately with answer 0 (No).</summary>
    public bool Cancel()
    {
        if (!Settled || AnswerPending) return false;
        Answer = false;
        BeginClosing(false);
        return true;
    }

    private void BeginClosing(bool answer)
    {
        Answer = answer;
        AnswerPending = false;
        Counter = -1;
    }

    /// <summary>Text and buttons are drawn only while settled (00488100, 0043FCE0).</summary>
    public bool DrawsContents => Counter == 0;

    /// <summary>
    /// Exact 004884C0 vertical offset. Opening (counter &gt; 0): a linear drop
    /// from -600 for the first half, then a 32-pixel cosine hop. Closing
    /// (counter &lt; 0): a cosine rise off the top of the screen.
    /// </summary>
    public static int VerticalOffset(int counter, ReadOnlySpan<int> cosine)
    {
        if (cosine.Length != NativeCosineCapture.SampleCount)
            throw new ArgumentException("Expected 512 native cosine samples.", nameof(cosine));
        if (counter == 0) return 0;
        if (counter < 0)
        {
            int index = ((counter + 0x100) / 2 - 0x80) & 0x1ff;
            return (int)(((long)cosine[index] * 600) >> 16) - 600;
        }
        int elapsed = 0x100 - counter;
        if (elapsed < 0x80)
        {
            int value = (elapsed * 3 - 0x180) * 200;
            return value / 128; // CDQ/AND 7F/SAR 7 truncates toward zero.
        }
        return (int)((-(long)cosine[(elapsed * 2 + 0x80) & 0x1ff] << 5) >> 16);
    }

    /// <summary>00488140: frame height for a text bitmap of the given height. The 0x28 band is added when the base
    /// constructor 00487E70 got a nonzero mode (OK 0043F120 and yes/no 0043F740 pass 2; the option window 0043FD20 passes 0).</summary>
    public static int FrameHeight(int textBlockHeight, bool buttonBand = true)
    {
        int height = textBlockHeight + (buttonBand ? ButtonBand : 0);
        return height + (height & 1);
    }

    /// <summary>
    /// 0043FD20 + 0043E5B0: option <paramref name="index"/> of <paramref name="count"/> is centred at
    /// (cx + X, cy + Y + textHeight + 0xE + (index - count) * 0x17 - frameHeight / 2), X/Y being entries 12/13 of
    /// button_e.txt (0 for `3taku_*`): the buttons sit on the last <paramref name="count"/> lines of the text.
    /// </summary>
    public static (int X, int Y) OptionCenter(int frameHeight, int textBlockHeight, int index, int count, int offsetX, int offsetY) =>
        (CenterX + offsetX,
         CenterY + offsetY + textBlockHeight + OptionBelowText + (index - count) * OptionSpacing - frameHeight / 2);

    /// <summary>
    /// 00488350 base piece: `dial_base.bmp` cropped to height+areaY, drawn at
    /// (cx - w/2, top - areaY), where areaY = dialog.txt value % 1000.
    /// </summary>
    public static NativeDialogRect BaseRect(int centerY, int frameHeight, int baseWidth, int areaValue)
    {
        int areaY = areaValue % 1000;
        int top = centerY - frameHeight / 2;
        return new(CenterX - baseWidth / 2, top - areaY, baseWidth, frameHeight + areaY);
    }

    /// <summary>00488350 bottom piece: drawn at (cx - baseW/2, bottom - value).</summary>
    public static (int X, int Y) BottomOrigin(int centerY, int frameHeight, int baseWidth, int bottomValue)
    {
        int top = centerY - frameHeight / 2;
        return (CenterX - baseWidth / 2, top + frameHeight - bottomValue);
    }

    /// <summary>00488080: text bitmap origin.</summary>
    public static (int X, int Y) TextOrigin(int frameHeight, int textWidth) =>
        (CenterX - textWidth / 2, CenterY - frameHeight / 2 + TextTopInset);

    /// <summary>
    /// 0043F740 + 0043E5B0: a button's centre is (cx + X, cy + h/2 + Y), the
    /// X/Y values being entries id*4 and id*4+1 of button_e.txt.
    /// </summary>
    public static (int X, int Y) ButtonCenter(int frameHeight, int offsetX, int offsetY) =>
        (CenterX + offsetX, CenterY + frameHeight / 2 + offsetY);

    /// <summary>0043EE43..0043F0DB: face index within the button's four entries.</summary>
    public NativeYesNoButtonFace Face(NativeYesNoButton button) =>
        Pressed == button && PressRemaining > 0 ? NativeYesNoButtonFace.Pressed :
        Hovered != button || AnswerPending ? NativeYesNoButtonFace.Normal :
        Held == button ? NativeYesNoButtonFace.Pressed : NativeYesNoButtonFace.Focus;

    /// <summary>Entry offset within the id*4 group: normal +1, focus +2, pressed +3.</summary>
    public static int FaceEntry(NativeYesNoButtonFace face) => face switch
    {
        NativeYesNoButtonFace.Focus => 2,
        NativeYesNoButtonFace.Pressed => 3,
        _ => 1
    };

    /// <summary>
    /// 0043EED2: during the press animation the circle frame is
    /// 0x11 + min((0xE0 - counter) / 32, 3), counter already decremented,
    /// drawn at (centre - w/2 + entry(id*4+2), centre - h/2).
    /// Returns null when no circle is drawn this Draw.
    /// </summary>
    public int? CircleFrame(NativeYesNoButton button)
    {
        if (Pressed != button || PressRemaining <= 0) return null;
        int counter = PressRemaining - CounterStep;
        return Math.Min((0xE0 - counter) / 32, 3);
    }
}
