using Joey.Core;
using Joey.LookAndFeel;

static partial class Game
{
    // A card-moving command lasts at least as long as the original's (NativeCommandPacing): the handler passes around
    // the travel that the App's travel alone does not take.
    static long? pacedSequence;
    static int pacedMinimum, pacedUpdates;
    static readonly PresentationTickClock pacedClock = new();

    static int NativeCommandMinimum(DuelCommand command, bool resolvedSpellDeparture) => command switch
    {
        TurnDrawCommand or DrawCommand => NativeCommandPacing.DrawUpdates,
        DiscardCommand or EndTurnDiscardCommand => NativeCommandPacing.DiscardUpdates,
        DestroyCommand => NativeCommandPacing.DestroyUpdates,
        SendToGraveyardCommand when resolvedSpellDeparture => NativeCommandPacing.ResolvedSpellToGraveyardUpdates,
        _ => 0,
    };

    static void BeginCommandPacing(QueuedDuelCommand command, bool resolvedSpellDeparture)
    {
        pacedSequence = command.Sequence;
        pacedMinimum = presentation.Style.PlayAnimations ? NativeCommandMinimum(command.Command, resolvedSpellDeparture) : 0;
        pacedUpdates = 0;
        pacedClock.Reset();
    }

    static void AdvanceCommandPacing(TimeSpan elapsed)
    {
        if (pacedSequence is not null && pacedUpdates < pacedMinimum)
            pacedUpdates += Math.Min(pacedMinimum - pacedUpdates, pacedClock.Advance(elapsed, presentation.Style));
    }

    static bool CommandPacingHolding(QueuedDuelCommand command, CommandResult result) =>
        pacedSequence == command.Sequence && result.Outcome == CommandOutcome.Applied && pacedUpdates < pacedMinimum;

    static void ResetCommandPacing()
    {
        pacedSequence = null;
        pacedMinimum = pacedUpdates = 0;
        pacedClock.Reset();
    }
}
