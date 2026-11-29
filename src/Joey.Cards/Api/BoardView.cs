namespace Joey.Cards;

/// <summary>A monster on the field, as card code sees it. Attack/Defense are current values.</summary>
public sealed record FieldMonster(int Side, int Slot, CardInfo Card, bool FaceDown, bool InDefensePosition, int Attack, int Defense);

/// <summary>An attack being declared: the attacker and its target (null for a direct attack).</summary>
public sealed record AttackView(FieldMonster Attacker, FieldMonster? Target);

/// <summary>Read-only snapshot of the duel for deciding what an effect does.</summary>
public sealed record BoardView(IReadOnlyList<FieldMonster> Monsters, IReadOnlyList<int> DeckCounts,
    IReadOnlyList<IReadOnlyList<CardInfo>> Graveyards)
{
    public static readonly BoardView Empty = new([], [0, 0], [[], []]);

    public IReadOnlyList<CardInfo> GraveyardOf(int side) => Graveyards[side];

    public IEnumerable<FieldMonster> MonstersOf(int side) => Monsters.Where(monster => monster.Side == side);

    public int DeckCount(int side) => DeckCounts[side];
}
