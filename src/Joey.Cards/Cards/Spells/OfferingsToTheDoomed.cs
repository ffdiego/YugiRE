namespace Joey.Cards;

// "Destroys 1 face-up monster. Skip your next Draw Phase."
// The monster is picked on activation; the Draw Phase is skipped even if it has left.
[CardId(1451)]
public sealed class OfferingsToTheDoomed : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(monster => !monster.FaceDown);

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => !monster.FaceDown,
            monster => monster.Side == ctx.Opponent ? monster.Attack : -1 - monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.Destroy(chosen);
        yield return ctx.SkipNextDrawPhase(ctx.Owner);
    }
}
