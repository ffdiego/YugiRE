using Joey.Core;
using Joey.LookAndFeel;
using Raylib_cs;

static partial class Game
{
    static ActionQueue? queuedDuel;
    static CardTarget? queuedPreviewSource;
    static SpellDeparture? queuedSpellDeparture;

    abstract record ActionVisualSnapshot;
    sealed record ActionPreview(DuelActionPresentation Action, Rectangle? Origin, ActionOrigin CommandOrigin,
        bool SourceFaceDown) : ActionVisualSnapshot;
    sealed record SpellDeparture(CardTarget Source, Card Card, CardTravelPose Pose) : ActionVisualSnapshot;

    sealed class AppActionPresentationGate : ICommandPresentationGate
    {
        private readonly ActiveCommandPresentation<ActionVisualSnapshot> active = new();
        private int startedTurn;

        // Draw has its own batch. A committed turn advance must release the
        // queue before the new turn can admit that batch; a continuation left
        // by the old turn's batch (an End Phase discard) still runs, or the
        // phase presentation, which waits for an idle queue, never starts.
        private bool WaitingForPhase => PhaseBusy && !queuedTurnDraw &&
            (startedTurn == duel.Turn || active.Sequence is null && queuedDuel?.PendingCount != 0);

        public bool CanAdvance => !visualReviewPaused && !MotionBusy && !WaitingForPhase;

        public void OnStarting(QueuedDuelCommand command)
        {
            startedTurn = duel.Turn;
            commandCardEffects.Begin(command.Sequence);
            // Native 0x51 (00404920): the Standby notice opens inside the draw batch and holds it like a phase command.
            if (command.Command is BeginStandbyPhaseCommand && LivePhasePresentation && displayedPhase == DuelPhaseDisplay.Draw)
                ShowPhase(DuelPhaseDisplay.Standby);
            if (command.Command is ShowChainLinksCommand show) BeginChainLinks(show);
            else if (command.Command is ReleaseChainLinkCommand release) ReleaseChainLink(release);
            if (command.Command is SendToGraveyardCommand spend &&
                queuedSpellDeparture is { } departure && departure.Source == spend.Target)
            {
                BeginCommandPacing(command, resolvedSpellDeparture: true);
                active.Capture(command.Sequence, departure);
                return;
            }
            // Native 0x8F (00409240): every resolved Spell/Trap travels from its zone to the Graveyard, not only a
            // Spell activated from the hand (a Set Trap, a revealed Set Spell). A card sent to the Deck instead finds no
            // Graveyard arrival in BeginActionVisual and shows nothing.
            if (command.Command is SendToGraveyardCommand { Target.Zone: DuelZone.SpellTrap } resolved &&
                presentation.Style.PlayAnimations && ResolvedSpellDeparture(resolved.Target) is { } fromZone)
            {
                BeginCommandPacing(command, resolvedSpellDeparture: true);
                active.Capture(command.Sequence, fromZone);
                return;
            }
            BeginCommandPacing(command, resolvedSpellDeparture: false);
            var description = duel.DescribeActionPresentation(command.Command);
            Rectangle? origin = null;
            if (description is { Source.Zone: DuelZone.Hand } hand)
                origin = hand.Source.Side == ViewPlayer ? HandBounds(hand.SourceIndex)
                    : CpuHandBounds(hand.SourceIndex, duel.HandFor(hand.Source.Side).Count);
            // Preserve the face before the command mutates or consumes the source.
            bool sourceFaceDown = description is { Kind: ActionPresentationKind.Activate } a &&
                (a.Source.Zone switch
                {
                    DuelZone.SpellTrap => duel.SpellFaceDown[a.Source.Side,a.SourceIndex],
                    DuelZone.FieldSpell => duel.FieldSpellFaceDown[a.Source.Side],
                    _ => false
                });
            active.Capture(command.Sequence, description is null ? null :
                new ActionPreview(description, origin, description.DeclarationOrigin ?? command.Origin, sourceFaceDown));
        }

        public bool CanComplete(QueuedDuelCommand command, CommandResult result)
        {
            if (!ChainCommandSettled(command.Command)) return false;
            if (!active.TryRelease(command.Sequence, result.Outcome == CommandOutcome.Applied,
                BeginActionVisual, () => MotionBusy || WaitingForPhase || BattleResultHolding(command, result) ||
                command.Command is BeginStandbyPhaseCommand && PhaseNoticeHolding ||
                CommandPacingHolding(command, result))) return false;
            commandCardEffects.Release(command.Sequence);
            if (queuedTurnDraw && command.Command is TurnDrawCommand)
            {
                message = result.Detail.Length != 0 ? result.Detail :
                    duel.ExodiaWinner == command.Command.Side ? "Exodia complete: all five Forbidden One pieces in hand." : "Drew one card.";
                ClearDuelSelection();
            }
            return true;
        }
    }

