using System.Globalization;

namespace Joey.LookAndFeel;

/// <summary>
/// A Joey bust reaction (bust_up/reactionNN.txt) as the Draw 00416BC0 composes it
/// (RE/docs/evidence/reaction-draw-416bc0.txt; contract in native-joey-reaction-audio V31.11).
/// Rows 0..4: base bitmap at the origin and the four corners of the quad it is clipped to (00417F40/005203C0 map the
/// same points on the source and the screen: a clip, not a warp). Two layer groups, headers on rows 5 and 8, value
/// flag*1000 + code, layers from the next row on. Only the codes the reveal/activation reactions need are ported:
/// 1/2/9 without flag, 3/8, 10, 4, 11 and 12; any other code (5, 6, 7, 13, a flagged 1/2/9) is refused by Parse.
/// </summary>
public sealed class NativeReactionBank
{
    public sealed record Row(string? Resource, int Value)
    {
        public CardPoint Offset => new(Value / 1000, Value % 1000);
    }

    public readonly record struct Layer(string Resource, CardPoint Position);

    public int Reaction { get; }
    public CardPoint Origin { get; }
    public string BaseResource { get; }
    /// <summary>Clip quad on the screen: top-left, top-right, bottom-left, bottom-right (rows 1..4 plus the origin).</summary>
    public CardPoint[] Corners { get; }
    private readonly Row[] rows;

    private NativeReactionBank(int reaction, Row[] rows)
    {
        Reaction = reaction;
        this.rows = rows;
        Origin = rows[0].Offset;
        BaseResource = rows[0].Resource ?? throw new InvalidDataException("Reaction base bitmap missing.");
        Corners = [.. Enumerable.Range(1, 4).Select(row => Add(Origin, rows[row].Offset))];
    }

    public static string Manifest(int reaction) =>
        NativeJoeyCinematicRouting.Prefix + $"reaction{reaction:00}.txt";

