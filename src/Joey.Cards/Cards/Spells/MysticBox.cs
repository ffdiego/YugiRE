namespace Joey.Cards;

// "Destroys 1 opponent's monster and grants control of 1 of your monsters on the field to your opponent."
// Both monsters are picked on activation (005963E0 shows dlg 0x94, then 0x95); control passes after the destruction.
[CardId(1213)]
public sealed class MysticBox : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any() && ctx.Board.MonstersOf(ctx.Owner).Any();

    // The CPU trades its weakest monster for a stronger face-up one.
    public override bool CpuWantsToActivate(EffectContext ctx) => CanActivate(ctx) &&
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown).Select(monster => monster.Attack)
            .DefaultIfEmpty(-1).Max() > ctx.Board.MonstersOf(ctx.Owner).Min(monster => monster.Attack);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var destroyed = (ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.FaceDown ? -1 : monster.Attack) with
            { Prompt = "Designate the opponent's monster that you wish to destroy." }).OnActivation();
        yield return destroyed;
        var given = (ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack) with
            { Prompt = "Designate which one of your monsters that you wish to surrender control to your opponent." }).OnActivation();
        yield return given;
        if (destroyed.Chosen is { } target) yield return ctx.Destroy(target);
        if (given.Chosen is { } mine) yield return ctx.GiveControl(mine, ctx.Opponent);
    }
}
