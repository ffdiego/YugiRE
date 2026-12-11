namespace Joey.Core;

public sealed partial class Duel
{
    /// <summary>Whether a face-up card keeps this Monster Card Zone from being used.</summary>
    internal bool ZoneBlocked(int side, int slot) => blockedZones.Any(zone => zone.Side == side && zone.Slot == slot && SourceStillFaceUp(zone.Source)) ||
        heldMonsters.Any(held => held.Side == side && held.Slot == slot);

    internal bool ZoneFree(int side, int slot) => Monsters[side, slot] is null && !ZoneBlocked(side, slot);

    public IReadOnlyList<(int Side, int Slot)> BlockedMonsterZones => blockedZones
        .Where(zone => SourceStillFaceUp(zone.Source)).Select(zone => (zone.Side, zone.Slot))
        .Concat(heldMonsters.Select(held => (held.Side, held.Slot))).Distinct().ToArray();

    private bool SourceStillFaceUp(Card source)
    {
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (ReferenceEquals(Spells[side, slot], source) && !SpellFaceDown[side, slot]) return true;
        return false;
    }

    private CommandResult RevealHandCard(RevealHandCardCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out int index, out var card))
            return new(CommandOutcome.Skipped, "The hand card is gone.");
        HandCardRevealed?.Invoke(command.Side, index, card);
        return new(CommandOutcome.Applied);
    }

    private CommandResult BlockZones(BlockZonesCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out _, out var source))
            return new(CommandOutcome.Skipped, "The source card left the field.");
        foreach (var (side, slot) in command.Zones) blockedZones.Add((source, side, slot));
        return new(CommandOutcome.Applied);
    }
}
