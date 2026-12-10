namespace Joey.Cards;

// "Destroy 1 face-up Monster Card and inflict Direct Damage equal to the destroyed card's ATK to the Life Points of
// both you and your opponent." The ATK is read before the destruction. The CPU targets the opponent's strongest
// face-up monster whose ATK it can survive.
[CardId(939)]
public sealed class RingOfDestruction : TrapCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.Monsters.Any(monster => !monster.FaceDown);

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && monster.Attack > 0 &&
            monster.Attack < ctx.Board.LifePoints[ctx.Owner]);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        int ownLife = ctx.Board.LifePoints[ctx.Owner];
        var pick = ctx.ChooseMonster(monster => !monster.FaceDown,
            monster => monster.Side == ctx.Opponent && monster.Attack < ownLife ? 1 + monster.Attack : -monster.Attack);
        yield return pick;
        if (pick.Chosen is not { } target) yield break;
        int damage = target.Attack;
        yield return ctx.Destroy(target);
        if (damage <= 0) yield break;
        yield return ctx.Damage(ctx.Owner, damage);
        yield return ctx.Damage(ctx.Opponent, damage);
    }
}

// "Select and destroy 2 of your monsters and 1 of your opponent's monsters." The CPU does not use it.
[CardId(1005)]
public sealed class TwoProngedAttack : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Count() >= 2 && ctx.Board.MonstersOf(ctx.Opponent).Any();

    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // 00594C00 shows dlg 0x82, 0x83 and 0x84 before each pick.
        var first = ctx.ChooseMonster(monster => monster.Side == ctx.Owner, monster => -monster.Attack) with
            { Prompt = "Designate the 1st of your monsters." };
        yield return first;
        if (first.Chosen is not { } a) yield break;
        var second = ctx.ChooseMonster(monster => monster.Side == ctx.Owner && monster.Slot != a.Slot, monster => -monster.Attack) with
            { Prompt = "Designate the 2nd of your monsters." };
        yield return second;
        if (second.Chosen is not { } b) yield break;
        var third = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent, monster => monster.Attack) with
            { Prompt = "Designate the opponent's monster that you wish to destroy." };
        yield return third;
        if (third.Chosen is not { } c) yield break;
        yield return ctx.Destroy(a);
        yield return ctx.Destroy(b);
        yield return ctx.Destroy(c);
    }
}
