namespace Joey.Cards;

// "All increases and decreases to ATK and DEF are reversed for the turn in which this card is activated."
// Native 00586B10 sets the duel flag 0x100000 (005798F0(0x14, 1)); the stat calculation 0056DD30 then subtracts the
// sum of every ATK/DEF change from the base values instead of adding it (clamped at 0, before halvings).
[CardId(688)]
public sealed class ReverseTrap : TrapCard
{
    // The CPU springs it when the opponent's monsters gain more from their changes than its own do.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Gain(ctx, ctx.Opponent) > Gain(ctx, ctx.Owner) + 500;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return ctx.ReverseStatChangesThisTurn();
    }

    private static int Gain(EffectContext ctx, int side) =>
        ctx.Board.MonstersOf(side).Where(monster => !monster.FaceDown).Sum(monster => monster.Attack - monster.Card.Attack);
}
