namespace Joey.Cards;

// "A monster destroyed by this card can be Special Summoned in face-up Attack or Defense Position at the end of the
// Battle Phase to your side of the field."
// Availability 00582890: Special Summons allowed, a free Monster Zone, this card (0x53C) on its owner's field and
// the destroyed monster in the Graveyard and Special-Summonable. The primary 0058F9F0 summons it through 005ADB10
// with the position window. The offer is optional and comes when the Battle Phase ends.
[CardId(1340)]
public sealed class RedMoonBaby : EffectMonster
{
    public override IEnumerable<EffectStep> OnBattleVictimAtBattlePhaseEnd(EffectContext ctx, ZoneCard victim)
    {
        if (!ctx.CanSpecialSummon || ctx.FreeMonsterZones == 0 || !victim.Card.CanBeSpecialSummoned) yield break;
        var take = ctx.Confirm();
        yield return take;
        if (take.Accepted) yield return ctx.SpecialSummonAskingPosition(victim, toSide: ctx.Owner);
    }
}
