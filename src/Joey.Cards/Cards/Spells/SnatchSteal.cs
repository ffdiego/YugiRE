namespace Joey.Cards;

// "Take control of 1 of your opponent's face-up monsters. Your opponent gains 1000 Life Points at each
// of his/her Standby Phases."
// An Equip Spell: availability 00580E80 (an opposing monster, a free own zone); the target is picked on
// activation (00579CE0 + Lord of D.'s filter 0056C510) and the primary 005899A0 links this card to it as
// equipment (00574990). Control lasts while the link does: when this card leaves the field the monster
// goes back to the opponent; when the monster leaves, the link destroys this card.
[CardId(1068)]
public sealed class SnatchSteal : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.FreeMonsterZones > 0 && Targets(ctx).Any();

    // The CPU takes a strong monster.
    public override bool CpuWantsToActivate(EffectContext ctx) => Targets(ctx).Any(monster => monster.Attack >= 1500);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = ctx.ChooseMonster(monster => monster.Side == ctx.Opponent && !monster.FaceDown,
            monster => monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        yield return ctx.EquipSelfTo(chosen);
        yield return ctx.GiveControl(chosen, ctx.Owner);
    }

    public override IEnumerable<EffectStep> OnStandbyPhase(EffectContext ctx)
    {
        if (ctx.Board.ActivePlayer == ctx.Opponent) yield return ctx.GainLifePoints(ctx.Opponent, 1000);
    }

    public override IEnumerable<EffectStep> OnLeftField(EffectContext ctx)
    {
        if (ctx.LinkedMonster is { } monster && monster.Side == ctx.Owner) yield return ctx.GiveControl(monster, ctx.Opponent);
    }

    private static IEnumerable<FieldMonster> Targets(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Opponent).Where(monster => !monster.FaceDown && !monster.Shielded);
}
