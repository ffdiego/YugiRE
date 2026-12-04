namespace Joey.Cards;

// "You can remove up to 3 cards in your Graveyard from play to increase the ATK of this monster by 300 points for
// each card removed from play until the end of your opponent's next turn. This effect can only be used once during
// your turn."
// The removed cards are the cost, chosen on activation. The CPU removes as many as it can.
[CardId(1513)]
public sealed class BazooTheSoulEater : EffectMonster
{
    public override bool OncePerTurn => true;

    public override bool CanActivate(EffectContext ctx) => ctx.SelfOnField is not null &&
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) && ctx.Board.GraveyardOf(ctx.Owner).Count > 0;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromGraveyard(_ => true, min: 1, max: 3, card => card.IsMonster ? 1 : 2).OnActivation();
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Banish(card).OnActivation();
        if (ctx.SelfOnField is { } self && pick.Chosen.Count > 0)
            yield return ctx.ChangeStatsThroughNextTurn(self, 300 * pick.Chosen.Count);
    }
}
