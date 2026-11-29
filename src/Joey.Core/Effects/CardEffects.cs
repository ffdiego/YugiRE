using Joey.Cards;

namespace Joey.Core;

/// <summary>Bridge from duel events to the card classes in Joey.Cards.</summary>
internal static class CardEffects
{
    public static CardInfo Info(Card card) =>
        new(card.Id, card.Name, card.IsMonster, card.Attack, card.Defense, card.Level,
            (CardAttribute)(card.Properties >> 29 & 7), card.IsMonster ? MonsterSubtypeCatalog.Kind(card.Id) : MonsterKind.None);

    /// <summary>Steps of the card's "sent from the field to the Graveyard" effect.</summary>
    public static IReadOnlyList<EffectStep> SentFromFieldToGraveyard(Card card, int owner, bool destroyedByBattle) =>
        CardRegistry.For(card.Id)
            .OnSentToGraveyard(new(Info(card), owner, CardZone.Field, destroyedByBattle))
            .ToArray();

    /// <summary>The Deck step (search or recruit) this card performs when it leaves the field, if any.</summary>
    // These hooks currently support exactly one Deck step, run through the Deck selection window.
    private static EffectStep? DeckStepOnLeavingField(Card card, int owner, bool destroyedByBattle)
    {
        var steps = SentFromFieldToGraveyard(card, owner, destroyedByBattle);
        if (steps.Any(step => step is not (Joey.Cards.SearchDeckToHand or Joey.Cards.RecruitFromDeck)))
            throw new NotSupportedException($"{card.Name}: OnSentToGraveyard step not supported yet.");
        return steps.SingleOrDefault();
    }

    public static SearchDeckToHand? DeckSearchOnLeavingField(Card card, int owner = 0, bool destroyedByBattle = false) =>
        DeckStepOnLeavingField(card, owner, destroyedByBattle) as SearchDeckToHand;

    public static RecruitFromDeck? DeckRecruitOnBattleLoss(Card card, int owner = 0) =>
        DeckStepOnLeavingField(card, owner, destroyedByBattle: true) as RecruitFromDeck;

    public static Func<Card, bool> Predicate(RecruitFromDeck recruit) => card => recruit.Filter(Info(card));

    public static Func<Card, bool> Predicate(SearchDeckToHand search) => card => search.Filter(Info(card));
}
