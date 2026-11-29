namespace Joey.Cards;

/// <summary>A monster on the field, as card code sees it.</summary>
public sealed record FieldMonster(int Side, int Slot, CardInfo Card, bool FaceDown, bool Defense);

/// <summary>Read-only snapshot of the duel for deciding what an effect does.</summary>
public sealed record BoardView(IReadOnlyList<FieldMonster> Monsters, IReadOnlyList<int> DeckCounts)
{
    public static readonly BoardView Empty = new([], [0, 0]);

    public IEnumerable<FieldMonster> MonstersOf(int side) => Monsters.Where(monster => monster.Side == side);

    public int DeckCount(int side) => DeckCounts[side];
}
