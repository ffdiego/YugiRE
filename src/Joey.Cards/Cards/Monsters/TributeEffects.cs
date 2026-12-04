namespace Joey.Cards;

// Monsters that offer 1 monster on their controller's side as a Tribute to use their effect, as often as they like.
// The Tribute is the cost (any own monster, this one included unless the effect boosts it).
public abstract class TributeEffectMonster : EffectMonster
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is not null && ctx.CanTribute && ctx.Board.MonstersOf(ctx.Owner).Any(Offerable(ctx));

    protected virtual Func<FieldMonster, bool> Offerable(EffectContext ctx) => monster => monster.Side == ctx.Owner;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var cost = (ctx.ChooseMonster(Offerable(ctx), monster => -monster.Attack) with { IgnoresShield = true }).OnActivation();
        yield return cost;
        if (cost.Chosen is not { } offered) yield break;
        yield return ctx.Tribute(offered).OnActivation();
        foreach (var step in Effect(ctx, offered)) yield return step;
    }

    protected abstract IEnumerable<EffectStep> Effect(EffectContext ctx, FieldMonster offered);
}

// "Offer 1 monster on your side of the field as a Tribute to inflict 500 points of Direct Damage to your opponent's
// Life Points." The CPU uses it only to finish the duel.
[CardId(511)]
public sealed class CannonSoldier : TributeEffectMonster
{
    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.LifePoints[ctx.Opponent] <= 500;

    protected override IEnumerable<EffectStep> Effect(EffectContext ctx, FieldMonster offered)
    {
        yield return ctx.Damage(ctx.Opponent, 500);
    }
}

// "Offer 1 monster on your side of the field as a Tribute to inflict Direct Damage equal to half of the Tribute
// monster's ATK to your opponent's Life Points." The ATK read is the one on the field when it is offered. The CPU
// uses it only to finish the duel.
[CardId(88)]
public sealed class CatapultTurtle : TributeEffectMonster
{
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Any(monster => monster.Attack / 2 >= ctx.Board.LifePoints[ctx.Opponent]);

    protected override IEnumerable<EffectStep> Effect(EffectContext ctx, FieldMonster offered)
    {
        if (offered.Attack / 2 > 0) yield return ctx.Damage(ctx.Opponent, offered.Attack / 2);
    }
}

// "Offer 1 monster on your side of the field as a Tribute to increase this monster's ATK by 700 points until the end
// of the turn." Another own monster is offered. The CPU does not use it.
[CardId(261)]
public sealed class TheLittleSwordsmanOfAile : TributeEffectMonster
{
    protected override Func<FieldMonster, bool> Offerable(EffectContext ctx) => monster =>
        monster.Side == ctx.Owner && !(ctx.SelfOnField is { } self && self.Slot == monster.Slot);

    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    protected override IEnumerable<EffectStep> Effect(EffectContext ctx, FieldMonster offered)
    {
        if (ctx.SelfOnField is { } self) yield return ctx.ChangeStats(self, 700);
    }
}
