using System.Reflection;
using System.Text.Json;

namespace Joey.Core;

/// <summary>
/// A random 40-card Deck (and up to 5 Fusion Monsters) for the duel against the CPU, built only from cards the
/// playability manifest marks Done or Verified, so every card drawn has its effect. Deck rule applied: at most 3
/// copies of a card. Fusion Monsters go to the Fusion Deck, never to the Deck. No native limited list is known
/// for Joey the Passion yet, so none is applied.
/// </summary>
public static class RandomDeck
{
    public const int DeckSize = 40, MaxCopies = 3, FusionDeckSize = 5;

    private static readonly Lazy<IReadOnlySet<ushort>> Implemented = new(ReadImplemented);

    public static bool IsImplemented(ushort id) => Implemented.Value.Contains(id);

    public static (IReadOnlyList<Card> Deck, IReadOnlyList<Card> FusionDeck) Create(IReadOnlyList<Card> catalog, Random random)
    {
        var pool = catalog.Where(card => card.Name.Length > 0 && IsImplemented(card.Id))
            .GroupBy(card => card.Id).Select(group => group.First()).ToList();
        var mainPool = pool.Where(card => !FusionRules.IsFusionMonster(card)).ToList();
        if (mainPool.Count * MaxCopies < DeckSize)
            throw new InvalidDataException("Not enough implemented cards for a random Deck.");
        var copies = new Dictionary<ushort, int>();
        var deck = new List<Card>(DeckSize);
        while (deck.Count < DeckSize)
        {
            var card = mainPool[random.Next(mainPool.Count)];
            if (copies.GetValueOrDefault(card.Id) >= MaxCopies) continue;
            copies[card.Id] = copies.GetValueOrDefault(card.Id) + 1;
            deck.Add(card);
        }
        var fusion = pool.Where(FusionRules.IsFusionMonster).OrderBy(_ => random.Next()).Take(FusionDeckSize).ToArray();
        return (deck.AsReadOnly(), Array.AsReadOnly(fusion));
    }

    private static IReadOnlySet<ushort> ReadImplemented()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Joey.Core.playability-manifest.json")
            ?? throw new InvalidDataException("The playability manifest is not embedded.");
        using var json = JsonDocument.Parse(stream);
        var ids = new HashSet<ushort>();
        foreach (var group in json.RootElement.GetProperty("groups").EnumerateArray())
            if (group.GetProperty("status").GetString() is "Done" or "Verified")
                foreach (var id in group.GetProperty("resourceIds").EnumerateArray())
                    ids.Add(id.GetUInt16());
        return ids;
    }
}
