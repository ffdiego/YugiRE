namespace Joey.Cards;

// "When this card is summoned (excluding Special Summon), it is placed on the field in Defense Position. This card
// can attack without being shifted to Attack Position. Damage results are calculated normally."
// No native callback is catalogued. A Normal Summon or Flip Summon leaves it in face-up Defense Position; it can
// declare attacks from either position, and its battles use its ATK as an attacker.
[CardId(796)]
public sealed class TotalDefenseShogun : EffectMonster
{
    public override bool SummonedInDefense => true;

    public override bool AttacksFromDefense => true;
}
