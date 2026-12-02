namespace Joey.Cards;

// "For 2 of your opponent's turns, all monsters on the field cannot attack. Following the second turn,
// this card is destroyed."
[CardId(1230)]
public sealed class NightmaresSteelcage : SpellCard
{
    // The CPU cages when the opponent's strongest monster beats its own.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Strongest(ctx, ctx.Opponent) > Strongest(ctx, ctx.Owner);

    public override bool StaysFaceUpAfterResolving => true;

    public override bool PreventsAttack(EffectContext ctx, FieldMonster attacker) => true;

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Opponent && ctx.TurnsOf(ctx.Opponent) >= 2 && ctx.SelfSpellTrap is { } self)
            yield return ctx.Destroy(self);
    }

    private static int Strongest(EffectContext ctx, int side) =>
        ctx.Board.MonstersOf(side).Where(monster => !monster.FaceDown).Select(monster => monster.Attack)
            .DefaultIfEmpty(0).Max();
}
