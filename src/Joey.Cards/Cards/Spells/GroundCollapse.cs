namespace Joey.Cards;

// "Select 2 Monster Card Zones on the field (you cannot select a zone occupied by a Monster Card). The selected
// zones cannot be used as long as this card remains face-up on the field."
// Native (chainlink replay 444-451): the zones are two empty zones of the opponent's field. The App has no zone
// picker yet: without a chooser the duel takes the opponent's lowest free zones.
[CardId(1320)]
public sealed class GroundCollapse : SpellCard
{
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) => FreeZones(ctx) >= 2;

    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Count() < 3 && FreeZones(ctx) >= 2;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var pick = new ChooseMonsterZones(ctx.Owner, 2, (side, slot) => side == ctx.Opponent ? 10 - slot : -slot);
        yield return pick;
        if (pick.Chosen.Count > 0) yield return new BlockMonsterZones(pick.Chosen);
    }

    private static int FreeZones(EffectContext ctx) =>
        10 - ctx.Board.Monsters.Count - ctx.Board.BlockedMonsterZones.Count;
}