    static SpellDeparture? ResolvedSpellDeparture(CardTarget target)
    {
        for (int zone = 0; zone < 5; zone++)
        {
            if (!duel.TryCaptureCardTarget(target.Side, DuelZone.SpellTrap, zone, out var at) || at != target ||
                duel.Spells[target.Side, zone] is not { } card) continue;
            var bounds = ZoneBounds(target.Side, zone, true);
            return new(target, card, new(DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(ToCardBounds(bounds))),
                target.Side == ViewPlayer ? 0 : 256, FaceDown: duel.SpellFaceDown[target.Side, zone]));
        }
        return null;
    }

    static void BeginActionVisual(ActionVisualSnapshot snapshot)
    {
        if (snapshot is SpellDeparture departure)
        {
            int owner = departure.Source.Side;
            var graveyard = duel.Graveyard(owner);
            if (!duel.TryCaptureCardTarget(owner, DuelZone.Graveyard, graveyard.Count - 1, out var arrival) ||
                arrival.Occurrence != departure.Source.Occurrence) return;

            // The arrival is already in the Core Graveyard: land on the pile as it is shown.
            var pile = PileTravelBounds(NativeDuelLayout.GraveBounds(owner == ViewPlayer),
                Math.Max(0, VisibleGraveCount(owner) - 1));
            var destination = new CardTravelPose(pile, departure.Pose.AngleIndex, FaceDown: false);
            QueueCardEffect(new GraveyardTravel(departure.Card, departure.Pose, destination, owner),
                NativePlacementTravel.DescriptorCommitUpdates);
            queuedSpellDeparture = null;
            return;
        }

        var preview = (ActionPreview)snapshot;
        var a = preview.Action;
        int side = a.Source.Side, slot = a.DestinationSlot;
        bool near = side == ViewPlayer;
        switch (a.Kind)
        {
            case ActionPresentationKind.DirectAttack:
            case ActionPresentationKind.TargetedAttack:
                // Player input follows the existing click-based aiming rule.
                BeginAttackCue(side, a.SourceIndex, slot,
                    alreadyAimed: preview.CommandOrigin == ActionOrigin.Player ? null : false);
                break;
            case ActionPresentationKind.Activate:
                // Producer has emitted followups, but no source movement or
                // damage/destruction yet. Show the existing travel + glow.
                queuedPreviewSource = presentation.Style.PlayAnimations ? a.Source : null;
                Rectangle zone = a.Destination == DuelZone.FieldSpell
                    ? FieldZoneBounds(side) : ZoneBounds(side, slot, true);
                BeginCardActivation(a.Card, zone, preview.Origin, near,
                    revealFromField: preview.SourceFaceDown);
                queuedSpellDeparture = presentation.Style.PlayAnimations && a.Card.ClassCode == 22 &&
                    a.Destination == DuelZone.SpellTrap && a.Source.Zone is DuelZone.Hand or DuelZone.SpellTrap
                    ? new(a.Source, a.Card, new(
                        DuelCardLayout.BoardPortrait(DuelCardLayout.FrameCenter(ToCardBounds(zone))),
                        near ? 0 : 256, FaceDown: false))
                    : null;
                BeginLiveActivationReaction(a, preview.SourceFaceDown);
                break;
            case ActionPresentationKind.Summon:
            case ActionPresentationKind.Set:
                bool set = a.Kind == ActionPresentationKind.Set;
                bool field = a.Destination == DuelZone.FieldSpell;
                bool spell = field || a.Destination == DuelZone.SpellTrap;
                ShowPlayedCardDetail(a.Card, hiddenFromPlayer: !near && set);
                if (preview.Origin is { } from)
                {
                    handLayouts[side].RemoveAt(a.SourceIndex);
                    BeginFlight(a.Card, side, slot, from, spell, set, field);
                    if (set && spell) BeginLiveSetReaction(a);
                    if (set) QueueSetEffect(side, slot, spell, field);
                    else QueueNormalSummonEffect(a.Card, side, slot);
                }
                break;
            case ActionPresentationKind.Flip when a.Source.Zone == DuelZone.Graveyard:
                // A Graveyard card's effect glows on the pile, with that card shown on top
                // (maintainer's report of the original: Sangan, Witch, Revival Jam).
                ShowActivatedDetail(a.Card);
                graveyardGlowTop[side] = a.Card;
                var pileTop = DuelCardLayout.FrameCenter(PileTravelBounds(NativeDuelLayout.GraveBounds(near),
                    Math.Max(1, VisibleGraveCount(side))));
                BeginSpellActivation(pileTop.X, pileTop.Y, category: 1);
                break;
            case ActionPresentationKind.Show:
                // Native 0x75 (00407120) puts the card in the detail panel; 0xF1 then waits 0xF updates.
                ShowPlayedCardDetail(a.Card);
                BeginFieldShowHold();
                break;
            case ActionPresentationKind.Flip when a.Source.Zone is DuelZone.SpellTrap or DuelZone.FieldSpell:
                // A face-up Spell/Trap that triggers (native 0x72 at the card's place: Appropriate, Card of Safe Return).
                // 00406B20 passes the card's index to 00450260, so the glow takes the Spell/Trap colour of an activation.
                ShowActivatedDetail(a.Card);
                var zoneCenter = DuelCardLayout.FrameCenter(ToCardBounds(a.Source.Zone == DuelZone.FieldSpell
                    ? FieldZoneBounds(side) : ZoneBounds(side, slot, true)));
                BeginSpellActivation(zoneCenter.X, zoneCenter.Y, category: 0);
                break;
            case ActionPresentationKind.Flip:
                ShowActivatedDetail(a.Card);
                var center = NativeDuelLayout.MonsterCenter(slot, near);
                BeginSpellActivation(center.X, center.Y, category: 1);
                break;
        }
    }

    static bool IsQueuedPreviewCard(int side, int index) =>
        queuedPreviewSource is { } source && source.Side == side && source.Zone == DuelZone.Hand &&
        duel.TryCaptureCardTarget(side, DuelZone.Hand, index, out var current) && source == current;

    static bool IsQueuedFixedSpell(Card card) => Duel.SupportsQueuedFixedSpell(card);

    static bool TryQueuedFixedSpell(DuelZone zone, int index, out string result) =>
        duel.Submit(new ActivationIntent(index, zone == DuelZone.SpellTrap), out result);

    static void AdvanceQueuedDuel()
    {
        // Online the match client drives the queue, also while it is idle: the server's messages arrive then.
        if (online is not null)
        {
            if (!visualReviewPaused && !cpuBlocked) AdvanceOnlineDuel();
            return;
        }
        if (queuedDuel is not { IsBusy: true } queue || visualReviewPaused || cpuBlocked) return;
        try
        {
            // Only one scheduler passage per frame; the Core never reads time.
            AnswerQueuedDecision(queue);
            queue.Tick();
            if (!queue.IsBusy) QueuedDuelSettled();
        }
        catch (InvalidOperationException ex)
        {
            cpuBlocked = true;
            message = "Queued action fault: " + ex.Message;
        }
    }

    static void QueuedDuelSettled()
    {
        queuedPreviewSource = null;
        queuedSpellDeparture = null;
        queuedTurnDraw = false;
    }

    /// <summary>The CPU's answers, and the human's automatic ones (right button held, prompts off). Online only for
    /// a decision of the local seat, once the server has confirmed everything before it.</summary>
    static void AnswerQueuedDecision(ActionQueue queue)
    {
        if (labSession is null && !ConsoleCapturesInput && queue.PendingDecision is { } request &&
            (online is not { } match || request.Owner == match.Side && OnlineInputOpen))
        {
            // Original UI: holding the right mouse button skips the activation prompt (answers no).
            bool skipActivation = request.Kind == EffectDecisionKind.ActivateCard &&
                !ConsoleCapturesInput && Raylib.IsMouseButtonDown(MouseButton.Right);
            bool cpuOwned = cpuOpponent is { } cpu && request.Owner == cpu.Player;
            var cpuDecision = cpuOwned ? CpuDuelController.DecideActivation(duel, request) : default;
            EffectDecisionAnswer? answer = cpuOwned
                ? cpuDecision.Answer
                : skipActivation ? EffectDecisionAnswer.Decline
                : EffectDecisionPolicies.Choose(optionalEffectPrompts, request,
                    effect => effect.Kind == EffectDecisionKind.OptionalEffect
                        ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline);
            if (answer is { } choice) duel.Submit(new DecisionIntent(request.Id, choice, cpuOwned ? cpuDecision.Choice : null), out _,
                cpuOwned ? ActionOrigin.Cpu : ActionOrigin.Player);
        }
    }
}
