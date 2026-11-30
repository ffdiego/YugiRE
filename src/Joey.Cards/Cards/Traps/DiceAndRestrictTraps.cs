namespace Joey.Cards;

// "Roll 1 six-sided die. The result is multiplied by 100 points and subtracted from the ATK and DEF
// of all monsters in your opponent's control until the end of your turn. Monsters summoned after this
// card's activation are excluded." Like Graceful Dice: the face-up monsters there on activation.
[CardId(1204)]
public sealed class SkullDice : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => Targets(ctx).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var targets = Targets(ctx).ToArray();
        var die = ctx.RollDie();
        yield return die;
        int loss = -100 * die.Face;
        foreach (var monster in targets) yield return ctx.ChangeStats(monster, loss, loss);
    }

    private static IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown);
}

// "During your Standby Phase, roll 1 six-sided die once. Destroy any monsters whose Level Stars are
// equal to the number rolled. If the number is "6", destroy all face-up Level 6 or higher monsters
// on the field." Both players' monsters; a 1-5 also destroys face-down monsters of that Level.
[CardId(1536)]
public sealed class BlindDestruction : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU sets it up when the opponent has more monsters.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Count() > ctx.Board.MonstersOf(ctx.Owner).Count();

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner) yield break;
        var die = ctx.RollDie();
        yield return die;
        int face = die.Face;
        foreach (var monster in ctx.Board.Monsters.Where(monster => face < 6
                     ? monster.Card.Level == face : !monster.FaceDown && monster.Card.Level >= 6).ToArray())
            yield return ctx.Destroy(monster);
    }
}

// "No matter what the situation, neither player can offer any monster as a Tribute."
[CardId(1418)]
public sealed class MaskOfRestrict : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    // The CPU keeps the opponent from Tribute Summoning when it has no Tribute monster in hand itself.
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any() && ctx.Board.HandCount(ctx.Opponent) > 0;

    public override IReadOnlyList<FieldRuleEffect> FieldRules { get; } = [new(FieldRule.CannotTribute)];
}
