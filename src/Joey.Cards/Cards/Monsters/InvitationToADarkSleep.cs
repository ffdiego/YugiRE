namespace Joey.Cards;

// "When this monster is summoned (excluding Special Summon), select 1 of your opponent's
// monsters. As long as this card remains face-up on the field, the selected monster cannot attack."
[CardId(1332)]
public sealed class InvitationToADarkSleep : EffectMonster
{
    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        if (e.SpecialSummon) yield break;
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent, monster => 1 + monster.Attack);
        yield return pick;
        if (pick.Chosen is { } target) yield return ctx.PreventAttack(target, whileSourceFaceUp: true);
    }
}
