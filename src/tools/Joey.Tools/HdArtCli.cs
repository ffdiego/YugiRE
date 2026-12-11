using System.Globalization;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Joey.Core;

namespace Joey.Tools;

/// <summary>
/// Offline preparation for the Enhanced look and feel's high-definition card faces.
/// "map" pairs every DAT card with a Konami passcode by name, using a local copy of
/// ygoprodeck's cardinfo.php?misc=yes; the result is a small JSON that the repository
/// versions. "fetch" downloads each passcode's cropped artwork once into a local cache
/// that is never versioned (the images belong to their owners).
/// </summary>
public static class HdArtCli
{
    public const string ImageBase = "https://images.ygoprodeck.com/images/cards_cropped/";
    public const string DefaultMap = "docs/cards/hd-art-passcodes.json";
    public const string DefaultOverrides = "docs/cards/hd-art-overrides.json";

    public const string Usage = """
          hd-art map <data.dat> <cardinfo.json> [--output FILE] [--overrides FILE]
          hd-art fetch [--map FILE] [--cache DIR] [--limit N]

        hd-art map pairs each DAT card with a ygoprodeck passcode by normalized name, then by
        its legacy (beta) name. Download the database once yourself:
          curl -o scratch/cardinfo.json "https://db.ygoprodeck.com/api/v7/cardinfo.php?misc=yes"
        Defaults: --output docs/cards/hd-art-passcodes.json, --overrides docs/cards/hd-art-overrides.json
        (a JSON object "resource id" -> passcode for names that do not match).
        hd-art fetch downloads cards_cropped/<passcode>.jpg for every mapped card into the cache
        (default: the Enhanced look and feel's cache, <LocalApplicationData>/YugiRE/hd-art),
        skipping files already present, at most 10 requests per second.
        """;

    /// <summary>Same default as Joey.LookAndFeel.Enhanced.HdArtworkStore.DefaultDirectory.</summary>
    public static string DefaultCache => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YugiRE", "hd-art");

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is ["map", var dat, var database, ..])
            return Map(dat, database, Option(args, "--output") ?? DefaultMap,
                Option(args, "--overrides") ?? DefaultOverrides, output);
        if (args is ["fetch", ..])
            return Fetch(Option(args, "--map") ?? DefaultMap, Option(args, "--cache") ?? DefaultCache,
                Option(args, "--limit") is { } limit ? int.Parse(limit, CultureInfo.InvariantCulture) : int.MaxValue,
                output, error);
        throw new ArgumentException("Expected hd-art map <data.dat> <cardinfo.json> or hd-art fetch.");
    }

    static string? Option(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    /// <summary>Lower case letters and digits only: "Red-Eyes B. Dragon" and "Red Eyes B Dragon" agree.</summary>
    public static string Normalize(string name)
    {
        var text = new StringBuilder(name.Length);
        foreach (char c in name.Normalize(NormalizationForm.FormD))
            if (char.IsAsciiLetterOrDigit(c)) text.Append(char.ToLowerInvariant(c));
        return text.ToString();
    }

    static int Map(string datPath, string databasePath, string outputPath, string overridesPath, TextWriter output)
    {
        using var archive = new Archive(datPath);
        var cards = Catalog.Load(archive);
        var root = JsonNode.Parse(File.ReadAllText(databasePath))!["data"]!.AsArray();

        // Current names win over legacy names; the first card of a name wins over later reprints.
        var byName = new Dictionary<string, int>();
        var byLegacy = new Dictionary<string, int>();
        foreach (var entry in root)
        {
            int passcode = entry!["id"]!.GetValue<int>();
            byName.TryAdd(Normalize(entry["name"]!.GetValue<string>()), passcode);
            foreach (var misc in entry["misc_info"]?.AsArray() ?? [])
                if (misc?["beta_name"]?.GetValue<string>() is { } beta)
                    byLegacy.TryAdd(Normalize(beta), passcode);
        }
        var overrides = File.Exists(overridesPath)
            ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllText(overridesPath))!
            : [];

        var mapped = new SortedDictionary<int, JsonObject>();
        var unmatched = new List<Card>();
        foreach (var card in cards.Where(c => !string.IsNullOrWhiteSpace(c.Name)).DistinctBy(c => c.Id))
        {
            string key = Normalize(card.Name);
            string? source = null;
            int passcode = 0;
            if (overrides.TryGetValue(card.Id.ToString(CultureInfo.InvariantCulture), out passcode)) source = "override";
            else if (byName.TryGetValue(key, out passcode)) source = "name";
            else if (byLegacy.TryGetValue(key, out passcode)) source = "legacy";
            if (source is null) { unmatched.Add(card); continue; }
            mapped[card.Id] = new JsonObject
            {
                ["name"] = card.Name,
                ["passcode"] = passcode,
                ["match"] = source,
            };
        }

        var document = new JsonObject
        {
            ["schemaVersion"] = 1,
            ["description"] = "DAT resource ID -> Konami passcode for the Enhanced look and feel's HD artwork " +
                "(ygoprodeck cards_cropped/<passcode>.jpg). Generated by Joey.Tools hd-art map; " +
                "fix misses in hd-art-overrides.json.",
            ["cards"] = new JsonObject(mapped.Select(pair =>
                KeyValuePair.Create(pair.Key.ToString(CultureInfo.InvariantCulture), (JsonNode?)pair.Value))),
            ["unmatched"] = new JsonArray([.. unmatched.Select(card => (JsonNode)JsonValue.Create(
                $"{card.Id}: {card.Name}"))]),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        File.WriteAllText(outputPath, document.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        output.WriteLine($"{mapped.Count} cards mapped, {unmatched.Count} unmatched -> {outputPath}");
        foreach (var card in unmatched) output.WriteLine($"  unmatched {card.Id}: {card.Name}");
        return 0;
    }

    static int Fetch(string mapPath, string cache, int limit, TextWriter output, TextWriter error)
    {
        var cards = JsonNode.Parse(File.ReadAllText(mapPath))!["cards"]!.AsObject();
        var passcodes = cards.Select(pair => pair.Value!["passcode"]!.GetValue<int>()).Distinct().Order().ToList();
        Directory.CreateDirectory(cache);
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("YugiRE-hd-art/1.0");
        int downloaded = 0, present = 0, failed = 0;
        foreach (int passcode in passcodes)
        {
            string path = Path.Combine(cache, passcode.ToString(CultureInfo.InvariantCulture) + ".jpg");
            if (File.Exists(path)) { present++; continue; }
            if (downloaded >= limit) break;
            // ygoprodeck asks for at most 20 requests per second and for local copies, not hotlinks.
            Thread.Sleep(100);
            try
            {
                using var response = client.GetAsync(ImageBase + passcode + ".jpg").GetAwaiter().GetResult();
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    error.WriteLine($"  {passcode}: HTTP {(int)response.StatusCode}");
                    failed++;
                    continue;
                }
                byte[] bytes = response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                string partial = path + ".part";
                File.WriteAllBytes(partial, bytes);
                File.Move(partial, path);
                downloaded++;
                if (downloaded % 50 == 0) output.WriteLine($"  {downloaded} downloaded...");
            }
            catch (HttpRequestException ex)
            {
                error.WriteLine($"  {passcode}: {ex.Message}");
                failed++;
            }
        }
        output.WriteLine($"{downloaded} downloaded, {present} already cached, {failed} failed -> {cache}");
        return failed == 0 ? 0 : 1;
    }
}
