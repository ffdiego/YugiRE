namespace Joey.Cards;

// "As long as this card remains face-up on the field, the Life Points of this card's controller
// increase by 500 points for each additional monster summoned (excluding Special Summon, but
// including your opponent's monsters)."
// Hypothesis: a Flip Summon counts as a summon; its own summon does not.
[CardId(165)]
public sealed class MysteriousPuppeteer : EffectMonster
{
    public override IEnumerable<EffectStep> OnDuelEvent(EffectContext ctx, DuelEventView e)
    {
        if (e.Kind != DuelEventKind.MonsterSummoned || e.SpecialSummon) yield break;
        if (e.Monster is { } summoned && ctx.SelfOnField is { } self &&
            (summoned.Side, summoned.Slot) == (self.Side, self.Slot)) yield break;
        yield return ctx.GainLifePoints(ctx.Owner, 500);
    }
}
