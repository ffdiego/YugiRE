namespace Joey.Cards;

// "In addition to the effects of Equip Cards, the ATK of this monster is increased by 500 points for each card
// equipped to this monster." No native callback is catalogued; each face-up Equip Card linked to it counts.
[CardId(492)]
public sealed class MahaVailo : EffectMonster
{
    public override (int Attack, int Defense) StatBonus(int owner, IReadOnlyList<StatTarget> monsters, StatTarget monster,
        StatTarget? self) =>
        self is { } me && monster.Side == me.Side && monster.Slot == me.Slot ? (500 * me.EquipCount, 0) : default;
}
