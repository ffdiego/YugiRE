namespace Joey.Cards;

// "When an opponent's monster attacks one of your Defense Position monsters and the ATK of the attacking monster is lower
// than the DEF of your monster, destroy the attacking monster."
// Native (RE/docs/evidence/c-destruction-punch.txt): availability 00583370 answers timing 0xD (descriptor 0x340) for the
// defending side when the attacked block (A57854/A57844, built by 005B7C50 at damage calculation) has the Defense bit
// 0x20 and the attacker's ATK is below that DEF; primary 0058DE30 destroys the attacking monster (005747E0 mode 3).
// Hypothesis: the engine offers it in the attack declaration window, the only battle window it has; the native window
// comes after the battle values are computed, when a face-down target is already revealed. So only a face-up target is
// answered here: destroying the attacker before a face-down target is revealed would skip its reveal and FLIP.
[CardId(1535)]
public sealed class DestructionPunch : AttackResponseTrap
{
    public override bool RespondsToAttack(EffectContext ctx, AttackView attack) =>
        attack.Target is { InDefensePosition: true, FaceDown: false } target && target.Side == ctx.Owner &&
        attack.Attacker.Attack < target.Defense;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.Destroy(attack.Attacker);
    }
}
