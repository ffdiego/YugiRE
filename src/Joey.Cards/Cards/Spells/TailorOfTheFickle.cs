namespace Joey.Cards;

// "Select 1 equipped Equip Card and switch it to another correct target."
// Native (RE/docs/evidence/c-batch-1211.txt): candidate 0057B3B0 is a face-up Equip Card with another correct target
// (0056FC50); target_preparation 00595780 shows dlg 0x8B and the human clicks the Equip Card, then dlg 0x8C with its
// name and the human clicks the new monster; primary 00589C70 switches the link (00574AC0).
[CardId(1074)]
public sealed class TailorOfTheFickle : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(equip => Movable(ctx, equip));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        // The CPU takes an Equip Card from an opposing monster to one of its own, or moves its own to its best monster.
        var equip = (ctx.ChooseSpellTrap(card => Movable(ctx, card),
                card => card.EquippedTo is { Side: var side } && side != ctx.Owner ? 1 : 0) with
            { Prompt = "Designate the Equip Card that you wish to switch over." }).OnActivation();
        yield return equip;
        if (equip.Chosen is not { } chosen) yield break;
        var monster = (ctx.ChooseMonster(target => ctx.Board.EquipFits(chosen, target),
                target => (target.Side == ctx.Owner ? 10000 : 0) + target.Attack) with
            { Prompt = $"Designate the monster that you wish to switch over @2{chosen.Card.Name}@0." }).OnActivation();
        yield return monster;
        if (monster.Chosen is { } to) yield return ctx.MoveEquipment(chosen, to);
    }

    private static bool Movable(EffectContext ctx, FieldSpellTrap equip) =>
        equip.EquippedTo is not null && ctx.Board.Monsters.Any(monster => ctx.Board.EquipFits(equip, monster));
}
