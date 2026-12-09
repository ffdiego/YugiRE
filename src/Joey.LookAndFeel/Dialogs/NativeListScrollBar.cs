using System.Globalization;

namespace Joey.LookAndFeel;

public readonly record struct NativeScrollSprite(string Resource, int OffsetX, int OffsetY);

/// <summary>
/// The scroll bar of the native lists (object at list +1C0h, vtable 005DAC0C over the generic bar 004867F0/
/// 004869A0), read from joey_pc.exe (db8fe7b7…, VA). Horizontal, shown only when the list holds more than five
/// cards (+3Ch); its position is the list's first visible card, 0..total−5 (0043A457), page 5 (0043BBAA).
///
/// - Manifest (`*_scroll*.txt`, 0043BA30): line 0 is the bar sprite and a number decoded as thickness
///   = v / 10⁷, button = v / 10⁵ % 100, box = v / 1000 % 100, bar = v % 1000 (0043BBB1..0043BC06); then box, left,
///   right, left lit, right lit, left pressed, right pressed, each with a display offset xxxyyy that is
///   subtracted from the drawn position.
/// - Placement (0043A42F + 0043BC40): the bar centre is the list centre X and the background top + the parent
///   manifest's third number (bar centre Y); its left end x0 = cx − (bar + 2·button)/2, top y0 = centre − thickness/2.
/// - Hit test (004867F0): across the bar 0 ≤ y − y0 &lt; thickness; along it, the left button (−1), the track
///   before the box (−2), the box (3), the track after it (2), the right button (1).
/// - Update (004869A0): with the button up everything resets. A press on a region keeps it; while the pointer
///   stays on it, the first Update steps (±1 card on a button, ±page on the track) and, after 16 Updates, every
///   Update steps again. A pressed box follows the pointer along the track.
/// - Draw (0043BDE0, not the fusion mode 1): bar sprite centred on the list at y0; box at x0 + button + box
///   position; arrows at x0 and x0 + button + bar, sprite 2/3 + 2 per (pressed here, hovered here).
/// </summary>
public sealed class NativeListScrollBar
{
    public const int Page = 5, RepeatDelay = 0x10;

    public int Thickness { get; }
    public int Button { get; }
    public int Box { get; }
    public int Bar { get; }
    public IReadOnlyList<NativeScrollSprite> Sprites { get; }

    public int Position { get; private set; }
    public int Maximum { get; private set; }
    /// <summary>+24h: region under the pointer (0 none).</summary>
    public int Hovered { get; private set; }
    /// <summary>+2Ch: region held since the press.</summary>
    public int Pressed { get; private set; }
    /// <summary>+28h: region being stepped this Update (pressed and hovered).</summary>
    public int Active { get; private set; }
    int counter, dragBox, grab = -1;

    NativeListScrollBar(int thickness, int button, int box, int bar, IReadOnlyList<NativeScrollSprite> sprites)
    {
        Thickness = thickness;
        Button = button;
        Box = box;
        Bar = bar;
        Sprites = sprites;
    }

    public static NativeListScrollBar Parse(string text, string prefix)
    {
        List<(string Resource, int Value)> lines = [];
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Split("//", 2)[0].Trim();
            if (line.Length == 0) continue;
            string[] words = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length != 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                throw new InvalidDataException("Unsupported scroll manifest record: " + line);
            lines.Add((prefix + words[0], value));
        }
        if (lines.Count != 8) throw new InvalidDataException("Expected eight scroll manifest records.");
        int v = lines[0].Value;
        var sprites = lines.Select(l => new NativeScrollSprite(l.Resource, l.Value / 1000, l.Value % 1000)).ToArray();
        sprites[0] = sprites[0] with { OffsetX = 0, OffsetY = 0 };
        return new(v / 10_000_000, v / 100_000 % 100, v / 1000 % 100, v % 1000, sprites);
    }

    public static bool IsBlank(string resource) =>
        resource.EndsWith(@"\null.bmp", StringComparison.OrdinalIgnoreCase);

    public void SetRange(int totalCards) => Maximum = Math.Max(0, totalCards - NativeSelectionWindow.VisibleSlots);

    public void SetPosition(int position) => Position = Math.Clamp(position, 0, Maximum);

    public int Length => Bar + 2 * Button;

    public static (int X, int Y) Origin(NativeListScrollBar bar, int centerX, int backgroundTop, int barCenterY) =>
        (centerX - bar.Length / 2, backgroundTop + barCenterY - bar.Thickness / 2);

    /// <summary>Box offset from the track start (0043BEB1, 004867F0).</summary>
    public int BoxPosition()
    {
        if (Pressed == 3) return dragBox;
        int range = Maximum;
        return range == 0 ? 0 : ((Bar - Box) * Position + range / 2) / range;
    }

    /// <summary>004867F0, relative to the bar origin.</summary>
    public int Region(int along, int across)
    {
        if (across < 0 || across >= Thickness || along < 0 || along >= Length) return 0;
        int box = BoxPosition();
        if (along < Button) return -1;
        if (along >= Bar + Button) return 1;
        if (along < Button + box) return -2;
        if (along >= Box + Button + box) return 2;
        if (Pressed != 3) dragBox = box;
        return 3;
    }

    /// <summary>
    /// One 004869A0 Update. <paramref name="along"/>/<paramref name="across"/> are relative to the bar origin.
    /// Returns true when the press was taken by the bar (0043E140 must not grab the window).
    /// </summary>
    public bool Update(int along, int across, bool held, bool pressed)
    {
        if (Maximum == 0) return false;
        Hovered = Region(along, across);
        Active = 0;
        if (!held)
        {
            Pressed = 0;
            dragBox = 0;
            grab = -1;
            return false;
        }
        if (Pressed == 3)
        {
            Hovered = 3;
            int d = along - (Button + grab), track = Bar - Box;
            if (d < 1) (dragBox, Position) = (0, 0);
            else if (d < track) (dragBox, Position) = (d, (track / 2 + Maximum * d) / track);
            else (dragBox, Position) = (track, Maximum);
            return false;
        }
        bool taken = false;
        if (Hovered != 0 && pressed)
        {
            counter = 0;
            Pressed = Hovered;
            if (Hovered == 3) grab = along - Button - dragBox;
            taken = true;
        }
        if (Pressed != Hovered || Pressed == 0) return taken;
        if ((counter & 0xF) == 0)
            Position = Hovered switch
            {
                1 => Position + (Position < Maximum ? 1 : 0),
                -1 => Position - (Position > 0 ? 1 : 0),
                2 => Math.Min(Position + Page, Maximum),
                -2 => Math.Max(Position - Page, 0),
                _ => Position
            };
        Active = Hovered;
        counter += counter < RepeatDelay ? 1 : 0;
        return taken;
    }

    /// <summary>0043C0A5..0043C1E8: arrow sprite index for side −1 (left) or 1 (right).</summary>
    public int ArrowSprite(int side) =>
        (side < 0 ? 2 : 3) + 2 * ((Active == side ? 1 : 0) + (Hovered == side ? 1 : 0));
}
