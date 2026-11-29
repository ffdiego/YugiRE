namespace Joey.Cards;

// "FLIP: Your opponent draws 3 cards. Both players check the cards and any Spell Cards among
// them must be immediately discarded to the Graveyard."
[CardId(610)]
public sealed class HirosShadowScout : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx) =>
        [new DrawAndDiscard(ctx.Opponent, 3, card => card.IsSpell)];
}
