namespace Joey.Cards;

// "Draw 1 card from your Deck."
[CardId(1447)]
public sealed class JarOfGreed : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) >= 1;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.Draw(ctx.Owner);
    }
}
