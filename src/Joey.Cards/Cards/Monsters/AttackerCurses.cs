namespace Joey.Cards;

// Monsters that mark the monster attacking them; applied after the damage, like Wall of Illusion. Neither card has
// a native callback in the catalog (the rule lives in the battle code), so the timing follows the existing
// "attacked" hook.

// "A non Zombie-Type monster attacking "Electric Lizard" cannot attack on its following turn."
[CardId(609)]
public sealed class ElectricLizard : EffectMonster
{
    private const int Zombie = 2;

    public override IEnumerable<EffectStep> OnAttacked(EffectContext ctx) =>
        ctx.BattleAttacker is { } attacker && attacker.Card.MonsterType != Zombie ? [ctx.BarAttackNextTurn(attacker)] : [];
}

// "A non Machine-Type Monster attacking "Steel Scorpion" will be destroyed at the End Phase of your opponent's 2nd
// turn after the attack." The OCG text counts the opponent's End Phases from the attack's own turn ("the
// opponent's 2nd End Phase"), so it is destroyed in the End Phase two turns after the attack.
[CardId(393)]
public sealed class SteelScorpion : EffectMonster
{
    private const int Machine = 7;

    public override IEnumerable<EffectStep> OnAttacked(EffectContext ctx) =>
        ctx.BattleAttacker is { } attacker && attacker.Card.MonsterType != Machine
            ? [ctx.DestroyAtEndOfTurnAfter(attacker, turnsLater: 2)] : [];
}
