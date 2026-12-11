namespace Joey.Core;

// Spell/Trap-to-Spell/Trap links (Mask of Dispel). Native: the primary 0058FF70 links with 005747E0(..., mode 2), and the
// link cleanups 00574D10/00576360/00577280 destroy a card of resource 0x589 linked to the card that leaves the field.
public sealed partial class Duel
{
    private readonly List<Card> orphanedSpellTrapLinks = [];

    internal CommandResult LinkSpellTrap(LinkSpellTrapCommand command)
    {
        if (!TryResolveCardTarget(command.Source, out int slot, out var source) || SpellFaceDown[command.Source.Side, slot] ||
            !TryResolveCardTarget(command.Target, out _, out var target))
            return new(CommandOutcome.Skipped, "A linked card left the field.");
        SetModifier(source, new SpellTrapLinkModifier(target));
        return new(CommandOutcome.Applied);
    }

    // A Spell/Trap is leaving the field: the face-up cards linked to it are destroyed after this command.
    private void NoteSpellTrapLeaving(Card leaving)
    {
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is Card holder && !ReferenceEquals(holder, leaving) && !SpellFaceDown[side, slot] &&
                    Modifier<SpellTrapLinkModifier>(holder) is { } link && ReferenceEquals(link.Target, leaving))
                    orphanedSpellTrapLinks.Add(holder);
    }

    private void DestroyOrphanedSpellTrapLinks(IActionCommandSink followups)
    {
        if (orphanedSpellTrapLinks.Count == 0) return;
        var holders = orphanedSpellTrapLinks.ToArray();
        orphanedSpellTrapLinks.Clear();
        var doomed = new List<DuelCommand>();
        foreach (var holder in holders)
            for (int side = 0; side < 2; side++)
                for (int slot = 0; slot < 5; slot++)
                    if (ReferenceEquals(Spells[side, slot], holder) && TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var at))
                        doomed.Add(new DestroyCommand(side, at));
        if (doomed.Count > 0) followups.ScheduleContinuation(_ => new([.. doomed]));
    }
}
