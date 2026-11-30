namespace Joey.Cards;

// "This card cannot attack unless you offer 1 of your monsters on the field as a Tribute. The ATK of
// this card increases by 200 points for each Insect-Type monster on the field. When this card
// destroys an enemy monster, you can place an "Insect Monster Token" ... at the end of your turn."
// The ATK bonus counts face-up Insects on both sides, itself included. The Tribute to attack is the
// generic attack cost. The Insect Monster Token after a battle is not implemented yet.
[CardId(761)]
public sealed class InsectQueen : EffectMonster
{
    private const int Insect = 10;

    public override bool TributesToAttack => true;

    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        self is { } queen && (monster.Side, monster.Slot) == (queen.Side, queen.Slot)
            ? (200 * monsters.Count(other => !other.FaceDown && other.Card.MonsterType == Insect), 0)
            : default;
}
