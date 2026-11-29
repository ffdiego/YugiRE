namespace Joey.Cards;

// "When your opponent's monster attacks, increase your Life Points by the attacking monster's ATK points."
[CardId(1098)]
public sealed class EnchantedJavelin : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        if (attack.Attacker.Attack > 0) yield return ctx.GainLifePoints(ctx.Owner, attack.Attacker.Attack);
    }
}
