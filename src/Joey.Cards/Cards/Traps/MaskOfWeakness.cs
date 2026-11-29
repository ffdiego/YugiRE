namespace Joey.Cards;

// "This card can only be activated in the Battle Phase. Select 1 attacking monster and
// decrease the selected monster's ATK by 700 points during the turn this card is activated."
[CardId(1415)]
public sealed class MaskOfWeakness : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.ChangeStats(attack.Attacker, attack: -700);
    }
}
