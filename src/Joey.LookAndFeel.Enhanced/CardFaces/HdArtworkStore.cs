using System.Collections.Frozen;
using System.Globalization;
using System.Text.Json;
using Joey.Core;

namespace Joey.LookAndFeel.Enhanced.CardFaces;

/// <summary>
/// Locates the high-definition square artwork of a card: the versioned DAT resource ID →
/// passcode map (docs/cards/hd-art-passcodes.json) and a local, never versioned cache of
/// <c>&lt;passcode&gt;.jpg</c> files filled by <c>Joey.Tools hd-art fetch</c>.
/// </summary>
public class HdArtworkStore
{
    /// <summary>Same default as Joey.Tools HdArtCli.DefaultCache.</summary>
    public static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "YugiRE", "hd-art");

    static readonly FrozenDictionary<ushort, int> passcodes = LoadPasscodes();

    public string Directory { get; }

    public HdArtworkStore(string directory) => Directory = directory;

    public static int? Passcode(ushort resourceId) =>
        passcodes.TryGetValue(resourceId, out int passcode) ? passcode : null;

    /// <summary>The cached artwork file of the card, or null when unmapped or not downloaded.</summary>
    public virtual string? ArtworkPath(Card card)
    {
        if (Passcode(card.Id) is not int passcode) return null;
        string path = Path.Combine(Directory, passcode.ToString(CultureInfo.InvariantCulture) + ".jpg");
        return File.Exists(path) ? path : null;
    }

    static FrozenDictionary<ushort, int> LoadPasscodes()
    {
        using var stream = typeof(HdArtworkStore).Assembly.GetManifestResourceStream(
            "Joey.LookAndFeel.Enhanced.hd-art-passcodes.json")
            ?? throw new InvalidOperationException("The versioned HD artwork passcode map is missing.");
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.GetProperty("cards").EnumerateObject().ToFrozenDictionary(
            property => ushort.Parse(property.Name, CultureInfo.InvariantCulture),
            property => property.Value.GetProperty("passcode").GetInt32());
    }
}
