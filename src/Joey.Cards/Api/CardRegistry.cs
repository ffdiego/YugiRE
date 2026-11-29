using System.Reflection;

namespace Joey.Cards;

/// <summary>Marks a card class with the DAT resource IDs it implements.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class CardIdAttribute(params ushort[] ids) : Attribute
{
    public IReadOnlyList<ushort> Ids { get; } = ids;
}

/// <summary>
/// Finds the class for a card. This is the only place that maps IDs to
/// behaviour: adding a card means adding a class with <see cref="CardIdAttribute"/>.
/// </summary>
public static class CardRegistry
{
    private static readonly CardBehavior Plain = new MonsterCard();
    private static readonly IReadOnlyDictionary<ushort, CardBehavior> Cards = Discover();

    public static CardBehavior For(ushort id) => Cards.GetValueOrDefault(id, Plain);

    private static Dictionary<ushort, CardBehavior> Discover()
    {
        var cards = new Dictionary<ushort, CardBehavior>();
        foreach (var type in typeof(CardRegistry).Assembly.GetTypes())
        {
            if (type.GetCustomAttribute<CardIdAttribute>() is not { } attribute) continue;
            var behavior = (CardBehavior)Activator.CreateInstance(type)!;
            foreach (ushort id in attribute.Ids)
                if (!cards.TryAdd(id, behavior))
                    throw new InvalidOperationException($"Card {id} is implemented twice ({type.Name}).");
        }
        return cards;
    }
}
