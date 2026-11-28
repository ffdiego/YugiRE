namespace Joey.Core;

public sealed partial class DemoDuel
{
    // Names why a declaration falls outside the queued battle denylist (A06).
    // Diagnostic only; mirrors TryPlanTargetedAttack/IsConsistentBattleField.
    internal string? UnsupportedBattleBlocker(int side, int source, int? target)
    {
        static string Name(Card card) => $"{card.Name} ({card.Id})";
        if (target is int t && Monsters[1 - side, t] is Card defender && MonsterFaceDown[1 - side, t])
        {
            if (!DefensePosition[1 - side, t]) return $"face-down attack-position {Name(defender)}";
            if (HasFlipWithoutBattleRoute(defender)) return $"face-down {Name(defender)}: FLIP has no battle route yet";
        }
        if (equipment.FirstOrDefault(e => !IsTrackedBattleEquipment(e)) is { } link) return $"untracked equipment {Name(link.Card)}";
        return IsConsistentBattleField() ? null : "untracked card occurrence on the field";
    }
}
