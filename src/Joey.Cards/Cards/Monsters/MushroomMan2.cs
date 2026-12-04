namespace Joey.Cards;

// "A player controlling this monster loses 300 Life Points during each of his/her Standby Phases when this card is
// face-up on the field. Control of this card is shifted to your opponent by paying 500 Life Points at your own End
// Phase. This card returns to its original owner if it is destroyed and sent to the Graveyard."
// The last sentence is how every card already goes to its owner's Graveyard.
[CardId(552)]
public sealed class MushroomMan2 : EffectMonster
{
    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Owner && ctx.SelfOnField is not null)
            yield return ctx.LoseLifePoints(300);
    }

    public override IEnumerable<EffectStep> OnEndPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer != ctx.Owner || ctx.SelfOnField is not { } self ||
            ctx.Board.LifePoints[ctx.Owner] <= 500 || ctx.FreeMonsterZonesOf(ctx.Opponent) == 0) yield break;
        var pay = ctx.Confirm();
        yield return pay;
        if (!pay.Accepted) yield break;
        yield return ctx.LoseLifePoints(500);
        yield return ctx.GiveControl(self, ctx.Opponent);
    }
}
