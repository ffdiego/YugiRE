namespace Joey.Cards;

// "When this card is Summoned (including Special Summon) it adopts the original ATK and DEF of 1
// opponent's monster."
// Face-up monsters only; "original" is the printed value, and the change lasts while Copycat is on the field.
[CardId(1246)]
public sealed class Copycat : EffectMonster
{
    public override IEnumerable<EffectStep> OnSummoned(EffectContext ctx, DuelEventView e)
    {
        if (e.Monster is not { } self) yield break;
        var pick = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && !monster.FaceDown,
            monster => monster.Card.Attack);
        yield return pick;
        if (pick.Chosen is { } target)
            yield return ctx.ChangeStats(self, target.Card.Attack - self.Card.Attack,
                target.Card.Defense - self.Card.Defense, untilEndOfTurn: false);
    }
}
