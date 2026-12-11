namespace Joey.Cards;

// "Select and control 1 opposing monster (regardless of position) on the field until the end of your turn."
// The monster is picked on activation; it needs a free Monster Zone on resolution.
[CardId(1027)]
public sealed class ChangeOfHeart : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any() && ctx.Board.MonstersOf(ctx.Owner).Count() < 5;

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown);

    // The CPU takes the strongest face-up monster.
    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.FaceDown ? -1 : monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.TakeControlUntilEndOfTurn(chosen);
    }
}
