namespace Joey.Cards;

// "Any damage inflicted by an opponent's monster is decreased to 0 during the turn this card is activated."
// Native 005897B0 sets the owner's flag 0x16 (00579930). Offered when the opponent declares an attack; the attack
// goes on and monsters are still destroyed. Only Battle Damage is prevented (effect damage from a monster is not).
[CardId(1055)]
public sealed class Waboku : AttackResponseTrap
{
    public override IEnumerable<EffectStep> OnOpponentAttack(EffectContext ctx, AttackView attack)
    {
        yield return ctx.PreventBattleDamageThisTurn();
    }
}
