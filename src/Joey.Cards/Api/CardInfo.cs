namespace Joey.Cards;

/// <summary>Read-only facts about a card, as card code sees them.</summary>
public sealed record CardInfo(ushort Id, string Name, bool IsMonster, int Attack, int Defense, int Level);
