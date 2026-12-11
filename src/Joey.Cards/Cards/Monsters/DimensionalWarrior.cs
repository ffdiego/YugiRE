namespace Joey.Cards;

// "If this card battles with another monster, after damage calculation remove from play both that monster and this card."
// Native primary 0058CC00 (RE/docs/evidence/c-dimensional-warrior.txt), called with the battle blocks of 005B7C50: for
// each battler, from the turn player's side, a monster still on the field is removed from play (00577950) and one marked
// destroyed by the battle (flag 0x10) is removed from play instead of going to the Graveyard (00578250).
[CardId(255)]
public sealed class DimensionalWarrior : EffectMonster
{
    public override bool BanishesBattlersAfterDamage => true;
}
