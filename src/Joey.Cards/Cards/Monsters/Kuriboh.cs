namespace Joey.Cards;

// "During damage calculation, if your opponent's monster attacks: you can discard this card from your hand to reduce the Battle Damage you take
// from that battle to 0." Exodia2 records 624-630: 031, 03C, the discard (072, 0EA, 08E), no 043, then 07C.
// Limitation: offered for battle damage from a targeted attack only (not a direct attack).
[CardId(57)]
public sealed class Kuriboh : EffectMonster
{
    public override bool CancelsBattleDamageFromHand => true;
}
