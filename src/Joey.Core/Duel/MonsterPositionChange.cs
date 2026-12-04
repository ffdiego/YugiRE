namespace Joey.Core;

/// <summary>
/// Manual position transition. Preserves previous face/defense flags so rules
/// do not confuse Flip Summon, battle revelation and ordinary repositioning.
/// </summary>
public sealed record DemoMonsterPositionChange(
    int Player, int Zone, Card Card,
    bool WasFaceDown, bool WasInDefense, bool IsFaceDown, bool IsInDefense)
{
    public bool FlipSummoned => WasFaceDown && !IsFaceDown;
    public bool FaceUpAttackToDefense => !WasFaceDown && !WasInDefense &&
        !IsFaceDown && IsInDefense;
    public bool FaceUpDefenseToAttack => !WasFaceDown && WasInDefense &&
        !IsFaceDown && !IsInDefense;
}
