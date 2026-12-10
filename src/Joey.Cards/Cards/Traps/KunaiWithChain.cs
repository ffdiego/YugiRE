namespace Joey.Cards;

// "You can shift an opponent's monster in Attack Position to Defense Position. In addition,
// you can increase the ATK of 1 of your own monsters by 500 points."
// Native (RE/docs/evidence/v48-field-pick-targets.txt 00594520, v48-kunai.txt): availability 0057FAE0 always allows it;
// target_preparation 00594520 offers the Defense shift only in the attack-declaration context 0x480 (window type 3,
// dlg 0x103; the CPU takes both), which the human's "activate a card?" prompt does not give. Proton capture
// (10/12/2026, scratch/proton-capture.h68QaQ): activated against an attack, it showed dlg 0x79, the own monster was
// clicked and Kunai stayed face-up as its Equip Trap (+500 ATK, EquipmentEffects), the battle going on. Ported as that
// Equip Trap; the Defense shift of the 0x480 context is not ported.
[CardId(650)]
public sealed class KunaiWithChain : TrapCard
{
    public override bool StaysFaceUpAfterResolving => true;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfSpellTrap is not { FaceDown: false } && ctx.Board.Monsters.Any(monster => Equippable(ctx, monster));

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx)
    {
        var target = (ctx.ChooseMonster(monster => Equippable(ctx, monster), monster => monster.Attack) with
            { Prompt = "Designate one of your own monster that you wish to equip." }).OnActivation();
        yield return target;
        if (target.Chosen is { } own) yield return ctx.EquipSelfTo(own);
    }

    private static bool Equippable(EffectContext ctx, FieldMonster monster) =>
        monster.Side == ctx.Owner && !monster.FaceDown && !monster.Shielded;
}
