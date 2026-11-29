namespace Joey.Cards;

// "FLIP : As long as this card remains on the field, 1 designated monster cannot attack."
[CardId(729)]
public sealed class DarkEyesIllusionist : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        var pick = ctx.ChooseMonster(monster => true,
            monster => monster.Side == ctx.Opponent ? 1 + monster.Attack : -1);
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.PreventAttack(target);
    }
}
