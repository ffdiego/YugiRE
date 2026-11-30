namespace Joey.Cards;

// "This card is activated by paying 1000 of your Life Points." (No Toon monster is in this game.)
[CardId(954)]
public sealed class ToonWorld : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Owner] > 1000;

    // It does nothing else here, so the CPU keeps it in hand.
    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.LoseLifePoints(1000).OnActivation();
    }
}

// "Destroys all Field Spell Cards on the field. In addition, both players take 500 points of
// Direct Damage during each of their respective Standby Phases."
[CardId(1311)]
public sealed class BurningLand : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU plays it to remove the opponent's Field Spell when it has more Life Points.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.SpellTrapsOf(ctx.Opponent).Any(card => card.IsFieldSpell) &&
        ctx.Board.LifePoints[ctx.Owner] > ctx.Board.LifePoints[ctx.Opponent];

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        foreach (var field in ctx.Board.SpellTraps.Where(card => card.IsFieldSpell).ToArray())
            yield return ctx.Destroy(field);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        yield return ctx.Damage(ctx.Board.ActivePlayer, 500);
    }
}
