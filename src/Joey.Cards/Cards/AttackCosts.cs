namespace Joey.Cards;

// "This card cannot attack unless you offer 1 of your monsters on the field as a Tribute."
[CardId(744)]
public sealed class PantherWarrior : EffectMonster
{
    public override bool TributesToAttack => true;
}

// "This card requires a cost of 1000 of your own Life Points to attack."
[CardId(550)]
public sealed class DarkElf : EffectMonster
{
    public override int AttackLifePointCost(EffectContext ctx, FieldMonster attacker) => 1000;
}

// "As long as this card remains face-up on the field, both you and your opponent must pay 500 Life
// Points per monster to attack." Native 0056B7D0 adds 500 per face-up Toll (0x42A).
[CardId(1066)]
public sealed class Toll : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    public override int AttackLifePointCost(EffectContext ctx, FieldMonster attacker) => 500;
}

// "Each time your opponent attacks with a monster, the opponent must send 1 card from the top of his/her Deck
// to the Graveyard."
[CardId(1063)]
public sealed class GravekeepersServant : SpellCard
{
    public override bool CanActivate(EffectContext ctx) => true;

    public override int AttackDeckCost(EffectContext ctx, FieldMonster attacker) => attacker.Side == ctx.Owner ? 0 : 1;
}
