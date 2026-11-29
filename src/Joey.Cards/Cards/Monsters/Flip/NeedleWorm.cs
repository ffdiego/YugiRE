namespace Joey.Cards;

// "FLIP: Discard 5 cards from the top of your opponent's Deck to his/her Graveyard."
[CardId(561)]
public sealed class NeedleWorm : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) => [ctx.MillDeck(ctx.Opponent, 5)];
}
