namespace Joey.Cards;

// "This card can only be used to equip by a Warrior-Type monster to increase its ATK by 700 points.
// Any Dragon-Type monster battling a monster equipped with this card is automatically destroyed at
// the end of a Battle Phase, regardless of ATK/DEF. (Damage calculations are applied normally)."
// The equipment itself (Warrior only, +700) is the EquipmentEffects entry; this class adds the rider.
[CardId(1182)]
public sealed class SwordOfDragonsSoul : CardBehavior
{
    private const int Dragon = 1;

    public override bool DestroysBattleOpponentAtBattlePhaseEnd(CardInfo opponent) => opponent.MonsterType == Dragon;
}
