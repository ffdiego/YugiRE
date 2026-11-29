namespace Joey.Cards;

// "FLIP: Change the Attack or Defense Position of 1 face-up monster on the field. The card must remain face-up."
[CardId(1330)]
public sealed class BiteShoes : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        // The CPU turns the strongest opposing attacker to Defense.
        var pick = ctx.ChooseMonster(monster => !monster.FaceDown,
            monster => monster.Side == ctx.Opponent && !monster.InDefensePosition ? monster.Attack : -monster.Attack);
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.ChangePosition(target);
    }
}
