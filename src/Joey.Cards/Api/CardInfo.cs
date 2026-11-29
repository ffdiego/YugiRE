namespace Joey.Cards;

/// <summary>Monster Attributes, with the DAT codes (Properties bits 29-31).</summary>
public enum CardAttribute : byte { None = 0, Light = 1, Dark = 2, Water = 3, Fire = 4, Earth = 5, Wind = 6 }

/// <summary>Read-only facts about a card, as card code sees them.</summary>
public sealed record CardInfo(ushort Id, string Name, bool IsMonster, int Attack, int Defense, int Level,
    CardAttribute Attribute = CardAttribute.None);
