namespace Joey.Cards;

// "Toss a coin 3 times. If 2 out of 3 results are Heads, destroy 1 monster on your opponent's side of the field.
// This card's effect can only be used during your own turn, once per turn."
// Native 00580050 (once per turn, bit 9), 005871A0: the opposing monster is picked on activation, three coins land
// together (bank E1), and two or more heads destroy it.
[CardId(742)]
public sealed class BarrelDragon : EffectMonster
{
    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfOnField is { FaceDown: false } && ctx.Board.MonstersOf(ctx.Opponent).Any();

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.FaceDown ? 1500 : monster.Attack).OnActivation();
        yield return target;
        var coins = ctx.TossCoins(3);
        yield return coins;
        if (coins.Heads >= 2 && target.Chosen is { } chosen) yield return ctx.Destroy(chosen);
    }
}
