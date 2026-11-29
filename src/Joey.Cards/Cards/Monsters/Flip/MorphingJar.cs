namespace Joey.Cards;

// "FLIP: Both you and your opponent discard all cards in your hands and draw 5 cards from
// your respective Decks."
[CardId(590)]
public sealed class MorphingJar : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) =>
    [
        ctx.DiscardHand(ctx.Owner), ctx.DiscardHand(ctx.Opponent),
        ctx.Draw(ctx.Owner, 5), ctx.Draw(ctx.Opponent, 5),
    ];

    public override bool CpuWantsToFlip(EffectContext ctx) =>
        ctx.Board.HandCount(ctx.Owner) < 3 && ctx.Board.DeckCount(ctx.Owner) >= 5;
}
