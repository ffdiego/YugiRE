using Joey.Cards;
namespace Joey.Core;

/// <summary>
/// After an attack is declared the native window asks "Your opponent has declared
/// battle. Activate the effect of a card?" (dlg 0xB6/0xB7 + 0x10D). Both players'
/// activatable Set cards are offered through the generic question; the attack then
/// resolves unless a card negated it.
/// </summary>
internal sealed record OfferAttackResponsesCommand(int Side, CardTarget Attacker, CardTarget? Defender,
    ActionOrigin? PresentAs) : DuelCommand(Side);

/// <summary>Resolve a declared attack after its response window. <see cref="PresentAs"/>
/// shows the attack here when its declaration was not shown (the defender could respond).</summary>
internal sealed record ContinueAttackCommand(int Side, CardTarget Attacker, CardTarget? Defender,
    ActionOrigin? PresentAs = null) : DuelCommand(Side);

/// <summary>The attack in the current window does not resolve; optionally the Battle Phase ends.</summary>
internal sealed record NegateAttackCommand(int Side, bool EndBattlePhase) : DuelCommand(Side);

/// <summary>The attack in the current window now aims at <see cref="NewTarget"/>.</summary>
internal sealed record RedirectAttackCommand(int Side, CardTarget NewTarget) : DuelCommand(Side);

/// <summary>The attack in the current window is now made by <see cref="NewAttacker"/> (it counts as having attacked).</summary>
internal sealed record ReplaceAttackerCommand(int Side, CardTarget NewAttacker) : DuelCommand(Side);

public sealed partial class Duel
{
    // Set by a NegateAttack step while an attack's response window is open.
    private bool attackNegated;

    // Set by a RedirectAttack step: the monster the declared attack now aims at.
    private CardTarget? attackRedirect;

    // Set by a ReplaceAttacker step: the monster that now makes the declared attack.
    private CardTarget? attackReplacement;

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
        (link.LinkOnly || link.Card.ClassCode == 22 && EquipmentRules.SupportsQueued(link.Card.Id)) &&
        ReferenceEquals(Spells[link.Owner, link.SourceZone], link.Card) &&
        !SpellFaceDown[link.Owner, link.SourceZone] &&
        TryCaptureCardTarget(link.Owner, DuelZone.SpellTrap, link.SourceZone, out _) &&
        ReferenceEquals(Monsters[link.TargetPlayer, link.TargetZone], link.TargetCard) &&
        TryCaptureCardTarget(link.TargetPlayer, DuelZone.Monster, link.TargetZone, out _);

