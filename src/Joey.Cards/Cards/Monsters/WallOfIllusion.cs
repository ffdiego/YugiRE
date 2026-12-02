namespace Joey.Cards;

// "The monster attacking this creature is returned to its owner's hand. Any damage resulting
// from the attack is calculated normally."
// Native order (exodia replay, records 53-59): flip, battle result 030/031, damage 043, then the effect (072).
[CardId(1049)]
public sealed class WallOfIllusion : EffectMonster
{
    public override IEnumerable<EffectStep> OnAttacked(EffectContext ctx) =>
        ctx.BattleAttacker is { } attacker ? [ctx.ReturnToHand(attacker)] : [];
}
