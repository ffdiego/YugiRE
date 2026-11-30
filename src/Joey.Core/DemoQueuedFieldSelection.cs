namespace Joey.Core;

public sealed partial class DemoDuel
{
    // Graveyard → field selection of a revival spell.
    public bool UsesQueuedFieldSelection(PendingCardSelection request) =>
        ReferenceEquals(PendingCardSelection, request) &&
        request.Destination == CardSelectionDestination.Field && IsRevivalSpellRequest(request);

    /// <summary>Capture a displayed occurrence, without staging game state.</summary>
    public bool TryCaptureQueuedFieldSelection(PendingCardSelection request, int sourceIndex,
        out CardTarget target)
    {
        target = default;
        if (!UsesQueuedFieldSelection(request) || primitiveActionQueue is not { IsBusy: false })
            return false;
        var option = request.EligibleCards.FirstOrDefault(c => c.SourceIndex == sourceIndex);
        if (option is null || !TryCaptureCardTarget(request.Owner, DuelZone.Graveyard, sourceIndex, out var captured) ||
            !TryResolveCardTarget(captured, out int index, out var card) ||
            index != sourceIndex || !ReferenceEquals(card, option.Card) ||
            !request.Accepts(card))
            return false;
        target = captured;
        return true;
    }

    /// <summary>Submit a complete choice using occurrence IDs; staging is
    /// private to the producer. No legacy batch mutation or fallback.</summary>
    public bool TrySubmitQueuedFieldSelection(PendingCardSelection request, IReadOnlyList<CardTarget> targets,
        bool faceDownDefense, out string message, ActionOrigin origin = ActionOrigin.Player,
        int? destinationZone = null, bool faceUpDefense = false)
    {
        message = "Choose eligible occurrences and a free monster zone.";
        if (!UsesQueuedFieldSelection(request) || primitiveActionQueue is not { IsBusy: false } ||
            targets is null || targets.Count < request.MinSelections || targets.Count > request.MaxSelections ||
            targets.Distinct().Count() != targets.Count ||
            (faceDownDefense && !request.MaySelectFaceDownDefense) ||
            (destinationZone is not null && (targets.Count != 1 || request.MaxSelections != 1)))
            return false;
        int slot = destinationZone ?? Enumerable.Range(0, 5)
            .FirstOrDefault(z => Monsters[request.Owner, z] is null, -1);

        return targets.Count == 1 && TryQueueGraveyardRevival(request, targets[0], slot,
            faceDownDefense, out message, origin, faceUpDefense);
    }
}
