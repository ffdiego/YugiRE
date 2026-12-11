namespace Joey.Core;

public sealed partial class Duel
{
    // Shared aliases for the partial-class combat eligibility checks.
    private const ushort DarkZebra = Joey.Cards.TurnPhaseEffects.DarkZebra;


    public bool TryQueueTurnDraw(out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Turn draw requires an idle duel and an unused draw for the active player.";
        if (primitiveActionQueue is not { IsBusy: false } queue || !CanDraw)
            return false;

        queue.Enqueue(new TurnDrawCommand(ActivePlayer, Turn), origin);
        message = "Turn draw admitted.";
        return true;
    }

    private CommandResult ExecuteQueuedTurnDraw(TurnDrawCommand command, IActionCommandSink followups)
    {
        if (primitiveActionQueue is not { PendingCount: 0 } || command.Side != ActivePlayer ||
            command.ExpectedTurn != Turn || !AllowsTurnDraw)
            return new(CommandOutcome.Rejected, "Turn draw is no longer legal for this side and turn.");

        if (!TakeTurnDraw(out bool skipped))
            return new(CommandOutcome.Applied, "Empty deck: active player loses (demo policy).");
        if (!skipped) OfferDrawnCardEffect(command.Side, followups); // Parasite Paracide: its 072 follows the draw (jam replay 841-842)
        if (!skipped)
            RaiseEvent(new(Joey.Cards.DuelEventKind.CardsDrawn, command.Side) { Amount = 1, DuringDrawPhase = true });

        if (!GameOver && !ConsumeDueStandbyPhaseSkip())
        {
            // Native order (jam replay): 0x61, the draw's own triggers (0x88, 0x72, 0x42), then 0x51 and the Standby
            // effects (0x72 1441, 0x42). Offer the draw's events now so their triggers are scheduled before the Standby.
            OfferRaisedEvents(followups);
            int side = command.Side, turn = command.ExpectedTurn;
            standbyOpenTurn = turn;
            followups.ScheduleContinuation(_ => new(GameOver ? [] : [new BeginStandbyPhaseCommand(side, turn)]));
        }
        return new(CommandOutcome.Applied, skipped ? "Draw Phase skipped." : "");
    }

    private int standbyOpenTurn;

    private CommandResult BeginStandbyPhase(BeginStandbyPhaseCommand command, IActionCommandSink followups)
    {
        // Opened once, by this turn's draw: another admission cannot run the Standby effects twice.
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || standbyOpenTurn != Turn || GameOver)
            return new(CommandOutcome.Skipped, "The Standby Phase of this turn is over.");
        standbyOpenTurn = 0;
        if (FindDueStandbyRevival() >= 0)
            followups.Enqueue(new ResolveStandbyRevivalCommand(command.Side, command.ExpectedTurn));
        if (setAsideCards.Any(held => held.Owner == command.Side && held.DueTurn <= Turn))
            followups.Enqueue(new ReturnSetAsideCommand(command.Side, command.ExpectedTurn));
        if (heldMonsters.Any(held => held.Side == command.Side && held.DueTurn <= Turn))
            followups.Enqueue(new ReturnHeldMonsterCommand(command.Side, command.ExpectedTurn));
        if (Enumerable.Range(0, 5).Any(slot => Monsters[command.Side, slot]?.Id == DarkZebra))
            followups.ScheduleContinuation(_ => new(GameOver ? [] : PlanStandbyEffects(command.Side, command.ExpectedTurn)));
        if (StandbyCards(command.Side) is { Count: > 0 } standby)
            followups.ScheduleContinuation(_ => RunStandbyEffects(new(standby)));
        return new(CommandOutcome.Applied);
    }

    private int FindDueStandbyRevival() =>
        delayedRevivals.FindLastIndex(effect => effect.Owner == ActivePlayer && effect.DueTurn <= Turn);

    private DuelCommand[] PlanStandbyEffects(int side, int turn)
    {
        int slot = DarkZebraStandbySlot(side);
        if (slot >= 0 && TryCaptureCardTarget(side, DuelZone.Monster, slot, out var source))
            return [new StandbyDefenseCommand(side, turn, source)];
        return [];
    }

    private int DarkZebraStandbySlot(int side)
    {
        if (Enumerable.Range(0, 5).Count(slot => Monsters[side, slot] is not null) != 1)
            return -1;
        return Enumerable.Range(0, 5).FirstOrDefault(slot =>
            Monsters[side, slot] is { IsMonster: true, Id: DarkZebra } && !MonsterFaceDown[side, slot], -1);
    }

    private CommandResult ExecuteStandbyDefense(StandbyDefenseCommand command)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || Phase != DuelPhase.Main || !drawn ||
            !TryResolveCardTarget(command.Source, out int slot, out _) || slot != DarkZebraStandbySlot(command.Side))
            return new(CommandOutcome.Skipped, "The Standby monster or its field is no longer eligible.");

        if (!DefensePosition[command.Side, slot]) CommitManualPosition(command.Side, slot);
        else changedPosition[command.Side, slot] = true;
        return new(CommandOutcome.Applied);
    }

    private CommandResult ExecuteQueuedStandbyRevival(ResolveStandbyRevivalCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || Phase != DuelPhase.Main || !drawn)
            return new(CommandOutcome.Rejected, "Standby revival is no longer due for this turn.");

        int index = FindDueStandbyRevival();
        if (index < 0)
            return new(CommandOutcome.Skipped, "No delayed revival remains.");

        var revival = delayedRevivals[index];
        delayedRevivals.RemoveAt(index);
        int graveIndex = graves[command.Side].FindIndex(card => ReferenceEquals(card, revival.Source));
        int slot = Enumerable.Range(0, 5).FirstOrDefault(z => ZoneFree(command.Side, z), -1);
        if (slot >= 0 && graveIndex >= 0 && TryCaptureCardTarget(command.Side, DuelZone.Graveyard, graveIndex, out var target))
        {
            // Its activation shows on the Graveyard pile before it returns.
            followups.Enqueue(new ShowCardEffectCommand(command.Side, target));
            followups.Enqueue(new SpecialSummonCommand(command.Side, target, slot, FaceUpDefense: true));
        }
        if (FindDueStandbyRevival() >= 0)
            followups.Enqueue(new ResolveStandbyRevivalCommand(command.Side, command.ExpectedTurn));
        return new(CommandOutcome.Applied);
    }

    private CommandResult SetAsideFromHand(SetAsideFromHandCommand command)
    {
        if (!TryResolveCardTarget(command.Target, out int index, out var card))
            return new(CommandOutcome.Skipped, "Hand occurrence is no longer present.");
        hands[command.Side].RemoveAt(index);
        setAsideCards.Add((command.Side, card, command.DueTurn));
        return new(CommandOutcome.Applied);
    }

    private CommandResult ReturnSetAside(ReturnSetAsideCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn)
            return new(CommandOutcome.Rejected, "Set-aside return is no longer due for this turn.");
        int index = setAsideCards.FindIndex(held => held.Owner == command.Side && held.DueTurn <= Turn);
        if (index < 0) return new(CommandOutcome.Skipped, "No set-aside card is due.");
        var (_, card, _) = setAsideCards[index];
        setAsideCards.RemoveAt(index);
        hands[command.Side].Add(card);
        CheckExodia(command.Side);
        if (setAsideCards.Any(held => held.Owner == command.Side && held.DueTurn <= Turn))
            followups.Enqueue(new ReturnSetAsideCommand(command.Side, command.ExpectedTurn));
        return new(CommandOutcome.Applied);
    }
}
