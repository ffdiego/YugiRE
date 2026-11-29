namespace Joey.Cards;

// "FLIP: You gain 3000 Life Points. After this card is flipped, you lose 5000 Life Points
// when it is sent from the field to the Graveyard."
[CardId(461)]
public sealed class TheImmortalOfThunder : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) => [ctx.GainLifePoints(ctx.Owner, 3000)];

    public override IEnumerable<EffectStep> OnSentToGraveyard(EffectContext ctx) =>
        ctx.From == CardZone.Field && ctx.WasFlipped ? [ctx.LoseLifePoints(5000)] : [];

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] <= 5000;
}
