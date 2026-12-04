namespace Joey.Cards;

// "When this monster is attacked in face-down Defense Position, you can designate 1 opponent's monster as
// the attack's target instead. When this card is on the field, you can Special Summon "La Jinn the Mystical
// Genie of the Lamp" from your hand."
// Native: the summon procedure 005AAE00 lets La Jinn (0x17A) be Special Summoned from the hand while a
// face-up Ancient Lamp (0x4DB) is on either side (005699C0), like a Toon. The redirect (availability
// 00582140 / 0057B7D0, primary 0058D970 with prep 00596910, dlg 0xE2) moves the attack onto a monster of
// the attacker's own side; the battle engine only resolves battles between opposite sides, so it is not
// offered yet.
[CardId(1243)]
public sealed class AncientLamp : MonsterCard
{
    private const ushort LaJinn = 378;

    public override bool LetsSpecialSummonFromHand(CardInfo handMonster) => handMonster.Id == LaJinn;
}
