namespace Joey.Cards;

// "This card cannot attack unless you offer 1 of your monsters on the field as a Tribute. The ATK of
// this card increases by 200 points for each Insect-Type monster on the field. When this card
// destroys an enemy monster, you can place an "Insect Monster Token" ... at the end of your turn."
// The ATK bonus counts face-up Insects on both sides, itself included. The Tribute to attack is the
// generic attack cost. Native: a Queen that destroys the opposing monster in battle, attacking or
// defending, is marked (5A3812/5A39B6, link type 3); End Phase handler 005A4AB0 (table 005DD010)
// summons token 0x780 face-up in Attack Position for each marked face-up Queen whose controller has
// a free zone, then clears the mark. The CPU and the player are not asked.
[CardId(761)]
public sealed class InsectQueen : EffectMonster
{
    private const int Insect = 10;

    public override bool TributesToAttack => true;

    public override ushort? EndPhaseTokenAfterBattleWin => InsectMonsterToken;

    private const ushort InsectMonsterToken = 1920;

    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        self is { } queen && (monster.Side, monster.Slot) == (queen.Side, queen.Slot)
            ? (200 * monsters.Count(other => !other.FaceDown && other.Card.MonsterType == Insect), 0)
            : default;
}
