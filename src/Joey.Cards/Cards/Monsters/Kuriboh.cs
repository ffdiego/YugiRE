namespace Joey.Cards;

// "During damage calculation, if your opponent's monster attacks: you can discard this card from your hand to reduce the Battle Damage you take
// from that battle to 0." Exodia2 records 624-630: 031, 03C, the discard (072, 0EA, 08E), no 043, then 07C.
// Offered against a targeted or a direct attack (the direct case has no capture; asked at the same point, before 043).
[CardId(57, 1901)]
public sealed class Kuriboh : EffectMonster
{
    public override bool CancelsBattleDamageFromHand => true;
}
