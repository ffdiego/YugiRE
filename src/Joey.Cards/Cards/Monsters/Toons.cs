namespace Joey.Cards;

// "This card cannot be summoned unless "Toon World" is on the field. This card cannot attack in the
// same turn that it is summoned. Pay 500 Life Points each time this monster attacks. When "Toon World"
// is destroyed, this card is also destroyed. If your opponent doesn't control a Toon monster on the
// field, this card may inflict Direct Damage to your opponent's Life Points. If a Toon monster is on
// your opponent's side of the field, your attacks must target the Toon monster."
// Native: the Toons are 0x2D6-0x2D8 and 0x2FE (005675F0). 005AAE00 Special Summons them from the hand
// while their controller's Toon World is face-up (00569CB0), with Tributes by Level as for a Normal
// Summon (Level 5-6: 1, 7+: 2); 00577280/00579330 destroy the face-up Toons of both players when
// Toon World leaves the field.
[CardId(726, 727, 728, 766)]
public sealed class ToonMonster : MonsterCard
{
    public const string ToonWorld = "Toon World";

    public override string? SummonedFromHandOnlyWith => ToonWorld;

    public override bool CannotAttackTurnSummoned => true;

    public override int AttackLifePointCost(EffectContext ctx, FieldMonster attacker) =>
        ctx.SelfOnField is { } self && (self.Side, self.Slot) == (attacker.Side, attacker.Slot) ? 500 : 0;

    public override bool AttacksDirectlyPast(FieldMonster opponentMonster) => !IsToon(opponentMonster);

    public override bool MayAttack(FieldMonster target, BoardView board) =>
        IsToon(target) || !board.MonstersOf(target.Side).Any(IsToon);

    public static bool IsToon(FieldMonster monster) => !monster.FaceDown && CardRegistry.For(monster.Card.Id) is ToonMonster;
}
