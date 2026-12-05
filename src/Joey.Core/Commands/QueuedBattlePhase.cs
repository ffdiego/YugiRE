using Joey.Cards;

namespace Joey.Core;

public sealed partial class Duel
{
    private const ushort GoblinAttackForce = Joey.Cards.TurnPhaseEffects.GoblinAttackForce;

    public bool TryQueueBattlePhaseChange(bool enterBattle, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = enterBattle ? "Battle Phase is unavailable." : "Battle Phase must be active and all decisions resolved.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked || !AllowsBattlePhaseChange(enterBattle))
            return false;

        DuelCommand change = new ChangeBattlePhaseCommand(ActivePlayer, Turn, enterBattle);
        queue.Enqueue(enterBattle ? change : WithPhaseTrapOffers(change), origin);
        message = "Battle Phase change admitted.";
        return true;
    }

    private CommandResult ExecuteQueuedBattlePhaseChange(ChangeBattlePhaseCommand command, IActionCommandSink followups)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || !AllowsBattlePhaseChange(command.EnterBattle))
            return new(CommandOutcome.Rejected, "Battle Phase change no longer legal for this side and turn.");

        if (!command.EnterBattle)
        {
            // Marked monsters go first, one at a time; then the phase change is tried again.
            if (NextBattlePhaseEndDestruction() is { } doomed && TryResolveCardTarget(doomed, out _, out var card))
            {
                RemoveModifiers(modifier => modifier is BattlePhaseEndDestructionModifier, card);
                followups.Enqueue(new DestroyCommand(command.Side, doomed));
                followups.ScheduleContinuation(_ => new([command]));
                return new(CommandOutcome.Applied, "Destroyed at the end of the Battle Phase.");
            }
            if (NextBattleVictimClaim() is { } claim)
            {
                battleVictims.Remove(claim.Entry);
                var steps = ((MonsterCard)CardRegistry.For(claim.Entry.Destroyer.Id)).OnBattleVictimAtBattlePhaseEnd(
                    ActivationContext(claim.Entry.Destroyer, claim.At.Side, claim.At), claim.Victim);
                followups.ScheduleContinuation(_ => RunSteps(claim.Entry.Destroyer, steps.GetEnumerator(), () => new([command])));
                return new(CommandOutcome.Applied, "Battle victim effect at the end of the Battle Phase.");
            }
            var defenses = QueuedBattleEndDefenses(command.Side).ToArray();
            if (defenses.Length > 0)
            {
                if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                    return new(CommandOutcome.Rejected, "Battle Phase effects need isolated resolution.");
                queue.EnqueueBatch([.. defenses, new FinishBattlePhaseCommand(command.Side, command.ExpectedTurn)]);
                return new(CommandOutcome.Applied);
            }
        }
        ApplyBattlePhaseChange(command.EnterBattle);
        return new(CommandOutcome.Applied, command.EnterBattle ? "Battle Phase." : "Main Phase 2.");
    }

    private CardTarget? NextBattlePhaseEndDestruction()
    {
        for (int side = 0; side < 2; side++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is Card card && Modifier<BattlePhaseEndDestructionModifier>(card)?.Turn == Turn &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target))
                return target;
        return null;
    }

    // Monsters destroyed in battle this turn by a card that acts on them when the Battle Phase ends.
    private readonly List<(Card Destroyer, Card Victim, int Turn)> battleVictims = [];

    // The next claim whose destroyer is still face-up on the field and whose victim is in its owner's Graveyard;
    // claims that no longer apply are dropped.
    private ((Card Destroyer, Card Victim, int Turn) Entry, CardTarget At, ZoneCard Victim)? NextBattleVictimClaim()
    {
        battleVictims.RemoveAll(entry => entry.Turn != Turn);
        foreach (var entry in battleVictims.ToList())
        {
            int side = -1, slot = -1;
            for (int s = 0; s < 2 && side < 0; s++)
                for (int z = 0; z < 5; z++)
                    if (ReferenceEquals(Monsters[s, z], entry.Destroyer) && !MonsterFaceDown[s, z]) { side = s; slot = z; break; }
            int owner = graves[0].Contains(entry.Victim) ? 0 : graves[1].Contains(entry.Victim) ? 1 : -1;
            if (side < 0 || owner < 0 || !TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
            {
                battleVictims.Remove(entry);
                continue;
            }
            int index = graves[owner].FindIndex(card => ReferenceEquals(card, entry.Victim));
            return (entry, at, new ZoneCard(owner, CardZone.Graveyard, index, CardEffects.Info(entry.Victim)));
        }
        return null;
    }

    private bool HasBattlePhaseEndWork(int side) =>
        NextBattlePhaseEndDestruction() is not null || NextBattleVictimClaim() is not null || QueuedBattleEndDefenses(side).Any();

    private IEnumerable<GoblinAttackForceDefenseCommand> QueuedBattleEndDefenses(int side)
    {
        for (int slot = 0; slot < 5; slot++)
            if (IsGoblinForcedDefenseSource(side, slot) &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target))
                yield return new(side, Turn, target);
    }

    private bool IsGoblinForcedDefenseSource(int side, int slot) =>
        Monsters[side, slot] is { IsMonster: true, Id: GoblinAttackForce } &&
        !MonsterFaceDown[side, slot] && HasDeclaredAttack(side, slot);

    private bool IsManualPositionLocked(int side, int slot, Card card) =>
        changedPosition[side, slot] || IsPositionLocked(card) || PositionsLocked(side) || PositionHeldByCards(side, slot);

    private CommandResult ExecuteGoblinAttackForceDefense(GoblinAttackForceDefenseCommand command)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || Phase != DuelPhase.Battle ||
            !TryResolveCardTarget(command.Source, out int slot, out var card) || !IsGoblinForcedDefenseSource(command.Side, slot))
            return new(CommandOutcome.Skipped, "Goblin Attack Force is no longer eligible.");

        SetModifier(card, new PositionLockModifier(Turn + Joey.Cards.TurnPhaseEffects.GoblinPositionLockTurnOffset));
        if (!DefensePosition[command.Side, slot])
            CommitManualPosition(command.Side, slot);
        else
            changedPosition[command.Side, slot] = true;
        return new(CommandOutcome.Applied);
    }

    private CommandResult FinishQueuedBattlePhase(FinishBattlePhaseCommand command)
    {
        if (command.Side != ActivePlayer || command.ExpectedTurn != Turn || !AllowsBattlePhaseChange(enterBattle: false))
            return new(CommandOutcome.Rejected, "Battle Phase can no longer finish.");

        ApplyBattlePhaseChange(enterBattle: false);
        return new(CommandOutcome.Applied, "Main Phase 2.");
    }
}
