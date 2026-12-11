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
        // The CPU moves a bonus from an opposing monster to its own, or a handicap from its own to an opposing one.
        var equip = (ctx.ChooseSpellTrap(card => Movable(ctx, card), card => Worth(ctx, card) ? 1 : 0) with
            { Prompt = "Designate the Equip Card that you wish to switch over." }).OnActivation();
        yield return equip;
        if (equip.Chosen is not { } chosen) yield break;
        bool helps = EquipmentEffects.Helps(chosen.Card.Id);
        var monster = (ctx.ChooseMonster(target => ctx.Board.EquipFits(chosen, target),
                target => ((target.Side == ctx.Owner) == helps ? 10000 : 0) + target.Attack) with
            { Prompt = $"Designate the monster that you wish to switch over @2{chosen.Card.Name}@0." }).OnActivation();
        yield return monster;
        if (monster.Chosen is { } to) yield return ctx.MoveEquipment(chosen, to);
    }

    public override bool CpuWantsToActivate(EffectContext ctx) => ctx.Board.SpellTraps.Any(card => Movable(ctx, card) && Worth(ctx, card));

    // The move gains something for the CPU: the Equip Card sits on the wrong side and fits a monster on the right one.
    private static bool Worth(EffectContext ctx, FieldSpellTrap equip)
    {
        if (equip.EquippedTo is not { } on) return false;
        bool helps = EquipmentEffects.Helps(equip.Card.Id);
        int wanted = helps ? ctx.Owner : ctx.Opponent;
        return on.Side != wanted && ctx.Board.MonstersOf(wanted).Any(monster => ctx.Board.EquipFits(equip, monster));
    }

    private static bool Movable(EffectContext ctx, FieldSpellTrap equip) =>
        equip.EquippedTo is not null && ctx.Board.Monsters.Any(monster => ctx.Board.EquipFits(equip, monster));
}
