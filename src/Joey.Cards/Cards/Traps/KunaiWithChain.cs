namespace Joey.Cards;

// "You can shift an opponent's monster in Attack Position to Defense Position. In addition,
// you can increase the ATK of 1 of your own monsters by 500 points."
// Native (RE/docs/evidence/v48-field-pick-targets.txt 00594520, v48-kunai.txt 0058CCA0, v48-nbutton*.txt):
// - target_preparation case 0: in the attack-declaration context 0x480, with the attacker in face-up Attack Position, not
//   shielded (0056C510) and the opponent's, the human gets dlg 0x103 in the option window (type 3, no cancel) and the CPU
//   takes "both"; with no own face-up monster to equip, only the Defense shift happens (no window); outside that context,
//   only the equip. The maintainer saw the 3 options as the human in the original (11/12/2026).
// - case 1 stores option + 1: 1 = Defense only (no equip pick), 2 = Equip only, 3 = both; cases 2/3: dlg 0x79 (OK) and the
//   own monster is clicked.
// - resolution 0058CCA0: state 0x80 shifts the attacker (still the opponent's, in Attack Position) to Defense unless the
//   option is 2; state 0x7F equips (+500, EquipmentEffects) unless the option is 1. A Defense-only Kunai equips nothing and
//   goes to the Graveyard like any Normal Trap; an equipped one stays face-up as its Equip Trap.
[CardId(650)]
public sealed class KunaiWithChain : TrapCard, IAttackResponse
{
    private const string WhichEffect = "Activate which effect?\n\n  Effect: Place monster in Defense Position\n" +
        "  Equip effect: Raise ATK\n  Both effects"; // dlg 0x103
    private const int DefenseOnly = 0, EquipOnly = 1, Both = 2;

    public override bool CanActivate(EffectContext ctx) =>
        ctx.SelfSpellTrap is not { FaceDown: false } && ctx.Board.Monsters.Any(monster => Equippable(ctx, monster));

    public bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Attacker is { FaceDown: false, InDefensePosition: false, Shielded: false } attacker &&
        attacker.Side != ctx.Owner;

    public override IEnumerable<EffectStep> OnActivate(EffectContext ctx) => Equip(ctx);

    public IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        if (!RespondsToAttack(ctx, attack))
        {
            foreach (var step in Equip(ctx)) yield return step;
            yield break;
        }
        int option = DefenseOnly;
        if (ctx.Board.Monsters.Any(monster => Equippable(ctx, monster)))
        {
            var which = new ChooseOption(ctx.Owner, WhichEffect, 3) { CpuOption = Both }.OnActivation();
            yield return which;
            option = which.Chosen;
        }
        FieldMonster? own = null;
        if (option != DefenseOnly)
        {
            var target = PickOwn(ctx);
            yield return target;
            own = target.Chosen;
        }
        if (option != EquipOnly) yield return ctx.ChangePosition(attack.Attacker);
        if (own is not null) yield return ctx.EquipSelfTo(own);
    }

    private static IEnumerable<EffectStep> Equip(EffectContext ctx)
    {
        var target = PickOwn(ctx);
        yield return target;
        if (target.Chosen is { } own) yield return ctx.EquipSelfTo(own);
    }

    private static ChooseMonster PickOwn(EffectContext ctx) =>
        (ctx.ChooseMonster(monster => Equippable(ctx, monster), monster => monster.Attack) with
            { Prompt = "Designate one of your own monster that you wish to equip." }).OnActivation(); // dlg 0x79

    private static bool Equippable(EffectContext ctx, FieldMonster monster) =>
        monster.Side == ctx.Owner && !monster.FaceDown && !monster.Shielded;
}
