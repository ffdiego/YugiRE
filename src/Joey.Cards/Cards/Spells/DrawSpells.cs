namespace Joey.Cards;

// "Draw 2 cards from your Deck."
[CardId(1010)]
public sealed class PotOfGreed : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) >= 2;
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) > 2;
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => [ctx.Draw(ctx.Owner, 2)];
}

// "Draw 1 card from your Deck. Your opponent gains 1000 Life Points."
[CardId(1065)]
public sealed class UpstartGoblin : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) >= 1;
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) > 1;
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) =>
        [ctx.Draw(ctx.Owner, 1), ctx.GainLifePoints(ctx.Opponent, 1000)];
}