    // The defender's Set Traps offered at an attack: attack-response classes and
    // plain Normal Traps whose own condition holds (or, for one that also answers attacks, this attack's).
    private IEnumerable<CardTarget> DefenderAttackOffers(int attacker, AttackView? attack = null)
    {
        int side = 1 - attacker;
        if (TrapsCannotBeActivated(side)) yield break;
        for (int slot = 0; slot < 5; slot++)
            if (Spells[side, slot] is { ClassCode: 21 } card && SpellFaceDown[side, slot] && spellSetTurn[side, slot] < Turn &&
                CardRegistry.For(card.Id) switch
                {
                    AttackResponseTrap response => attack is null ||
                        response.RespondsToAttack(ActivationContext(card, side), attack),
                    EventResponseTrap => false,
                    // A Trap usable at any time that also answers attacks (Kunai with Chain): offered when either holds.
                    TrapCard and IAttackResponse both => ((TrapCard)both).CanActivate(ActivationContext(card, side)) ||
                        attack is not null && both.RespondsToAttack(ActivationContext(card, side), attack),
                    TrapCard plain => plain.CanActivate(ActivationContext(card, side)),
                    _ => false,
                } &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var target))
                yield return target;
        // A face-up Continuous Trap that answers each attack again (Jam Defender); only with the attack known.
        if (attack is null) yield break;
        for (int slot = 0; slot < 5; slot++)
            if (ActivatesAgain(side, slot) && Spells[side, slot] is { } faceUpTrap &&
                CardRegistry.For(faceUpTrap.Id) is AttackResponseTrap again && !CardEffectsNegated(faceUpTrap, side) &&
                again.RespondsToAttack(ActivationContext(faceUpTrap, side), attack) &&
                TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var faceUpTarget))
                yield return faceUpTarget;
        // Face-up monsters whose effect answers this attack (Kazejin).
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[side, slot] is { } monster && !MonsterFaceDown[side, slot] &&
                CardRegistry.For(monster.Id) is AttackedMonsterEffect effect &&
                !(effect.OnceWhileOnField && Modifier<MonsterEffectUsedModifier>(monster) is not null) &&
                TryCaptureCardTarget(side, DuelZone.Monster, slot, out var faceUp) &&
                effect.RespondsToAttack(ActivationContext(monster, side, faceUp), attack))
                yield return faceUp;
    }

    /// <summary>The defender could respond, so the attack is shown when it resolves.</summary>
    private bool HasDefenderAttackOffers(int attacker, AttackView? attack = null) => DefenderAttackOffers(attacker, attack).Any();

    private bool HasAttackOffers(int attacker, AttackView? attack = null) =>
        HasAttackerTrapOffers(attacker) || HasDefenderAttackOffers(attacker, attack);

    private DuelAttackDeclaration? DescribeQueuedAttack(CardTarget attacker, CardTarget? defender)
    {
        if (defender is { } target)
            return TryPlanTargetedAttack(attacker, target, out var a, out var b, out _, declared: true)
                ? new(attacker.Side, a.Slot, a.Card, b.Slot, b.Card) : null;
        return TryPlanQueuedDirectAttack(attacker, out int slot, out var card, out _, out _, declared: true)
            ? new(attacker.Side, slot, card, -1, null) : null;
    }

    /// <summary>Open the window right after a declaration, when anybody has a card to offer.</summary>
    private bool TryOpenAttackWindow(int side, CardTarget attacker, CardTarget? defender, IActionCommandSink followups)
    {
        var attack = DescribeQueuedAttack(attacker, defender) is { } declared ? DescribeAttack(declared) : null;
        if (!HasAttackOffers(side, attack) && AttackTriggers(side, attacker).Count == 0) return false;
        ActionOrigin? presentAs = HasDefenderAttackOffers(side, attack)
            ? primitiveActionQueue?.Active?.Origin ?? ActionOrigin.Effect : null;
        followups.Enqueue(new OfferAttackResponsesCommand(side, attacker, defender, presentAs));
        return true;
    }

    private CommandResult OfferAttackResponses(OfferAttackResponsesCommand command, IActionCommandSink followups)
    {
        attackNegated = false;
        attackRedirect = null;
        attackReplacement = null;
        CardTarget? Defender() => attackRedirect ?? command.Defender;
        CardTarget Attacker() => attackReplacement ?? command.Attacker;
        // A negated attack, or one whose combatants are gone, closes the window.
        IEnumerable<CardTarget> Offers() => attackNegated || DescribeQueuedAttack(Attacker(), Defender()) is null
            ? [] : PlainTrapOffers(command.Side).Concat(DefenderAttackOffers(command.Side,
                DescribeQueuedAttack(Attacker(), Defender()) is { } now ? DescribeAttack(now) : null));
        // The attack as it stands when each card is activated, before it is paid:
        // a cost leaving the field must not change the values its effect reads.
        var atActivation = new Dictionary<Card, AttackView?>(ReferenceEqualityComparer.Instance);
        void Snapshot(Card card) => atActivation[card] =
            DescribeQueuedAttack(Attacker(), Defender()) is { } attack ? DescribeAttack(attack) : null;
        IEnumerable<EffectStep> Steps(Card card, CardTarget at)
        {
            var ctx = ActivationContext(card, at.Side, at);
            if (CardRegistry.For(card.Id) is not IAttackResponse response) return CardRegistry.For(card.Id).OnActivate(ctx);
            if (at.Zone == DuelZone.Monster) SetModifier(card, new MonsterEffectUsedModifier(Turn));
            return atActivation.GetValueOrDefault(card) is { } attack ? response.OnOpponentAttack(ctx, attack) : [];
        }
        ActionContinuationStep Resolve()
        {
            bool negated = attackNegated;
            attackNegated = false;
            var defender = Defender();
            var attacker = Attacker();
            attackRedirect = null;
            attackReplacement = null;
            return negated ? new([]) :
                new([new ContinueAttackCommand(command.Side, attacker, defender, command.PresentAs)]);
        }
        // Face-up cards that act on each attack (Fairy Box) trigger first; then the response window.
        followups.ScheduleContinuation(start => RunTriggers(AttackTriggers(command.Side, command.Attacker),
            () => AskEach(Offers, Steps, Resolve, [], new(ActivationPromptEvent.BattleDeclared, command.Side), Snapshot)));
        return new(CommandOutcome.Applied);
    }

    // Face-up cards whose OnDuelEvent acts on this attack declaration (DuelEventKind.AttackDeclared).
    private List<(Card Card, CardTarget At, DuelEventView Event)> AttackTriggers(int side, CardTarget attacker)
    {
        if (!TryResolveCardTarget(attacker, out int slot, out var card) || MonsterFaceDown[side, slot]) return [];
        var e = new DuelEventView(DuelEventKind.AttackDeclared, side) { Monster = Monster(side, slot, card), Card = CardEffects.Info(card) };
        return EventWatchers().Where(watcher =>
                CardRegistry.For(watcher.Card.Id).OnDuelEvent(ActivationContext(watcher.Card, watcher.At.Side, watcher.At), e).Any())
            .Select(watcher => (watcher.Card, watcher.At, e)).ToList();
    }

    private CommandResult RedirectAttack(RedirectAttackCommand command)
    {
        attackRedirect = command.NewTarget;
        return new(CommandOutcome.Applied);
    }

    private CommandResult ReplaceAttacker(ReplaceAttackerCommand command)
    {
        if (!TryResolveCardTarget(command.NewAttacker, out int slot, out var card) || command.NewAttacker.Side != ActivePlayer)
            return new(CommandOutcome.Skipped, "New attacker is no longer available.");
        RecordBattleAttack(command.NewAttacker.Side, slot, card);
        attackReplacement = command.NewAttacker;
        return new(CommandOutcome.Applied);
    }

    private CommandResult NegateAttack(NegateAttackCommand command, IActionCommandSink followups)
    {
        attackNegated = true;
        if (command.EndBattlePhase && !GameOver && Phase == DuelPhase.Battle)
            followups.Enqueue(new ChangeBattlePhaseCommand(ActivePlayer, Turn, EnterBattle: false));
        return new(CommandOutcome.Applied);
    }

    private sealed partial class PrimitiveActionExecutor
    {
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
            duel.EnqueueDirectBattleDamage(source, command.Attacker.Side, damage, queue);
            return new(CommandOutcome.Applied) { BattleCalculation = calculation };
        }
    }
}
