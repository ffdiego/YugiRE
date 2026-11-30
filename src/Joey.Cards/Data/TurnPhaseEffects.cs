namespace Joey.Cards;

/// <summary>Card-specific turn-phase rules by DAT resource ID.
/// Core owns occurrence eligibility, traversal order, command admission and execution.
/// </summary>
public static class TurnPhaseEffects
{
    public const ushort DarkZebra = 1113;
    public const ushort WickedWormBeast = 22;
    public const ushort GoblinAttackForce = 1344;
    public const int GoblinPositionLockTurnOffset = 2;
}
