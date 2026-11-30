namespace Joey.Cards;

// "You can activate this card when your opponent's Life Points are 3000 or less. Inflict 500 points
// of Direct Damage to your opponent's Life Points during each of his/her Standby Phases."
[CardId(1302)]
public sealed class MinorGoblinOfficial : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Opponent] <= 3000;

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Opponent) yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "During each of your Standby Phases, inflict 100 points of Direct Damage to your opponent's
// Life Points for each of your opponent's Monster Cards that have been removed from play."
[CardId(1533)]
public sealed class GraverobbersRetribution : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU sets it up once something of the opponent's has been removed from play.
    public override bool CpuWantsToActivate(EffectContext ctx) => Removed(ctx) > 0;

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Owner && Removed(ctx) > 0)
            yield return ctx.Damage(ctx.Opponent, 100 * Removed(ctx));
    }

    private static int Removed(EffectContext ctx) => ctx.Board.BanishedOf(ctx.Opponent).Count(card => card.IsMonster);
}
