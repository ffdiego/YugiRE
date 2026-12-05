namespace Joey.LookAndFeel;

/// <summary>
/// Recovered from the detail object at 0041BE80 and its text builder
/// 0041B3E0. The original English detail is a GDI rich-text surface,
/// not an 8x8 raylib font or the numeric duel_font* atlases.
/// </summary>
public static class NativeDetailPanel
{
    // Object fields 0x6F..0x72 from 0041BE80:
    // left X, top Y, RIGHT X and bottom Y. 0041B3E0 sets the child
    // text control width to (0x71 - 0x6F) = 184 - 8 = 176.
    public const int TextX = 8;
    public const int TextY = 365;
    public const int TextRight = 184;
    public const int TextBottom = 526;
    public const int TextWidth = TextRight - TextX;
    public const int TextHeight = TextBottom - TextY;

    // The original DAT card front/back is 200x290, drawn 1:1. Five Proton
    // captures (RE/scripts/proton_capture.sh) put its outline at x=2..201 and
    // y=74..363, one pixel above the text window (0041BE80: y=365). The
    // static Draw that places the picture is not yet identified.
    public static CardBounds PreviewBounds => new(2, 74, 200, 290);

    // 0041C920 sets the scroll widget origin, using virtual SetPosition.
    public const int ScrollWidgetX = 186;
    public const int ScrollWidgetY = 364;

    // 0041B3E0 -> 00544B20 sets 14px GDI line height in non-Japanese mode.
    public const int EnglishTextSize = 14;
    public const int EnglishLineAdvance = 14;
    public const string EnglishFace = "Courier New";

    // Original COLORREF values from 0041BE80, not arbitrary client colors.
    public const uint NameColorRef = 0x00101010;
    public const uint StatsColorRef = 0x001E49B4;
    public const uint DescriptionColorRef = 0x000B586E;

    public static (byte R, byte G, byte B) DecodeColorRef(uint colorRef) =>
        ((byte)(colorRef & 0xff),
         (byte)((colorRef >> 8) & 0xff),
         (byte)((colorRef >> 16) & 0xff));

    public enum LineKind { Name, Stats, Description }

    public readonly record struct TextLine(string Value, LineKind Kind);

    /// <summary>
    /// Produce laid-out paragraphs in the sequence emitted by the native
    /// 0041B3E0 builder: title, optional attack/defense, card description.
    /// Actual pixel widths are delegated to the loaded GDI-face font;
    /// splitting a long token avoids overflowing the native 184px viewport.
    /// </summary>
    public static IReadOnlyList<TextLine> Wrap(
        string name, string? stats, string description,
        Func<string, int> measure, int width = TextWidth)
    {
        ArgumentNullException.ThrowIfNull(measure);
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        var lines = new List<TextLine>();
        AddParagraphs(name ?? "", LineKind.Name);
        if (!string.IsNullOrWhiteSpace(stats)) AddParagraphs(stats, LineKind.Stats);
        AddParagraphs(description ?? "", LineKind.Description);
        return lines;

        void AddParagraphs(string source, LineKind kind)
        {
            foreach (string paragraph in source.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
            {
                string current = "";
                foreach (string word in paragraph.Split((char[]?)null,
                             StringSplitOptions.RemoveEmptyEntries))
                {
                    string proposed = current.Length == 0 ? word : current + " " + word;
                    if (measure(proposed) <= width)
                    {
                        current = proposed;
                        continue;
                    }

                    if (current.Length != 0)
                    {
                        lines.Add(new(current, kind));
                        current = "";
                    }

                    foreach (char character in word)
                    {
                        string combined = current + character;
                        if (current.Length > 0 && measure(combined) > width)
                        {
                            lines.Add(new(current, kind));
                            current = "";
                        }
                        current += character;
                    }
                }
                // Preserve deliberate line breaks, including empty lines.
                lines.Add(new(current, kind));
            }
        }
    }

    // 0041B3E0: a monster's second paragraph is "[Type]" (colour 0x1E49B4, the type name being dialog
    // text 500 + type: dlg 501..520 in dlg_texteng.bin), not its ATK/DEF. "ATK/%4d DEF/%4d" (005EB914)
    // goes to a separate bold surface (weight 700, 14px in English) that 0041BB40 draws below the
    // scrolling text, right-aligned at x=184, with the Attribute and Type icons of icon.txt on the left.
    private static readonly string[] typeNames =
    [
        "Dragon", "Zombie", "Fiend", "Pyro", "Sea Serpent", "Rock", "Machine", "Fish", "Dinosaur", "Insect",
        "Beast", "Beast-Warrior", "Plant", "Aqua", "Warrior", "Winged Beast", "Fairy", "Spellcaster", "Thunder", "Reptile",
    ];

    public static string? TypeLine(int classCode) =>
        classCode is >= 1 and <= 20 ? $"[{typeNames[classCode - 1]}]" : null;

    public static string StatsText(int attack, int defense) => $"ATK/{attack,4} DEF/{defense,4}";

    /// <summary>0041A800 [0x6E]: height of the monster row below the text.</summary>
    public const int BottomRowHeight = 14;
    public const int BottomRowY = TextBottom - BottomRowHeight;      // 0041BB40: [0x72] - [0x6E]
    public const int AttributeIconX = TextX - 1;                     // [0x6F] - 1
    public const int TypeIconX = TextX + 15;                         // [0x6F] + 15
    public const int StatsRight = TextRight;                         // [0x71], text right-aligned
    public const uint StatsTextColorRef = DescriptionColorRef;       // 0041A800/0041BE80 [0x76]
    public const string AttributeIcons = @"j\duel\card\icon_zokusei.bmp";
    public const string TypeIcons = @"j\duel\card\icon_syuzoku.bmp";
    public const int AttributeIconFrames = 10, TypeIconFrames = 20, IconSize = 16;

    /// <summary>00402650: Traps 9, Spells 8, monsters the attribute bits 29..31; frame = code - 1.</summary>
    public static int AttributeCode(int classCode, uint properties) =>
        classCode == 21 ? 9 : classCode == 22 ? 8 : (int)(properties >> 29);

    /// <summary>0041B320 / 0041BB40: the monster row takes 1 + 14 pixels from the text viewport.</summary>
    public static int TextBottomFor(bool monster) => monster ? TextBottom - BottomRowHeight - 1 : TextBottom;

    public static int VisibleLineCount(bool monster) => (TextBottomFor(monster) - TextY) / EnglishLineAdvance;

    public static int VisibleLineCount(int lineHeight = EnglishLineAdvance)
    {
        if (lineHeight <= 0) throw new ArgumentOutOfRangeException(nameof(lineHeight));
        return TextHeight / lineHeight;
    }

    public static int ClampScroll(int requested, int lineCount, int visibleLines) =>
        Math.Clamp(requested, 0, Math.Max(0, lineCount - visibleLines));
}
