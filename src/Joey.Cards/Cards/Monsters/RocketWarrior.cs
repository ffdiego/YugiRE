namespace Joey.Cards;

// DAT: "the monster it attacked loses 500 ATK until the end of the turn; its controller takes no battle damage" (exodia replay 411-414:
// 072 on the attack, then no Life Points row at all against a Defense Position monster).
// Limitation: the 500 ATK cut applies only to that battle, not for the rest of the turn.
[CardId(1231)]
public sealed class RocketWarrior : EffectMonster
{
    public override int AttackedMonsterAttackReduction => 500;
    public override bool TakesNoBattleDamage => true;
}
