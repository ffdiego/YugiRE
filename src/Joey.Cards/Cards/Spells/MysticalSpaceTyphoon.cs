namespace Joey.Cards;

// "Destroy 1 Spell or Trap Card on the field."
// The target is picked on activation, before the other player may chain.
[CardId(1079)]
public sealed class MysticalSpaceTyphoon : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Other(ctx, card));

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(card => Other(ctx, card) && card.Side == ctx.Opponent);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseSpellTrap(card => Other(ctx, card),
            card => card.Side == ctx.Opponent ? card.FaceDown ? 2 : 1 : -1).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.Destroy(chosen);
    }

    private static bool Other(EffectContext ctx, FieldSpellTrap card) =>
        ctx.SelfSpellTrap is not { } self || (card.Side, card.Slot, card.IsFieldSpell) != (self.Side, self.Slot, false);
}
