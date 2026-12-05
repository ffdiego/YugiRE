using Joey.Core;

namespace Joey.Tools;

internal static class DeckCli
{
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length < 2) throw new ArgumentException("Expected: deck show|build|find ...");
        switch (args[0])
        {
            case "show":
            {
                var deck = DeckFile.Load(args[1]);
                var cards = Catalog(args.ElementAtOrDefault(2));
                output.WriteLine($"header {deck.HeaderHex}; main {deck.Groups[0].Count} (duel size: {deck.HasDuelSize}), fusion {deck.Groups[1].Count}, side {deck.Groups[2].Count}");
                for (int g = 0; g < 3; g++)
                {
                    output.WriteLine(new[] { "[main]", "[fusion]", "[side]" }[g]);
                    foreach (var grp in deck.Groups[g].GroupBy(id => id))
                        output.WriteLine($"{grp.Count()} {cards.FirstOrDefault(c => c.Id == grp.Key)?.Name ?? "#" + grp.Key}");
                }
                return 0;
            }
            case "find":
            {
                var cards = Catalog(args[1]);
                foreach (var c in cards.Where(c => c.Name.Contains(args[2], StringComparison.OrdinalIgnoreCase)))
                    output.WriteLine($"#{c.Id,-5} idx {c.Index,-5} {c.Name}");
                return 0;
            }
            case "build":
            {
                string specPath = args[1], datPath = args[2], outPath = "", headerFrom = "", pad = "", limitsPath = "";
                bool force = false, strict = false;
                for (int i = 3; i < args.Length; i++)
                    switch (args[i])
                    {
                        case "--output": outPath = args[++i]; break;
                        case "--header-from": headerFrom = args[++i]; break;
                        case "--pad": pad = args[++i]; break;
                        case "--force": force = true; break;
                        case "--limits": limitsPath = args[++i]; break;
                        case "--strict": strict = true; break;
                        default: throw new ArgumentException($"Unknown option: {args[i]}");
                    }
                if (outPath.Length == 0) throw new ArgumentException("--output is required");
                if (File.Exists(outPath) && !force) throw new IOException($"{outPath} exists (use --force)");
                var cards = Catalog(datPath);
                var (main, fusion, side) = DeckSpec.Parse(File.ReadAllText(specPath), cards);
                var mainList = main.ToList();
                if (pad.Length > 0) { ushort id = DeckSpec.Find(pad, cards).Id; while (mainList.Count < 40) mainList.Add(id); }
                string header = headerFrom.Length > 0 ? DeckFile.Load(headerFrom).HeaderHex : DeckFile.DefaultHeaderHex;
                var deck = DeckFile.Create(header, mainList, fusion, side);
                if (!deck.HasDuelSize) throw new InvalidDataException($"Main list has {mainList.Count} cards; 40-80 required (try --pad)");
                var back = DeckFile.Read(File.ReadAllBytes(WriteTemp(outPath, deck)));
                deck.Resolve(0, cards); deck.Resolve(1, cards); deck.Resolve(2, cards);
                output.WriteLine($"Wrote {outPath}: main {back.Groups[0].Count}, fusion {back.Groups[1].Count}, side {back.Groups[2].Count}, header {back.HeaderHex}");
                var limits = LoadLimits(limitsPath);
                var problems = new List<string>();
                foreach (var g in mainList.Concat(fusion).Concat(side).GroupBy(i => i))
                {
                    int max = limits.GetValueOrDefault(g.Key, 3);
                    if (g.Count() > max)
                        problems.Add($"{cards.First(c => c.Id == g.Key).Name} (#{g.Key}): {g.Count()} copies, limit {max}");
                }
                foreach (string problem in problems) output.WriteLine("Over limit: " + problem);
                if (limits.Count == 0 && problems.Count > 0) output.WriteLine("(3-copy default only; pass --limits joey-banlist.json for Forbidden/Limited cards)");
                if (strict && problems.Count > 0) { File.Delete(outPath); throw new InvalidDataException("Deck violates card limits (--strict)"); }
                return 0;
            }
            default: throw new ArgumentException($"Unknown deck command: {args[0]}");
        }
    }
    // Candidate native table (RE/scripts/extract_joey_banlist.py; RE/docs/research/joey-native-banlist.md): not Verified.
    private static Dictionary<ushort, int> LoadLimits(string path)
    {
        var limits = new Dictionary<ushort, int>();
        if (path.Length == 0) return limits;
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
        foreach (var e in doc.RootElement.GetProperty("entries").EnumerateArray())
            limits[e.GetProperty("resourceId").GetUInt16()] = e.GetProperty("limit").GetInt32();
        return limits;
    }
    private static string WriteTemp(string path, DeckFile deck) { deck.Save(path); return path; }
    private static List<Card> Catalog(string? dat)
    {
        if (dat is null) return [];
        using var archive = new Archive(dat);
        return Joey.Core.Catalog.Load(archive);
    }
}
