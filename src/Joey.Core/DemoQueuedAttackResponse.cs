using Joey.Cards;
namespace Joey.Core;

public sealed partial class DemoDuel
{
    private sealed record AttackResponseReservation(DemoAttackResponse Request,
        CardTarget Attacker, CardTarget? Defender, ActionOrigin DeclarationOrigin,
        IReadOnlyDictionary<int, CardTarget> Traps);

    private AttackResponseReservation? queuedAttackResponse;
    private bool admittingQueuedAttackResponse;

    public bool UsesQueuedAttackResponse(DemoAttackResponse response) =>
        ReferenceEquals(response, PendingAttackResponse) &&
        ReferenceEquals(response, queuedAttackResponse?.Request);

    private bool CanAdmitQueuedAttackResponse() =>
        !GameOver && Phase == DemoPhase.Battle && PendingAttackResponse is { } response &&
        UsesQueuedAttackResponse(response) && response.Attack.AttackingPlayer == ActivePlayer;

    // AttackValue/DefenseValue already include the active field contribution.
    // Queue consistency only, not a card allowlist: every field card is a
    // tracked occurrence and every equipment link is a tracked queued equip.
    private bool IsConsistentBattleField()
    {
        if (!equipment.All(IsTrackedBattleEquipment)) return false;
        for (int side = 0; side < 2; side++)
        {
            if (FieldSpells[side] is not null && !TryCaptureCardTarget(side, DuelZone.FieldSpell, 0, out _)) return false;
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is not null && !TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out _) ||
                    Monsters[side, slot] is not null && !TryCaptureCardTarget(side, DuelZone.Monster, slot, out _))
                    return false;
        }
        return true;
    }

    private bool IsTrackedBattleEquipment(Equipment link) =>
        link.Card.ClassCode == 22 && EquipmentRules.SupportsQueued(link.Card.Id) &&
        ReferenceEquals(Spells[link.Owner, link.SourceZone], link.Card) &&
        !SpellFaceDown[link.Owner, link.SourceZone] &&
        TryCaptureCardTarget(link.Owner, DuelZone.SpellTrap, link.SourceZone, out _) &&
        ReferenceEquals(Monsters[link.TargetPlayer, link.TargetZone], link.TargetCard) &&
        TryCaptureCardTarget(link.TargetPlayer, DuelZone.Monster, link.TargetZone, out _);

    // Native attack Traps, attack-response classes, and plain Normal Trap classes
    // whose own condition holds (response classes seal CanActivate to false).
    private bool IsQueuedAttackResponseTrap(int side, int slot) =>
        Spells[side, slot] is { ClassCode: 21 } trap &&
        (AttackTrapRules.Supports(trap.Id) || CardRegistry.For(trap.Id) is AttackResponseTrap ||
         CardRegistry.For(trap.Id) is TrapCard plain && plain.CanActivate(ActivationContext(trap, side))) &&
        SpellFaceDown[side, slot] && spellSetTurn[side, slot] < Turn;

    private bool HasQueuedAttackResponseTrap(int attacker) =>
        Enumerable.Range(0, 5).Any(slot => IsQueuedAttackResponseTrap(1 - attacker, slot));

    private CommandResult OpenAttackResponse(OpenAttackResponseCommand command)
    {
        var declaration = DescribeQueuedAttack(command.Attacker, command.Defender);
        if (queuedAttackResponse is not null || PendingAttackResponse is not null || declaration is null)
            return new(CommandOutcome.Rejected, "Attack response is no longer available.");

        var options = new List<DemoAttackTrapOption>();
        var traps = new Dictionary<int, CardTarget>();
        int responder = 1 - command.Side;
        for (int zone = 0; zone < 5; zone++)
        {
            if (!IsQueuedAttackResponseTrap(responder, zone) ||
                !TryCaptureCardTarget(responder, DuelZone.SpellTrap, zone, out var trap)) continue;
            traps.Add(zone, trap);
            options.Add(new(responder, zone, Spells[responder, zone]!));
        }
        if (options.Count == 0) return new(CommandOutcome.Skipped, "No tracked response remains.");

        var request = new DemoAttackResponse(declaration, options.AsReadOnly());
        queuedAttackResponse = new(request, command.Attacker, command.Defender, command.DeclarationOrigin, traps);
        PendingAttackResponse = request;
        return new(CommandOutcome.Applied);
    }

    private DemoAttackDeclaration? DescribeQueuedAttack(CardTarget attacker, CardTarget? defender)
    {
        if (defender is { } target)
            return TryPlanTargetedAttack(attacker, target, out var a, out var b, out _, declared: true)
                ? new(attacker.Side, a.Slot, a.Card, b.Slot, b.Card) : null;
        return TryPlanQueuedDirectAttack(attacker, out int slot, out var card, out _, out _, declared: true)
            ? new(attacker.Side, slot, card, -1, null) : null;
    }

    public bool TryQueueAttackResponse(DemoAttackResponse response, DemoAttackTrapOption? option,
        out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose an eligible Set Trap or pass the current queued attack response.";
        if (primitiveActionQueue is not { IsBusy: false } queue || !CanAdmitQueuedAttackResponse() ||
            queuedAttackResponse is not { } pending || !UsesQueuedAttackResponse(response)) return false;

        int responder = 1 - pending.Attacker.Side;
        CardTarget? source = null;
        if (option is not null)
        {
            if (option.Owner != responder || !response.EligibleTraps.Contains(option) ||
                !TryCaptureCardTarget(responder, DuelZone.SpellTrap, option.Zone, out var current) ||
                !pending.Traps.TryGetValue(option.Zone, out var original) || original != current ||
                !IsQueuedAttackResponseTrap(responder, option.Zone))
                return false;
            source = current;
        }

        admittingQueuedAttackResponse = true;
        try { queue.Enqueue(new ResolveAttackResponseCommand(responder, response, source), origin); }
        finally { admittingQueuedAttackResponse = false; }
        message = source is null ? "Attack response pass admitted." : "Attack Trap activation admitted.";
        return true;
    }

    private sealed partial class PrimitiveActionExecutor
    {
        // Response is set for a card-class trap: the attack continues after its steps.
        private sealed record AttackTrapPayment(CardTarget Source, ushort ResourceId, int Attacker, int Damage,
            AttackView? Response = null, CardTarget? AttackerTarget = null, CardTarget? DefenderTarget = null);

        private AttackTrapPayment? attackTrapPayment;
        private bool attackTrapSpent;

        private CommandResult ResolveAttackResponse(ResolveAttackResponseCommand command,
            IActionCommandSink followups)
        {
            if (!duel.CanAdmitQueuedAttackResponse() || !duel.UsesQueuedAttackResponse(command.Request) ||
                duel.queuedAttackResponse is not { } pending || command.Side != 1 - pending.Attacker.Side ||
                attackTrapPayment is not null || wipe is not null || finishScheduled || followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Attack response changed before execution.");

            BattleReservation? attacker = null;
            BattleReservation? defender = null;
            int damage = 0;
            NativeAiStats directStats = default;
            BattleCalculationObservation? calculation = null;
            bool attackValid = pending.Defender is { } target
                ? duel.TryPlanTargetedAttack(pending.Attacker, target, out attacker, out defender, out _, declared: true) &&
                    attacker.Slot == pending.Request.Attack.AttackerZone && defender.Slot == pending.Request.Attack.TargetZone
                : duel.TryPlanQueuedDirectAttack(pending.Attacker, out int sourceSlot, out _, out damage, out _, out directStats, declared: true) &&
                    sourceSlot == pending.Request.Attack.AttackerZone;
            if (attackValid && attacker is not null)
                damage = Math.Clamp(duel.AttackValue(attacker.Target.Side, attacker.Slot), 0, ushort.MaxValue);
            if (command.Source is { } source)
            {
                if (!attackValid || !duel.TryResolveCardTarget(source, out int slot, out var trap) ||
                    !pending.Traps.TryGetValue(slot, out var original) || original != source ||
                    !duel.IsQueuedAttackResponseTrap(command.Side, slot))
                    return new(CommandOutcome.Rejected, "Attack Trap or attacker occurrence is no longer eligible.");
                if (trap.Id == AttackTrapRules.MirrorForce)
                {
                    var attack = pending.Request.Attack;
                    var targets = MonsterWipeRules.AttackPositionTargets(attack.AttackingPlayer,
                        duel.Monsters, duel.MonsterFaceDown, duel.DefensePosition);
                    if (targets.Count == 0 || !TryReserveMonsterWipe(source, trap.Id, targets, queue, attack: attack))
                        return new(CommandOutcome.Rejected, "Mirror Force targets or links are no longer tracked.");
                }
                else if (CardRegistry.For(trap.Id) is TrapCard)
                {
                    attackTrapPayment = new(source, trap.Id, pending.Attacker.Side, 0,
                        duel.DescribeAttack(pending.Request.Attack), pending.Attacker, pending.Defender);
                    attackTrapSpent = false;
                    queue.EnqueueBatch([new SendToGraveyardCommand(command.Side, source),
                        new ResolveSpentAttackTrapCommand(command.Side, source)]);
                }
                else
                {
                    attackTrapPayment = new(source, trap.Id, pending.Attacker.Side,
                        trap.Id == AttackTrapRules.MagicCylinder ? damage : 0);
                    attackTrapSpent = false;
                    queue.EnqueueBatch([new SendToGraveyardCommand(command.Side, source),
                        new ResolveSpentAttackTrapCommand(command.Side, source)]);
                }
            }
            else if (attackValid)
            {
                if (attacker is not null && defender is not null)
                    calculation = duel.EnqueueTargetedBattleResolution(attacker, defender, queue);
                else
                {
                    var sourceCard = pending.Request.Attack.Attacker;
                    int sourceZone = pending.Request.Attack.AttackerZone;
                    calculation = new(duel.CaptureBattleActor(pending.Attacker, sourceZone, sourceCard, directStats),
                        null, null, damage);
                    EnqueueDirectBattleDamage(sourceCard, pending.Attacker.Side, damage, queue);
                }
            }

            duel.queuedAttackResponse = null;
            duel.PendingAttackResponse = null;
            return attackValid ? new(CommandOutcome.Applied) { BattleCalculation = calculation } :
                new(CommandOutcome.Skipped, "Declared combatant is no longer available.");
        }

        // A card-class response does not negate: its steps run, then the attack continues.
        private CommandResult ResolveSpentResponseTrap(ResolveSpentAttackTrapCommand command, AttackTrapPayment payment,
            AttackView attack, IActionCommandSink followups)
        {
            bool spent = attackTrapSpent;
            attackTrapSpent = false;
            if (followups is not IActionBatchSink queue)
                return new(CommandOutcome.Rejected, "Attack response requires a batch.");
            ActionContinuationStep Continue() =>
                new([new ContinueAttackCommand(payment.Attacker, payment.AttackerTarget!.Value, payment.DefenderTarget)]);
            if (spent && !duel.GameOver &&
                duel.TryResolveCardTarget(command.Source with { Zone = DuelZone.Graveyard }, out _, out var card))
            {
                var ctx = duel.ActivationContext(card, command.Side);
                var steps = (CardRegistry.For(card.Id) is AttackResponseTrap response
                    ? response.OnOpponentAttack(ctx, attack) : CardRegistry.For(card.Id).OnActivate(ctx)).GetEnumerator();
                queue.ScheduleContinuation(effect => duel.RunSteps(card, steps, Continue));
            }
            else queue.ScheduleContinuation(effect => Continue());
            return new(CommandOutcome.Applied);
        }

        /// <summary>Resolve a declared attack after a response that did not negate it.</summary>
        private CommandResult ContinueAttack(ContinueAttackCommand command, IActionCommandSink followups)
        {
            if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Attack continuation requires an isolated action.");
            if (duel.GameOver) return new(CommandOutcome.Skipped, "Duel already ended.");
            if (command.Defender is { } target)
            {
                if (!duel.TryPlanTargetedAttack(command.Attacker, target, out var a, out var b, out _, declared: true))
                    return new(CommandOutcome.Skipped, "Declared combatant is no longer available.");
                return new(CommandOutcome.Applied) { BattleCalculation = duel.EnqueueTargetedBattleResolution(a, b, queue) };
            }
            if (!duel.TryPlanQueuedDirectAttack(command.Attacker, out int slot, out var source, out int damage,
                    out _, out var stats, declared: true))
                return new(CommandOutcome.Skipped, "Declared attacker is no longer available.");
            var calculation = new BattleCalculationObservation(duel.CaptureBattleActor(command.Attacker, slot, source, stats),
                null, null, damage);
            EnqueueDirectBattleDamage(source, command.Attacker.Side, damage, queue);
            return new(CommandOutcome.Applied) { BattleCalculation = calculation };
        }

        private CommandResult ResolveSpentAttackTrap(ResolveSpentAttackTrapCommand command, IActionCommandSink followups)
        {
            if (attackTrapPayment is not { } payment || payment.Source != command.Source)
                return new(CommandOutcome.Rejected, "No matching reserved attack Trap.");
            attackTrapPayment = null;
            if (payment.Response is { } attack)
                return ResolveSpentResponseTrap(command, payment, attack, followups);
            if (!attackTrapSpent) return new(CommandOutcome.Skipped, "Attack Trap was not spent.");
            attackTrapSpent = false;
            bool endsBattle = payment.ResourceId == AttackTrapRules.NegateAttack;
            if (endsBattle)
                followups.Enqueue(new ChangeBattlePhaseCommand(payment.Attacker, duel.Turn, EnterBattle: false));
            else if (payment.Damage > 0)
                followups.Enqueue(new DamageCommand(payment.Attacker, payment.Damage));
            duel.LastAttackTrap = new(payment.ResourceId, command.Side, payment.Attacker, 0,
                AttackContinued: false, ReflectedDamage: payment.Damage, BattlePhaseEnded: endsBattle);
            return new(CommandOutcome.Applied);
        }
    }
}
