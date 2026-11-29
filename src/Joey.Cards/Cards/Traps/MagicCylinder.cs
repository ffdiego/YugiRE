namespace Joey.Cards;

// "Negate the attack of 1 of your opponent's monsters and inflict damage to your
// opponent's Life Points equal to the attacking monster's ATK."
[CardId(1214)]
public sealed class MagicCylinder : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.NegateAttack();
        if (attack.Attacker.Attack > 0) yield return ctx.Damage(ctx.Opponent, attack.Attacker.Attack);
    }
}
