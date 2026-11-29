namespace Joey.Cards;

// "When this card is sent from the field to the Graveyard, move 1 monster with an
// ATK of 1500 or less from your Deck to your hand. Your Deck is then shuffled."
[CardId(47)]
public sealed class Sangan : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx) =>
        DeckSearcher.Search(ctx, card => card.IsMonster && card.Attack <= 1500);
}

/// <summary>"Move 1 matching card from your Deck to your hand. Your Deck is then shuffled."</summary>
public static class DeckSearcher
{
    public static IEnumerable<EffectStep> Search(EffectContext ctx, Func<CardInfo, bool> filter)
    {
        if (ctx.From != CardZone.Field) yield break;
        var pick = ctx.ChooseFromDeck(filter, min: 1, max: 1, card => card.Attack);
        yield return pick;
        if (pick.Chosen.Count == 0) yield break;
        foreach (var card in pick.Chosen) yield return ctx.AddToHand(card);
        yield return ctx.ShuffleDeck(ctx.Owner);
    }
}
