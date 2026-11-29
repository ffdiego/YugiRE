namespace Joey.Cards;

// "FLIP: Destroys 1 monster on the field (regardless of position)."
[CardId(500)]
public sealed class ManEaterBug : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        // The CPU prefers the strongest opposing monster; its own side last.
        var pick = ctx.ChooseMonster(monster => true,
            monster => (monster.Side == ctx.Owner ? -10000 : 0) + Math.Max(monster.Attack, monster.Defense));
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.Destroy(target);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();
}
