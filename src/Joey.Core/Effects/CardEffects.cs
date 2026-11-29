using Joey.Cards;

namespace Joey.Core;

/// <summary>Bridge from duel events to the card classes in Joey.Cards.</summary>
internal static class CardEffects
{
    public static CardInfo Info(Card card) =>
        new(card.Id, card.Name, card.IsMonster, card.Attack, card.Defense, card.Level);

    /// <summary>Steps of the card's "sent from the field to the Graveyard" effect.</summary>
    public static IReadOnlyList<EffectStep> SentFromFieldToGraveyard(Card card, int owner, bool destroyedByBattle) =>
        CardRegistry.For(card.Id)
            .OnSentToGraveyard(new(Info(card), owner, CardZone.Field, destroyedByBattle))
            .ToArray();

    /// <summary>The Deck search this card performs when it leaves the field, if any.</summary>
    // Pilot (A10): SearchDeckToHand is the only step this hook supports so far.
    public static SearchDeckToHand? DeckSearchOnLeavingField(Card card, int owner = 0, bool destroyedByBattle = false)
    {
        var steps = SentFromFieldToGraveyard(card, owner, destroyedByBattle);
        if (steps.Any(step => step is not Joey.Cards.SearchDeckToHand))
            throw new NotSupportedException($"{card.Name}: OnSentToGraveyard step not supported yet.");
        return steps.OfType<SearchDeckToHand>().SingleOrDefault();
    }

    public static Func<Card, bool> Predicate(SearchDeckToHand search) => card => search.Filter(Info(card));
}
