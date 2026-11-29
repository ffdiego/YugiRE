namespace Joey.Cards;

// "Activate only when your opponent's monster declares an attack. Negate the
// attack and end the Battle Phase."
[CardId(960)]
public sealed class NegateAttack : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.NegateAttack(endBattlePhase: true);
    }
}
