namespace Joey.Core;

/// <summary>
/// Resource IDs kept for decks and test fixtures. The rules themselves are field rules declared by
/// the card classes (Joey.Cards FieldRuleCards) and derived in <see cref="DemoDuel.FieldRuleActive"/>.
/// </summary>
public static class FlipEffectSuppressionRules
{
    public const ushort RoyalCommand = 1530; // 0x5FA, Trap
    public const ushort RoyalDecree = 1033;  // 0x409, Trap
    public const ushort Jinzo = 751;         // 0x2EF, Monster
}
