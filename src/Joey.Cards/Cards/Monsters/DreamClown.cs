namespace Joey.Cards;

// "When this card is changed from Attack Position to Defense Position, select and destroy
// 1 monster on your opponent's side of the field."
[CardId(119)]
public sealed class DreamClown : EffectMonster
{
    public override IEnumerable<EffectStep> OnChangedToDefense(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent, monster => 1 + Math.Max(monster.Attack, monster.Defense));
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.Destroy(target);
    }

    public override bool CpuWantsToChangeToDefense(EffectContext ctx) => ctx.Board.MonstersOf(ctx.Opponent).Any();
}
