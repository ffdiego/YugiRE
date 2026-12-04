namespace Joey.Cards;

// "FLIP: Select 1 opponent's monster and switch control of it with this card. This effect cannot be activated during
// the Battle Phase."
// Native 0057FAC0 (not in the Battle Phase) and 00586330: the two monsters change sides for good.
[CardId(640)]
public sealed class InvaderOfTheThrone : FlipMonster
{
    public override IEnumerable<EffectStep> OnFlip(EffectContext ctx)
    {
        if (ctx.Board.IsBattlePhase || ctx.SelfOnField is not { } self) yield break;
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent,
            monster => monster.FaceDown ? 1500 : monster.Attack);
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        // The side with a free zone takes its new monster first, freeing a zone for the other.
        if (ctx.FreeMonsterZonesOf(ctx.Owner) > 0)
        {
            yield return ctx.GiveControl(chosen, ctx.Owner);
            yield return ctx.GiveControl(self, ctx.Opponent);
        }
        else
        {
            yield return ctx.GiveControl(self, ctx.Opponent);
            yield return ctx.GiveControl(chosen, ctx.Owner);
        }
    }
}
