namespace Joey.Cards;

// "Select 2 Monster Card Zones on the field (you cannot select a zone occupied by a Monster Card). The selected
// zones cannot be used as long as this card remains face-up on the field."
// The maintainer (02/12/2026): the player does not choose; the zones come in the same priority order as for summons
// (chainlink replay 444-451: the opponent's zones 0 and 1). Unknown: what happens when the opponent has 4 or 5 monsters;
// here it needs 2 free zones to activate and blocks the lowest ones.
[CardId(1320)]
public sealed class GroundCollapse : SpellCard
{
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => FreeZones(ctx) >= 2;

    public override bool CpuWantsToActivate(EffectContext ctx) => FreeZones(ctx) >= 2 && ctx.Board.MonstersOf(ctx.Opponent).Count() < 3;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        yield return new BlockFreeMonsterZones(ctx.Opponent, 2);
    }

    private static int FreeZones(EffectContext ctx) =>
        5 - ctx.Board.MonstersOf(ctx.Opponent).Count() - ctx.Board.BlockedMonsterZones.Count(zone => zone.Side == ctx.Opponent);
}
