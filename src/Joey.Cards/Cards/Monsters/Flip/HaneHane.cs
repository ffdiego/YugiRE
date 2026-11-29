namespace Joey.Cards;

// "FLIP: Select 1 Monster Card on the field (regardless of position) and return it to its owner's hand."
[CardId(540)]
public sealed class HaneHane : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(monster => true,
            monster => (monster.Side == ctx.Owner ? -10000 : 0) + Math.Max(monster.Attack, monster.Defense));
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.ReturnToHand(target);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();
}
