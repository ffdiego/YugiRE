namespace Joey.Cards;

// "When this card is sent from the field to the Graveyard, move 1 monster with a
// DEF of 1500 or less from your Deck to your hand. Your Deck is then shuffled."
[CardId(573)]
public sealed class WitchOfTheBlackForest : EffectMonster
{
    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx)
    {
        if (ctx.From == CardZone.Field)
            yield return ctx.SearchDeckToHand(card => card.IsMonster && card.Defense <= 1500);
    }
}
