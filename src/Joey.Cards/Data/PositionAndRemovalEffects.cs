namespace Joey.Cards;

/// <summary>Card-specific definitions; legality and occurrence movement belong to Core.</summary>
public static class PositionAndRemovalEffects
{
    public const ushort StopDefense = 319;
    public const ushort BlockAttack = 1043;
    public const ushort DeSpell = 1009;

    // Stop Defense and Block Attack are card classes (Cards/Spells/PositionSpells.cs);
    // the legacy targeted-spell path no longer offers them.
    public static bool? DesiredDefense(ushort id) => null;
}
