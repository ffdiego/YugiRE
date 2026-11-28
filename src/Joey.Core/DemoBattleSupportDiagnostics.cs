namespace Joey.Core;

public sealed partial class DemoDuel
{
    // Names the first field element outside the queued battle pilot, mirroring
    // SupportsQueuedDirectAttack/TryPlanTargetedAttack. Diagnostic only.
    internal string? UnsupportedBattleBlocker(int side, int source, int? target)
    {
        static string Name(Card card) => $"{card.Name} ({card.Id})";
        if (Monsters[side, source] is not Card attacker) return null;
        if (target is null && BattleDamageEffectRules.AfterBattleDamage(attacker.Id, side, 1 - side, 1, false) is not null &&
            !BattleDamageEffectRules.SupportsQueued(attacker.Id)) return $"attacker {Name(attacker)}";
        if (target is int t && Monsters[1 - side, t] is Card defender)
        {
            if (!IsOrdinaryBattlePilot(attacker) && !IsBattleNeutralFaceUp(attacker)) return $"attacker {Name(attacker)}";
            bool hiddenDefense = MonsterFaceDown[1 - side, t] && DefensePosition[1 - side, t];
            if (MonsterFaceDown[1 - side, t] && !DefensePosition[1 - side, t]) return $"face-down attack-position {Name(defender)}";
            if (!IsOrdinaryBattlePilot(defender) && !(!MonsterFaceDown[1 - side, t] && IsBattleNeutralFaceUp(defender)) &&
                !(hiddenDefense && IsBattleFlipPilot(defender)))
                return $"defender {Name(defender)}";
        }
        if (equipment.FirstOrDefault(e => !IsTrackedBattleEquipment(e)) is { } link) return $"equipment {Name(link.Card)}";
        for (int p = 0; p < 2; p++)
        {
            if (!IsSupportedQueuedBattleFieldSpell(p) && FieldSpells[p] is Card field) return $"P{p + 1} field {Name(field)}";
            for (int z = 0; z < 5; z++)
            {
                if (!IsSupportedQueuedBattleBackRow(p, z) && Spells[p, z] is Card spell)
                    return $"P{p + 1} S/T {z} {Name(spell)}{(SpellFaceDown[p, z] ? "" : " face-up")}";
                bool combatant = p == side ? z == source : target is int d && z == d;
                if (!combatant && Monsters[p, z] is Card other && !IsSupportedBattleBystanderAt(p, z, other))
                    return $"P{p + 1} monster {z} {Name(other)}";
            }
        }
        return null;
    }
}
