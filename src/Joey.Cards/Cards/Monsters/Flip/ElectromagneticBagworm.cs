namespace Joey.Cards;

// "FLIP: Gives you control of one of your opponent's Machine-Type monsters until your next End Phase. Any monster
// which destroys this card during battle has their ATK and DEF reduced by 500 points."
// Limitation: control returns at the end of the current turn, which is the controller's next End Phase when the
// FLIP happens on their own turn; a FLIP on the opponent's turn is not modelled separately.
[CardId(1255)]
public sealed class ElectromagneticBagworm : FlipMonster
{
    private const int Machine = 7;

    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.Board.MonstersOf(ctx.Owner).Count() >= 5) yield break; // needs a free Monster Zone
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && monster.Card.MonsterType == Machine && !monster.FaceDown,
            monster => monster.Attack).OnActivation();
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.TakeControlUntilEndOfTurn(target);
    }

    public override bool CpuWantsToFlip(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Any(monster => !monster.FaceDown && monster.Card.MonsterType == Machine);

    public override (int Attack, int Defense) StatChangeForDestroyer => (-500, -500);
}