    public IEnumerable<string> Resources =>
        rows.Select(row => row.Resource).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase);

    public static NativeReactionBank Parse(int reaction, string text, IEnumerable<string> archiveNames)
    {
        var names = new HashSet<string>(archiveNames, StringComparer.OrdinalIgnoreCase);
        var rows = new List<Row>();
        foreach (var line in text.Split('\n'))
        {
            var words = line.Split("//", 2)[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            if (words.Length != 2 || !int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                throw new InvalidDataException($"Invalid reaction{reaction:00} row {rows.Count}.");
            string? resource = null;
            if (!words[0].Equals("null.bmp", StringComparison.OrdinalIgnoreCase))
            {
                resource = NativeJoeyCinematicRouting.Prefix + words[0].Replace('/', '\\');
                if (!names.Contains(resource))
                    throw new InvalidDataException($"Missing reaction{reaction:00} bitmap at row {rows.Count}: {resource}");
            }
            rows.Add(new(resource, value));
        }
        if (rows.Count < 9) throw new InvalidDataException($"Incomplete reaction{reaction:00} manifest.");
        foreach (int header in (int[])[5, 8])
        {
            if (rows[header].Resource is not null)
                throw new InvalidDataException($"Reaction{reaction:00} row {header} is not a group header.");
            int code = rows[header].Value % 1000, flag = rows[header].Value / 1000;
            bool supported = code switch
            {
                1 or 2 or 9 => flag == 0,
                3 or 8 or 10 or 4 or 11 or 12 => true,
                _ => false
            };
            if (!supported)
                throw new NotSupportedException($"Reaction{reaction:00} group code {rows[header].Value} is not ported.");
        }
        return new(reaction, [.. rows]);
    }

    /// <summary>00416B80: the primary voice length in ms divided by 33; 32 when there is no length.</summary>
    public static int VoiceUpdates(double? voiceMilliseconds)
    {
        int updates = voiceMilliseconds is { } ms ? (int)ms / 33 : 0;
        return updates < 1 ? 32 : updates;
    }

    /// <summary>The layers drawn over the base for one Draw: counter = reaction counter (8 per Update), scene = the
    /// global scene state 005F2FB4, voiceUpdates = <see cref="VoiceUpdates"/>.</summary>
    public IReadOnlyList<Layer> Sample(int counter, uint scene, int voiceUpdates)
    {
        var drawn = new List<Layer>();
        int t = counter / 8;
        int start = Math.Min(voiceUpdates / 2, 16);
        void Draw(int row, CardPoint? at = null)
        {
            if (row < rows.Length && rows[row].Resource is { } resource)
                drawn.Add(new(resource, at ?? Add(Origin, rows[row].Offset)));
        }
        for (int group = 0; group < 2; group++)
        {
            int header = 5 + 3 * group, first = header + 1;
            int value = rows[header].Value, code = value % 1000;
            switch (code)
            {
                case 1 or 2 or 9:
                {
                    int pick = ((scene >> 1) & 3) switch { 0 => -1, 2 => 1, _ => 0 };
                    if (code == 2 && (scene & 0x18) != 0) break;
                    if (code == 9) pick = (scene & 0x18) != 0 ? 1 : -pick;
                    if (pick >= 0) Draw(first + pick);
                    break;
                }
                case 3 or 8 or 10:
                {
                    if (t < start) break;
                    int frames = Math.Max(2, value / 1000);
                    int frame = Math.Min((t - start) / 2, frames - 1);
                    if (code == 10) Draw(first + 2 + frame);
                    Draw(first + frame);
                    break;
                }
                case 4:
                    if (voiceUpdates / 2 <= t) Draw(first);
                    break;
                case 11:
                {
                    int weight = t < start ? (t << 8) / Math.Max(1, start) : 0x100;
                    CardPoint a = rows[first].Offset, b = rows[first + 1].Offset;
                    Draw(first, Add(Origin, new((a.X * (0x100 - weight) + b.X * weight) >> 8,
                        (a.Y * (0x100 - weight) + b.Y * weight) >> 8)));
                    break;
                }
                case 12:
                {
                    int span = rows.Length - (header + 2) + 1;
                    int frame = span > 0 ? t / 3 % span : 0;
                    if (frame > 0) Draw(first + frame);
                    break;
                }
            }
        }
        return drawn;
    }

    private static CardPoint Add(CardPoint a, CardPoint b) => new(a.X + b.X, a.Y + b.Y);
}

/// <summary>
/// 00402BE0 (the side Joey plays, (~00A54E5C)&amp;1) and 004030F0 (the other side) for a card of class 21 (Trap) or
/// 22 (Spell) without a special resource ID. The random draws use the presentation RNG 0055C140, never the rules RNG.
/// </summary>
public static class NativeReactionSelector
{
    public readonly record struct Request(int Reaction, uint Sound);

    /// <summary>00402BE0: card IDs with their own branch (no generic reaction here).</summary>
    static readonly HashSet<int> JoeySpecial = [0x28a, 0x3c7, 0x3de, 0x3f0, 0x420, 0x438, 0x443, 0x447, 0x487, 0x4b3, 0x4b4, 0x4de, 0x76e];

    /// <summary>The Joey side's reaction (00402BE0); null when it requests nothing or takes a special branch.
    /// sixWay: 00A577FA has the other side's bit and state 6 in bits 1..3 (six choices instead of three).</summary>
    public static Request? JoeySide(ushort resourceId, int cardClass, int spellSubtype, bool sixWay, Func<uint> random)
    {
        if (JoeySpecial.Contains(resourceId)) return null;
        if (cardClass == 22) return new(7, spellSubtype == 2 ? 0x10000051u : 0x1000003au);
        if (cardClass != 21) return null;
        return (random() % (sixWay ? 6u : 3u)) switch
        {
            0 => new(2, 0x10000033),
            1 => new(0, 0x10000036),
            2 => new(2, 0x10000038),
            3 => new(1, 0x10000034),
            4 => new(5, 0x10000037),
            _ => new(10, 0x10000039)
        };
    }

    /// <summary>The other side's reaction (004030F0 else-branch): reaction 4 with a Trap or Spell voice.</summary>
    public static Request? OtherSide(int cardClass, Func<uint> random) => cardClass switch
    {
        21 => new(4, 0x10000052u + (random() & 1)),
        22 => new(4, 0x10000057u),
        _ => null
    };
}

/// <summary>Internal sound requests 0x10000025..0x1000006D are Joey's voices: the 16-byte table that starts four
/// entries before 005EFD88 names Joey_(n - 0x24).wav for 0x25..0x6C and Joey_74.wav for 0x6D (read from the PE).</summary>
public static class NativeJoeyVoice
{
    public static string? Path(uint request)
    {
        if ((request & 0xf0000000u) != 0x10000000u) return null;
        int index = (int)(request & 0xfff);
        if (index is < 0x25 or > 0x6d) return null;
        int number = index == 0x6d ? 74 : index - 0x24;
        return DuelSoundAssets.InternalPrefix + $"joey_{number:00}.wav";
    }
}
