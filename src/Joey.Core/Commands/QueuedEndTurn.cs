namespace Joey.Core;

public sealed partial class DemoDuel
{
    private const ushort WickedWormBeast = Joey.Cards.TurnPhaseEffects.WickedWormBeast;
    private bool queuedEndTurn;
    private bool admittingQueuedEndDiscard;
    /// <summary>The End Phase effects of face-up cards run before the hand-size discard (perdi-por-cartas 839-841: 079 then 08E).</summary>
    private bool endPhaseEffectsRunning;
    private readonly Queue<CardTarget> queuedEndReturns = new();
    private CardTarget? queuedEndReturn;

    public bool HasQueuedEndDiscard => queuedEndTurn && PendingEndDiscards != 0;

    public bool TryQueueEndTurn(out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Turn end requires an idle duel.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked ||
            Phase == DemoPhase.End && (!queuedEndTurn || PendingEndDiscards != 0))
            return false;

        DuelCommand command = queuedEndTurn
            ? PlanQueuedEndResolution(ActivePlayer, Turn)
            : WithPhaseTrapOffers(new EndTurnCommand(ActivePlayer, Turn));
        queue.Enqueue(command, origin);
        message = queuedEndTurn ? "Turn advance admitted." : "End Phase admitted.";
        return true;
    }

    public bool TryQueueEndTurnDiscard(int index, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a tracked card for the pending end-turn discard.";
        if (primitiveActionQueue is not { IsBusy: false } queue || !CanAdmitQueuedEndDiscard() ||
            !TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out var target))
            return false;

        admittingQueuedEndDiscard = true;
        try { queue.Enqueue(new EndTurnDiscardCommand(ActivePlayer, Turn, target), origin); }
        finally { admittingQueuedEndDiscard = false; }
        message = "End-turn discard admitted.";
        return true;
    }

    private bool CanAdmitQueuedEndDiscard() => !LegacyActionsBlocked && HasQueuedEndDiscard;

    private bool CanExecuteQueuedEndDiscard(EndTurnDiscardCommand command) =>
        CanAdmitQueuedEndDiscard() && command.Side == ActivePlayer && command.ExpectedTurn == Turn;

    private DuelCommand PlanQueuedEndResolution(int endingPlayer, int turn)
    {
        if (PlanControlReturn(endingPlayer, turn) is { } control) return control;
        if (PlanEndPhaseDestruction(endingPlayer, turn) is { } doomed) return doomed;
        if (PlanEndPhaseToken(endingPlayer, turn) is { } token) return token;
        int owner = 1 - endingPlayer;
        if (FindEndPhaseMessage(endingPlayer) is { } next &&
            TryCaptureCardTarget(owner, next.Source, next.Index, out var target))
            return new PlaceEndPhaseMessageCommand(owner, turn, target, next.Slot);
        return new AdvanceTurnCommand(endingPlayer, turn);
    }

    private CommandResult ExecuteQueuedEndMessage(PlaceEndPhaseMessageCommand command, IActionCommandSink followups)
    {
        if (!queuedEndTurn || Phase != DemoPhase.End || PendingEndDiscards != 0 ||
            command.Side == ActivePlayer || command.ExpectedTurn != Turn)
            return new(CommandOutcome.Rejected, "End Phase placement is no longer legal.");

        bool placed = false;
        if (FindEndPhaseMessage(ActivePlayer) is { } next && next.Slot == command.Slot &&
            TryCaptureCardTarget(command.Side, next.Source, next.Index, out var target) && target == command.Source)
        {
            PlaceEndPhaseMessage(command.Side, next.Source, next.Index, next.Slot);
            placed = true;
        }

        if (GameOver) queuedEndTurn = false;
        else followups.Enqueue(new AdvanceTurnCommand(ActivePlayer, Turn));
        return placed ? new(CommandOutcome.Applied) :
            new(CommandOutcome.Skipped, "End Phase placement source or slot changed.");
    }

    private CommandResult ExecuteQueuedEndTurn(EndTurnCommand command, IActionCommandSink followups)
    {
        if (primitiveActionQueue is not { PendingCount: 0 } || command.Side != ActivePlayer ||
            command.ExpectedTurn != Turn || Phase == DemoPhase.End)
            return new(CommandOutcome.Rejected, "End Phase is no longer legal for this side and turn.");

        if (Phase == DemoPhase.Battle && HasBattlePhaseEndWork(command.Side))
        {
            followups.Enqueue(new ChangeBattlePhaseCommand(command.Side, command.ExpectedTurn, EnterBattle: false));
            followups.ScheduleContinuation(_ => new([command]));
            return new(CommandOutcome.Applied, "Finish Battle Phase before the End Phase.");
        }

        queuedEndTurn = true;
        Phase = DemoPhase.End;
        for (int slot = 0; slot < 5; slot++)
            if (IsEndPhaseReturnMonster(command.Side, slot) &&
                TryCaptureCardTarget(command.Side, DuelZone.Monster, slot, out var target))
                queuedEndReturns.Enqueue(target);
        // Face-up cards with an End Phase effect (Garuda) act first, one at a time.
        if (PhaseEffectCards(command.Side, endPhase: true) is { Count: > 0 } endCards)
        {
            int side = command.Side, turn = command.ExpectedTurn;
            endPhaseEffectsRunning = true;
            followups.ScheduleContinuation(_ => RunStandbyEffects(new(endCards), endPhase: true,
                done: () => new([new ContinueEndPhaseCommand(side, turn)])));
        }
        else ContinueQueuedEndTurn(followups);
        return new(CommandOutcome.Applied, "End Phase.");
    }

    private CommandResult ContinueEndPhase(ContinueEndPhaseCommand command, IActionCommandSink followups)
    {
        endPhaseEffectsRunning = false;
        if (!queuedEndTurn || Phase != DemoPhase.End || command.Side != ActivePlayer || command.ExpectedTurn != Turn)
            return new(CommandOutcome.Skipped, "The End Phase is over.");
        ContinueQueuedEndTurn(followups);
        return new(CommandOutcome.Applied);
    }

    private bool IsEndPhaseReturnMonster(int side, int slot) =>
        Monsters[side, slot] is { IsMonster: true, Id: WickedWormBeast } && !MonsterFaceDown[side, slot];

    private void ContinueQueuedEndTurn(IActionCommandSink followups)
    {
        if (queuedEndReturns.TryDequeue(out var target))
        {
            queuedEndReturn = target;
            followups.Enqueue(new ReturnToHandCommand(target.Side, target));
        }
        else if (PendingEndDiscards == 0)
            followups.Enqueue(PlanQueuedEndResolution(ActivePlayer, Turn));
    }

    private CommandResult FinishQueuedEndReturn(FinishEndPhaseReturnCommand command, IActionCommandSink followups)
    {
        if (!queuedEndTurn || Phase != DemoPhase.End || command.Side != ActivePlayer ||
            command.ExpectedTurn != Turn || queuedEndReturn != command.Source)
            return new(CommandOutcome.Rejected, "No matching End Phase return.");

        queuedEndReturn = null;
        ContinueQueuedEndTurn(followups);
        return new(CommandOutcome.Applied);
    }

    private CommandResult ExecuteQueuedTurnAdvance(AdvanceTurnCommand command)
    {
        if (!queuedEndTurn || Phase != DemoPhase.End || PendingEndDiscards != 0 ||
            command.Side != ActivePlayer || command.ExpectedTurn != Turn)
            return new(CommandOutcome.Rejected, "Turn advance is no longer legal.");

        queuedEndTurn = false;
        ReturnBorrowedSpells();
        AdvanceTurn();
        return new(CommandOutcome.Applied, "Turn changed.");
    }
}
