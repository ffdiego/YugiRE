namespace Joey.Cards;

// "FLIP: Remove 3 cards from the top of your Deck from play to inflict 800 points of Direct
// Damage to your opponent's Life Points."
[CardId(1435)]
public sealed class LadyAssailantOfFlames : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) =>
        ctx.Board.DeckCount(ctx.Owner) >= 3 ? [ctx.BanishTopOfDeck(3), ctx.Damage(ctx.Opponent, 800)] : [];

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.DeckCount(ctx.Owner) >= 3;
}

// "FLIP: Randomly select 2 cards from your hand and remove them from play to inflict 800
// points of Direct Damage to your opponent's Life Points."
[CardId(1436)]
public sealed class FireSorcerer : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) =>
        ctx.Board.HandCount(ctx.Owner) >= 2 ? [ctx.BanishRandomFromHand(2), ctx.Damage(ctx.Opponent, 800)] : [];

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.HandCount(ctx.Owner) >= 2;
}
