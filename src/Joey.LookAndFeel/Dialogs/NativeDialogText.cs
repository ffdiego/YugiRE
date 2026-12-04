using System.Text;

namespace Joey.LookAndFeel;

public readonly record struct NativeDialogTextRun(string Text, int Color);

/// <summary>
/// Dialog strings from dlg_texteng.bin carry `@n` colour switches
/// (`@0` back to the default). This splits them into runs; the colours
/// themselves are a separate, evidenced palette.
/// </summary>
public static class NativeDialogText
{
    // 00487E70 sizes the window from the text bitmap height + 0x0C.
    public const int BlockPadding = 0x0C;
    // 005630F0(0x12) in 00487E70.
    public const int FontSize = 0x12;
    // Capture 81: one line gives a 74-px frame (22 + 0x0C + 0x28), two give 96.
    public const int LineHeight = 22;

    /// <summary>
    /// 005BF590 replaces `@n` with entry n of the table at 005DD9AC
    /// (`@0` = `&lt;/FONT&gt;`) before the GDI renderer parses the tags; untagged
    /// text is white in the capture. Returns (R, G, B).
    /// </summary>
    public static (byte R, byte G, byte B) Color(int tag) => tag switch
    {
        1 => (0xff, 0xff, 0xff),
        2 => (0x8c, 0xff, 0xd8),
        3 => (0xfa, 0x8f, 0xe2),
        4 => (0xff, 0x00, 0xff),
        5 => (0x00, 0xff, 0x00),
        6 => (0xff, 0xff, 0x00),
        7 => (0x35, 0x60, 0xdc),
        8 => (0x00, 0x00, 0x00),
        9 => (0x80, 0x80, 0x80),
        _ => (0xff, 0xff, 0xff)
    };

    public static IReadOnlyList<NativeDialogTextRun> Runs(string text)
    {
        List<NativeDialogTextRun> runs = [];
        var current = new StringBuilder();
        int color = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '@' && i + 1 < text.Length && char.IsAsciiDigit(text[i + 1]))
            {
                if (current.Length > 0) runs.Add(new(current.ToString(), color));
                current.Clear();
                color = text[++i] - '0';
                continue;
            }
            current.Append(text[i]);
        }
        if (current.Length > 0) runs.Add(new(current.ToString(), color));
        return runs;
    }

    public static string Plain(string text) => string.Concat(Runs(text).Select(run => run.Text));

    /// <summary>
    /// Greedy word wrap of coloured runs to a pixel width, measured by the
    /// caller's font. Returns lines as run lists.
    /// </summary>
    public static List<List<NativeDialogTextRun>> Wrap(string text, int maxWidth, Func<string, int> measure)
    {
        List<List<NativeDialogTextRun>> lines = [[]];
        string lineText = "";
        foreach (var run in Runs(text))
        {
            foreach (string token in Tokens(run.Text))
            {
                if (token == "\n")
                {
                    // 005BF590 turns "\n" into <BR>: a forced line break.
                    lines.Add([]);
                    lineText = "";
                    continue;
                }
                string candidate = lineText + token;
                if (lineText.Length > 0 && token.Trim().Length > 0 && measure(candidate.TrimEnd()) > maxWidth)
                {
                    lines.Add([]);
                    lineText = "";
                    if (token.Trim().Length == 0) continue;
                }
                if (lineText.Length == 0 && token.Trim().Length == 0) continue;
                lines[^1].Add(new(token, run.Color));
                lineText += token;
            }
        }
        return lines;
    }

    /// <summary>
    /// Capture 81: the text object reveals one unit per settled Update
    /// (004880E0 -> +48h vtable+10h(1)). Units end at a space or after a
    /// hyphen ("Quick-" then "play"). Returns the visible prefix of each
    /// wrapped line for the given number of revealed units.
    /// </summary>
    public static List<List<NativeDialogTextRun>> Reveal(
        List<List<NativeDialogTextRun>> lines, int units)
    {
        List<List<NativeDialogTextRun>> shown = [];
        foreach (var line in lines)
        {
            List<NativeDialogTextRun> visible = [];
            shown.Add(visible);
            foreach (var run in line)
            {
                if (run.Text.Trim().Length == 0)
                {
                    if (units > 0) visible.Add(run);
                    continue;
                }
                foreach (string part in RevealParts(run.Text))
                {
                    if (units <= 0) return shown;
                    visible.Add(run with { Text = part });
                    units--;
                }
            }
        }
        return shown;
    }

    public static int RevealUnitCount(List<List<NativeDialogTextRun>> lines) =>
        lines.Sum(line => line.Where(run => run.Text.Trim().Length > 0)
                              .Sum(run => RevealParts(run.Text).Count()));

    private static IEnumerable<string> RevealParts(string word)
    {
        int start = 0;
        for (int i = 0; i < word.Length; i++)
            if (word[i] == '-' && i + 1 < word.Length)
            {
                yield return word[start..(i + 1)];
                start = i + 1;
            }
        yield return word[start..];
    }

    private static IEnumerable<string> Tokens(string text)
    {
        int start = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i == text.Length || text[i] == ' ' || text[i] == '\n')
            {
                if (i > start) yield return text[start..i];
                if (i < text.Length) yield return text[i] == '\n' ? "\n" : " ";
                start = i + 1;
            }
        }
    }
}
