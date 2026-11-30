namespace Joey.Cards;

// "If there are Monster Cards of the same name on the field, the ATK and DEF of those cards are
// increased by 500 points."
// Hypothesis: only face-up monsters count (a face-down card's name is hidden), on both sides.
[CardId(1178)]
public sealed class AquaChorus : TrapCard
{
    public override bool CpuWantsToActivate(EffectContext ctx) =>
        ctx.Board.MonstersOf(ctx.Owner).Where(m => !m.FaceDown)
            .GroupBy(m => m.Card.Id).Any(group => group.Count() >= 2);

    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        monsters.Count(other => !other.FaceDown && other.Card.Name == monster.Card.Name) >= 2 ? (500, 500) : default;
}
