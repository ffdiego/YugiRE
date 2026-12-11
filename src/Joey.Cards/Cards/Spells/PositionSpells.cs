namespace Joey.Cards;

// "Select 1 of your opponent's monsters and switch it to Attack Position. If the card is
// face-down, flip it face-up. If the card has a flip effect, it is activated immediately."
// Only Defense Position monsters can switch to Attack Position; picked on activation.
[CardId(319)]
public sealed class StopDefense : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) => Targets(ctx).Any();

    // The CPU picks a face-up monster that defends better than it attacks.
    public override bool CpuWantsToActivate(EffectContext ctx) => Targets(ctx).Any(Weakened);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && monster.InDefensePosition,
            monster => Weakened(monster) ? monster.Defense - monster.Attack : -1).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        yield return chosen.FaceDown ? ctx.FlipFaceUpAttack(chosen, activateFlip: true) : ctx.ChangePosition(chosen);
    }

    private static IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => monster.InDefensePosition);

    private static bool Weakened(FieldMonster monster) => !monster.FaceDown && monster.Attack < monster.Defense;
}

// "Select 1 of your opponent's monsters and shift it to Defense Position."
[CardId(1043)]
public sealed class BlockAttack : SpellCard
{
    public override bool TargetsOneMonster => true;

    public override bool CanActivate(EffectContext ctx) => Targets(ctx).Any();

    // The CPU picks the monster that attacks better than it defends.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        Targets(ctx).Any(monster => monster.Attack > monster.Defense);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && !monster.InDefensePosition,
            monster => monster.Attack - monster.Defense).OnActivation();
        yield return target;
        if (target.Chosen is { } chosen) yield return ctx.ChangePosition(chosen);
    }

    private static IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.InDefensePosition);
}
