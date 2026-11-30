namespace Joey.Core;

public sealed partial class DemoDuel
{
    /// <summary>A card effect's die landed (the renderer plays the native dice bank).</summary>
    public event Action<DiceRollPresentation>? DiceRolled;
}
