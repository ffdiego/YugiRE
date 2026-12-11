namespace Joey.Cards;

// "Select 1 face-up monster on the field. Equip this monster with all face-up Equip Cards on the field. If the target of
// the Equip Card is not correct, destroy the Equip Card."
// Native (RE/docs/evidence/c-batch-1211.txt): availability 00583180 needs an Equip Card on the field; candidate
// 0057AE20 is a face-up monster (target_preparation 005974D0 → 00593440 for the human); primary 00590BA0 switches
// each Equip Card not already on it that fits (0056FC50, 00574AC0) and destroys the others (00576940).
// Equip Traps and Premature Burial-like links are not Equip Cards here (they stay where they are).
[CardId(1527)]
public sealed class CollectedPower : TrapCard
{
    public override bool CanActivate(EffectContext ctx) =>
        ctx.Board.SpellTraps.Any(IsEquipSpell) && ctx.Board.Monsters.Any(monster => !monster.FaceDown);

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // The CPU gathers the Equip Cards on its strongest monster.
        var target = ctx.ChooseMonster(monster => !monster.FaceDown,
            monster => (monster.Side == ctx.Owner ? 10000 : 0) + monster.Attack).OnActivation();
        yield return target;
        if (target.Chosen is not { } chosen) yield break;
        // As 00590BA0: state 0x7F switches every fitting card, state 0x7E then destroys the ones that did not fit.
        var others = ctx.Board.SpellTraps.Where(IsEquipSpell).Where(equip => equip.EquippedTo != (chosen.Side, chosen.Slot)).ToList();
        var fitting = others.Where(equip => ctx.Board.EquipFits(equip, chosen)).ToList();
        foreach (var equip in fitting) yield return ctx.MoveEquipment(equip, chosen);
        foreach (var equip in others.Except(fitting)) yield return ctx.Destroy(equip);
    }

    // The CPU gathers on its strongest monster only when that wins more than it loses: bonuses moved to it or handicaps
    // destroyed count for it; handicaps moved to it and its own bonuses destroyed count against it.
    public override bool CpuWantsToActivate(EffectContext ctx)
    {
        if (ctx.Board.MonstersOf(ctx.Owner).Where(monster => !monster.FaceDown).MaxBy(monster => monster.Attack) is not { } target)
            return false;
        int score = 0;
        foreach (var equip in ctx.Board.SpellTraps.Where(IsEquipSpell))
        {
            if (equip.EquippedTo is not { } on || on == (target.Side, target.Slot)) continue;
            bool helps = EquipmentEffects.Helps(equip.Card.Id), ownSide = on.Side == ctx.Owner;
            score += ctx.Board.EquipFits(equip, target)
                ? helps ? (ownSide ? 0 : 1) : -1
                : helps == ownSide ? -1 : 1;
        }
        return score > 0;
    }

    private static bool IsEquipSpell(FieldSpellTrap card) =>
        !card.FaceDown && card.Card.IsSpell && card.Card.SpellSubtype == 3 && card.EquippedTo is not null;
}
