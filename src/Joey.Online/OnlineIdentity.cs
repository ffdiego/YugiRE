using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Joey.Core;

namespace Joey.Online;

/// <summary>What both ends must share before a match (O03): the rules build and the card catalogue.</summary>
public static class OnlineIdentity
{
    /// <summary>The Joey.Core build: its informational version, which carries the git commit.</summary>
    public static string Build { get; } =
        typeof(Duel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ??
        typeof(Duel).Assembly.ManifestModule.ModuleVersionId.ToString();

    /// <summary>SHA-256 of every card's resource ID, index, properties and name, in resource ID order.</summary>
    public static string CatalogHash(IEnumerable<Card> catalog)
    {
        var text = new StringBuilder();
        foreach (var card in catalog.OrderBy(c => c.Id).ThenBy(c => c.Index))
            text.Append(card.Id).Append('|').Append(card.Index).Append('|').Append(card.Properties).Append('|')
                .Append(card.Name).Append('\n');
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    public static HelloMessage Hello(IEnumerable<Card> catalog) => new(OnlineProtocol.Version, Build, CatalogHash(catalog));

    public const int MaxNameLength = 24;

    /// <summary>Check a deck against the catalogue: known IDs, 40–80 main cards, at most three copies of a card
    /// across main and Fusion Deck, at most 15 Fusion Monsters. Returns the cards, or an error.</summary>
    public static bool TryResolveDeck(OnlineDeck deck, IReadOnlyDictionary<ushort, Card> catalog,
        out IReadOnlyList<Card> main, out IReadOnlyList<Card> fusion, out string error)
    {
        main = fusion = [];
        error = "";
        if (deck.Main is null || deck.Fusion is null) { error = "The deck is missing."; return false; }
        if (deck.Main.Count is < 40 or > 80) { error = "The main deck must have 40 to 80 cards."; return false; }
        if (deck.Fusion.Count > FusionRules.FusionDeckLimit) { error = $"The Fusion Deck holds at most {FusionRules.FusionDeckLimit} cards."; return false; }
        foreach (ushort id in deck.Main.Concat(deck.Fusion))
            if (!catalog.ContainsKey(id)) { error = $"Unknown card {id}."; return false; }
        if (deck.Main.Concat(deck.Fusion).GroupBy(id => id).FirstOrDefault(g => g.Count() > 3) is { } excess)
        { error = $"More than three copies of card {excess.Key}."; return false; }
        var fusionCards = deck.Fusion.Select(id => catalog[id]).ToArray();
        if (fusionCards.Any(card => !FusionRules.IsFusionMonster(card))) { error = "The Fusion Deck holds only Fusion Monsters."; return false; }
        main = [.. deck.Main.Select(id => catalog[id])];
        fusion = fusionCards;
        return true;
    }

    public static string CleanName(string? name)
    {
        string clean = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (clean.Length > MaxNameLength) clean = clean[..MaxNameLength];
        return clean.Length == 0 ? "Duelist" : clean;
    }
}
