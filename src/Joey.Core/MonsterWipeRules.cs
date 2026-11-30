namespace Joey.Core;

/// <summary>
/// Bounded non-targeting monster destruction for the C# sandbox.
/// The native callback families P037/P039/P092 are catalogued, but effect
/// immunity, chains and original resolution timing are not yet modeled.
/// </summary>
public enum MonsterWipeScope { OpponentOnly, BothPlayers }

public sealed record MonsterWipeTarget(int Player, int Zone, Card Card, bool FaceDown);

public sealed record MonsterWipeResult(ushort EffectResourceId, int Caster,
    int DestroyedPlayer0, int DestroyedPlayer1, int DestroyedFaceDown)
{
    public int TotalDestroyed => DestroyedPlayer0 + DestroyedPlayer1;
}

public static class MonsterWipeRules
{
    public const ushort DarkHole = 335;
    public const ushort Raigeki = 336;
    public const ushort EternalRest = 655;

    // Eternal Rest needs live equipment links; never admit it through the
    // legacy type-only resolver (Scope/Targets).
    // Dark Hole, Raigeki and the Type eliminations are card classes (Joey.Cards); the
    // scope table stays for other callers (Final Destiny, Mirror Force snapshots).
    public static bool SupportsQueued(ushort resourceId) => resourceId == EternalRest;

    // The A02 queue pilot (TryQueueRaigekiFromHand) still exercises the reserved wipe.
    internal static bool SupportsLegacyPilot(ushort resourceId) =>
        resourceId == EternalRest || Scope(resourceId) is not null;

    public static MonsterWipeScope? Scope(ushort resourceId) => resourceId switch
    {
        DarkHole => MonsterWipeScope.BothPlayers,
        Raigeki => MonsterWipeScope.OpponentOnly,
        _ => RequiredFaceUpType(resourceId) is null ? null : MonsterWipeScope.BothPlayers
    };

    // P092 candidate filter at 0057AAA0. The sandbox supplies the DAT type
    // because no dynamic type changes are modeled here.
    private static int? RequiredFaceUpType(ushort resourceId) => resourceId switch
    {
        652 => 15,  // Warrior Elimination
        659 => 7,   // Stain Storm
        661 => 10,  // Eradicating Aerosol
        662 => 6,   // Breath of Light
        663 => 8,   // Eternal Draught
        1036 => 18, // Last Day of Witch
        1037 => 3,  // Exile of the Wicked
        _ => null
    };

    /// <summary>Snapshot actual source occurrences; no target selection is implied.</summary>
    public static IReadOnlyList<MonsterWipeTarget> Targets(
        ushort resourceId, int caster, Card?[,] monsters, bool[,] faceDown)
    {
        var scope = Scope(resourceId);
        if (scope is null) return [];
        Predicate<Card>? filter = RequiredFaceUpType(resourceId) is int type
            ? card => card.ClassCode == type
            : null;
        return CollectTargets(scope.Value, caster, monsters, faceDown, filter);
    }

    internal static IReadOnlyList<MonsterWipeTarget> EquippedTargets(
        int caster, Card?[,] monsters, bool[,] faceDown, Func<int,int,Card,bool> hasLiveEquipment)
    {
        if (caster is < 0 or > 1) return [];
        var result = new List<MonsterWipeTarget>();
        for (int player = 0; player < 2; player++)
        for (int slot = 0; slot < 5; slot++)
            if (monsters[player, slot] is Card card && !faceDown[player, slot] &&
                hasLiveEquipment(player, slot, card))
                result.Add(new(player, slot, card, false));
        return result.AsReadOnly();
    }

    internal static IReadOnlyList<MonsterWipeTarget> LevelFourOpponentTargets(
        int owner, Card?[,] monsters, bool[,] faceDown) =>
        CollectTargets(MonsterWipeScope.OpponentOnly, owner, monsters, faceDown, card => card.Level == 4);

    /// <summary>
    /// Mirror Force snapshot: every face-up Attack Position monster on the
    /// attacking side. Position is checked at effect resolution, not when
    /// selecting the attack target, because Mirror Force is non-targeting.
    /// </summary>
    public static IReadOnlyList<MonsterWipeTarget> AttackPositionTargets(
        int player, Card?[,] monsters, bool[,] faceDown, bool[,] defensePosition)
    {
        if (player is < 0 or > 1) return [];
        var result = new List<MonsterWipeTarget>(5);
        for (int zone = 0; zone < 5; zone++)
        {
            if (monsters[player, zone] is Card card &&
                !faceDown[player, zone] && !defensePosition[player, zone])
                result.Add(new(player, zone, card, false));
        }
        return result.AsReadOnly();
    }

    public static IReadOnlyList<MonsterWipeTarget> TargetsForScope(
        MonsterWipeScope scope, int caster, Card?[,] monsters, bool[,] faceDown) =>
        CollectTargets(scope, caster, monsters, faceDown, null);

    private static IReadOnlyList<MonsterWipeTarget> CollectTargets(
        MonsterWipeScope scope, int caster, Card?[,] monsters, bool[,] faceDown, Predicate<Card>? faceUpFilter)
    {
        if (caster is < 0 or > 1) return [];
        var result = new List<MonsterWipeTarget>(10);
        for (int p = 0; p < 2; p++)
        {
            if (scope == MonsterWipeScope.OpponentOnly && p == caster)
                continue;
            for (int zone = 0; zone < 5; zone++)
            {
                if (monsters[p, zone] is not Card card) continue;
                bool hidden = faceDown[p, zone];
                if (faceUpFilter is not null && (hidden || !faceUpFilter(card))) continue;
                result.Add(new(p, zone, card, hidden));
            }
        }
        return result.AsReadOnly();
    }
}
