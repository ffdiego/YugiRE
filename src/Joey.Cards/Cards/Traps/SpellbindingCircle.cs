namespace Joey.Cards;

// "Select 1 monster. As long as this card remains face-up on the field, the selected monster cannot attack or
// change its battle position except by the effect of a Spell, Trap or Effect Monster Card. When the selected
// monster is destroyed, this card is destroyed."
// Joey offers it when the opponent declares an attack (exodia replay: 0x91 type 5 after 033, then the attack is not
// calculated). The selected monster is the attacker. Not yet modeled: the position lock and the destruction link.
[CardId(348)]
public sealed class SpellbindingCircle : AttackResponseTrap
{
    public override bool StaysFaceUpAfterResolving => true;

    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.PreventAttack(attack.Attacker, whileSourceFaceUp: true);
        yield return ctx.NegateAttack();
    }
}
