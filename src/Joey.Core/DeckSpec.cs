using System.Text.RegularExpressions;

namespace Joey.Core;

/// <summary>
/// Text description of a deck, turned into a .ydc by name. Format:
/// <code>
/// # comment
/// [main]            ([fusion] and [side] are the other lists)
/// 3 Blue-Eyes White Dragon     ("3 Name", "3x Name" or "Name x3"; no count = 1)
/// #812                         (resource ID, as stored in the .ydc)
/// </code>
/// Order inside [main] is preserved; the demo duel can draw it in that order.
/// </summary>
public static class DeckSpec
{
    private static readonly string[] Sections = ["main", "fusion", "side"];

    public static (ushort[] Main, ushort[] Fusion, ushort[] Side) Parse(string text, IReadOnlyList<Card> catalog)
    {
        var lists = Sections.Select(_ => new List<ushort>()).ToArray();
        int current = 0, lineNo = 0;
        foreach (string raw in text.Split('\n'))
        {
            lineNo++;
            string line = raw.Trim();
            int hash = line.IndexOf(" # ", StringComparison.Ordinal); if (hash >= 0) line = line[..hash].Trim();
            if (line == "#" || line.StartsWith("# ", StringComparison.Ordinal)) continue; // "#812" is an ID, "# text" a comment
            if (line.Length == 0) continue;
            var header = Regex.Match(line, @"^\[(\w+)\]$");
            if (header.Success)
            {
                current = Array.IndexOf(Sections, header.Groups[1].Value.ToLowerInvariant());
                if (current < 0) throw new InvalidDataException($"Line {lineNo}: unknown section {line}");
                continue;
            }
            int count = 1; string name = line;
            var lead = Regex.Match(name, @"^(\d+)\s*x?\s+(.+)$", RegexOptions.IgnoreCase);
            var trail = Regex.Match(name, @"^(.+?)\s+x\s*(\d+)$", RegexOptions.IgnoreCase);
            if (lead.Success) { count = int.Parse(lead.Groups[1].Value); name = lead.Groups[2].Value.Trim(); }
            else if (trail.Success) { count = int.Parse(trail.Groups[2].Value); name = trail.Groups[1].Value.Trim(); }
            for (int i = 0; i < count; i++) lists[current].Add(Find(name, catalog, lineNo).Id);
        }
        return (lists[0].ToArray(), lists[1].ToArray(), lists[2].ToArray());
    }

    public static Card Find(string name, IReadOnlyList<Card> catalog, int lineNo = 0)
    {
        string where = lineNo > 0 ? $"Line {lineNo}: " : "";
        if (name.StartsWith('#') && ushort.TryParse(name[1..], out ushort id))
            return catalog.FirstOrDefault(c => c.Id == id) ?? throw new InvalidDataException($"{where}no card with resource ID {id}");
        var exact = catalog.Where(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (exact.Length > 0) return exact.MinBy(c => c.Index)!;
        var partial = catalog.Where(c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (partial.Length == 1) return partial[0];
        throw new InvalidDataException(partial.Length == 0
            ? $"{where}no card named \"{name}\""
            : $"{where}\"{name}\" is ambiguous: " + string.Join("; ", partial.Take(8).Select(c => $"{c.Name} (#{c.Id})")));
    }
}
