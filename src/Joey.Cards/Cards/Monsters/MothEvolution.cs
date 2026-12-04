namespace Joey.Cards;

// Cocoon of Evolution (71): "You may treat this card as an Equip Spell Card on a face-up "Petit Moth" on the field.
// When equipped, the ATK and DEF of "Petit Moth" becomes the same as "Cocoon of Evolution"." (EquipmentEffects 71:
// activated from the hand like an Equip Spell, native 00584500 / 0057A470.)
// Larvae Moth / Great Moth / Perfectly Ultimate Great Moth: "summoned by offering "Petit Moth" as a Tribute on the
// 2nd / 4th / 6th of your turns after it has been equipped with "Cocoon of Evolution"."
// Availability 00579A00: the Tribute is a Petit Moth (0x115) linked to a Cocoon (0x47) whose turn count is above 1,
// 3 or 5 (Larvae 0x37, Great 0x38, Perfectly Ultimate 0x42). The count is read as the Petit Moth controller's turns
// that began since the Cocoon was equipped.
public abstract class MothEvolution(int turns) : MonsterCard
{
    private const ushort PetitMoth = 277, CocoonOfEvolution = 71;

    public override IReadOnlyList<ushort> SpecialSummonTributes => [PetitMoth];

    public override bool AcceptsNamedTribute(BoardView board, FieldMonster tribute) =>
        !tribute.FaceDown && board.SpellTraps.Any(card => !card.FaceDown && card.Card.Id == CocoonOfEvolution &&
            card.EquippedTo == (tribute.Side, tribute.Slot) && OwnTurnsSince(board, card.EquippedTurn) >= turns);

    // The controller's turns begun after the equip turn: turns alternate, so the next own turn is 2 later
    // (or 1 later when the opponent equipped it).
    private static int OwnTurnsSince(BoardView board, int equipped) => (board.Turn - equipped + 1) / 2;
}

[CardId(55)] public sealed class LarvaeMoth() : MothEvolution(2);
[CardId(56)] public sealed class GreatMoth() : MothEvolution(4);
[CardId(66)] public sealed class PerfectlyUltimateGreatMoth() : MothEvolution(6);
