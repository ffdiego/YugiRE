namespace Joey.Cards;

// "Select 2 Monster Cards from your opponent's Graveyard. These Monster Cards are removed from play for the remainder
// of the Duel." Conservative: it needs 2 monsters there.
[CardId(1011)]
public sealed class GravediggerGhoul : SpellCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.CanBanishFromGraveyards(ctx.Owner) && ctx.Board.GraveyardOf(ctx.Opponent).Count(card => card.IsMonster) >= 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromOpponentGraveyard(card => card.IsMonster, min: 2, max: 2, card => card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Banish(card);
    }
}

// "You can discard up to 3 Monster Cards from your hand to the Graveyard." At least 1. The CPU does not use it.
[CardId(1025)]
public sealed class TheCheerfulCoffin : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.HandHas(ctx.Owner, card => card.IsMonster);

    public override bool CpuWantsToActivate(EffectContext ctx) => false;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = ctx.ChooseFromHand(card => card.IsMonster, min: 1, max: 3, card => -card.Attack);
        yield return pick;
        foreach (var card in pick.Chosen) yield return ctx.Discard(card);
    }
}
