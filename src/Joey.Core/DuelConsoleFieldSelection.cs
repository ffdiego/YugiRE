namespace Joey.Core;

// Only adapts text to the existing revival producer. The request
// owner, not the active turn, identifies the source and destination side.
public sealed partial class DuelConsoleSession
{
    private PendingCardSelection? PendingFieldSelection =>
        duel.PendingCardSelection is { Destination: CardSelectionDestination.Field } request
            ? request : null;

    private DuelConsoleResult ReadFieldChoices()
    {
        if (Queue.IsBusy || PendingFieldSelection is not { } request)
            return new(false, "No pending field selection available.");
        var candidates = duel.QueuedGraveyardRevivalCandidates(request).Select(c => $"{c.SourceIndex}: {c.Card.Id}");
        string slots = string.Join(",", Enumerable.Range(0, 5).Where(z => duel.Monsters[request.Owner,z] is null));
        string pose = request.MaySelectFaceDownDefense ? "attack|set" : request.SummonPosition.ToString();
        string syntax = "select-revive INDEX SLOT attack|set";
        return new(true, string.Join("\n", new[] {
            $"Side {request.Owner} {request.Source} → Field; min={request.MinSelections} max={request.MaxSelections}; pose={pose}; free slots={slots}.",
            syntax
        }.Concat(candidates)));
    }

    private DuelConsoleResult SelectRevival(string[] words)
    {
        if (PendingFieldSelection is not { Source: CardSelectionSource.Graveyard } request)
            return new(false, "No pending graveyard revival.");
        if (words.Length != 4 || !Index(words[1], out int index) ||
            !Slot(words[2], out int slot) || words[3] is not ("attack" or "set" or "defense") ||
            !duel.TryCaptureCardTarget(request.Owner, DuelZone.Graveyard, index, out var target))
            return new(false, "Expected select-revive INDEX SLOT attack|set|defense with a tracked graveyard occurrence.");
        bool accepted = duel.TryQueueGraveyardRevival(request, target, slot, words[3] == "set",
            out string message, ActionOrigin.Console, faceUpDefense: words[3] == "defense");
        return new(accepted, message, accepted);
    }
}
