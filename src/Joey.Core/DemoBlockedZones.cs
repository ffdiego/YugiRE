namespace Joey.Core;

public sealed partial class DemoDuel
{
    /// <summary>Whether a face-up card keeps this Monster Card Zone from being used.</summary>
    internal bool ZoneBlocked(int side, int slot) => blockedZones.Any(zone => zone.Side == side && zone.Slot == slot && SourceStillFaceUp(zone.Source));

    internal bool ZoneFree(int side, int slot) => Monsters[side, slot] is null && !ZoneBlocked(side, slot);

    public IReadOnlyList<(int Side, int Slot)> BlockedMonsterZones => blockedZones
        .Where(zone => SourceStillFaceUp(zone.Source)).Select(zone => (zone.Side, zone.Slot)).Distinct().ToArray();

    private bool SourceStillFaceUp(Card source)
    {
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (ReferenceEquals(Spells[side, slot], source) && !SpellFaceDown[side, slot]) return true;
        return false;
    }

    /// <summary>Installs who picks the zones of a zone-choosing effect (a replay supplies the original's picks);
    /// it gets the chooser, the legal zones and the count, and returns null to leave the choice to the duel.</summary>
    public void UseZoneChooser(Func<int, IReadOnlyList<(int Side, int Slot)>, int, IReadOnlyList<(int Side, int Slot)>?>? chooser) => zoneChooser = chooser;

    private IReadOnlyList<(int Side, int Slot)> ChooseZones(Joey.Cards.ChooseMonsterZones choose)
    {
        var legal = new List<(int Side, int Slot)>();
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (ZoneFree(side, slot)) legal.Add((side, slot));
        var picked = zoneChooser?.Invoke(choose.Chooser, legal, choose.Count);
        if (picked is not null && picked.Count == choose.Count && picked.Distinct().Count() == picked.Count && picked.All(legal.Contains))
            return picked;
        return legal.OrderByDescending(zone => choose.CpuPreference(zone.Side, zone.Slot)).Take(choose.Count).ToArray();
    }

    private CommandResult BlockZones(BlockZonesCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out _, out var source))
            return new(CommandOutcome.Skipped, "The source card left the field.");
        foreach (var (side, slot) in command.Zones) blockedZones.Add((source, side, slot));
        return new(CommandOutcome.Applied);
    }
}
