using Joey.Cards;
namespace Joey.Core;

public sealed partial class Duel
{
    private readonly ActionQueue primitiveActionQueue;
    public event Action<LabCoinResult>? LabCoinResultReported;
    public event Action<LabDiceResult>? LabDiceResultReported;
    public event Action<DuelBanishment>? CardBanished;
    internal bool ActionQueueBusy => primitiveActionQueue.IsBusy;

    /// <summary>One queue, owned by the duel from construction.
    /// The default is immediate presentation without laboratory privileges.
    /// Obtaining this reference seals its configuration; the host drives Tick.</summary>
    public ActionQueue Actions
    {
        get
        {
            primitiveActionQueue.SealConfiguration();
            return primitiveActionQueue;
        }
    }

    /// <summary>The owned queue for read-only inspection (snapshots): unlike <see cref="Actions"/>, it does not seal the configuration.</summary>
    internal ActionQueue InspectActions => primitiveActionQueue;

    /// <summary>Explicit host configuration before first use. Returns the
    /// same owned queue; it cannot replace a gate or elevate privileges later.</summary>
    public ActionQueue ConfigureActionQueue(IPresentationGate? gate = null, bool allowLabEdits = false)
    {
        primitiveActionQueue.ConfigureBeforeUse(gate, allowLabEdits);
        return primitiveActionQueue;
    }

    // Historical caller compatibility: configure, never create another queue.
    internal ActionQueue CreatePrimitiveActionQueue(IPresentationGate? gate = null, bool allowLabEdits = false) =>
        gate is null && !allowLabEdits && primitiveActionQueue.HasDefaultSealedConfiguration
            ? primitiveActionQueue
            : ConfigureActionQueue(gate, allowLabEdits);

    private ActionQueue BuildActionQueue() =>
        new(new PrimitiveActionExecutor(this), externalAdmission:
            () => (!LegacyActionsBlocked ||
                admittingHandManipulationAnswer && CanAdmitHandManipulationAnswer() ||
                admittingQueuedDeckSearch && CanAdmitQueuedDeckSearch() ||
                admittingQueuedFusion && CanAdmitQueuedFusion() ||
                CanAdmitCardChoice()) &&
                (PendingEndDiscards == 0 || admittingQueuedEndDiscard && CanAdmitQueuedEndDiscard()))
        { AdmissionPrelude = HandPlayCostPrelude };

    /// <summary>
    /// Opt-in legal hand activation for Raigeki only. No mutation at admission.
    /// The source and live target snapshot are revalidated in the executor.
    /// </summary>
    public bool TryQueueRaigekiFromHand(int index, out string message)
    {
        message = "Choose Raigeki in hand.";
        if (index < 0 || index >= Hand.Count || Hand[index].Id != MonsterWipeRules.Raigeki)
            return false;
        return TryQueueMonsterWipe(DuelZone.Hand, index, out message);
    }

    /// <summary>Opt-in activation of supported non-targeting monster wipe spells.</summary>
    public bool TryQueueMonsterWipe(DuelZone sourceZone, int index, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a supported monster wipe with eligible tracked targets and an idle Main Phase.";
        if (primitiveActionQueue is not { IsBusy: false } queue || ActionsBlocked ||
            PendingEndDiscards != 0 || sourceZone is not (DuelZone.Hand or DuelZone.SpellTrap) ||
            !TryCaptureCardTarget(ActivePlayer, sourceZone, index, out var source) ||
            !CanAdmitQueuedMonsterWipe(source))
            return false;
        queue.Enqueue(new ActivateMonsterWipeCommand(ActivePlayer, source), origin);
        message = "Monster wipe admitted.";
        return true;
    }

    private bool CanAdmitQueuedMonsterWipe(CardTarget source) =>
        CanResolveQueuedMonsterWipe(source, out _, out var targets) &&
        targets.All(t => CanQueueMonsterRemoval(t.Player, t.Zone) &&
            TryCaptureCardTarget(t.Player, DuelZone.Monster, t.Zone, out _));

    private bool CanResolveQueuedMonsterWipe(CardTarget source, out Card spell,
        out IReadOnlyList<MonsterWipeTarget> targets)
    {
        spell = null!;
        targets = [];
        if (ActivePlayer != source.Side || Phase != DuelPhase.Main ||
            !TryResolveCardTarget(source, out int index, out spell) || spell.ClassCode != 22 ||
            !MonsterWipeRules.SupportsLegacyPilot(spell.Id))
            return false;
        if (source.Zone == DuelZone.Hand)
        {
            if (HandSpellZone() < 0) return false;
        }
        else if (source.Zone == DuelZone.SpellTrap)
        {
            if (!SpellFaceDown[source.Side, index] || !SetSpellReady(source.Side, index) ||
                equipment.Any(e => e.Owner == source.Side && e.SourceZone == index)) return false;
        }
        else return false;
        targets = spell.Id == MonsterWipeRules.EternalRest
            ? MonsterWipeRules.EquippedTargets(source.Side, Monsters, MonsterFaceDown,
                (player, slot, monster) => equipment.Any(e => e.TargetPlayer == player && e.Card.ClassCode == 22 &&
                    e.TargetZone == slot && ReferenceEquals(e.TargetCard, monster) &&
                    ReferenceEquals(Spells[e.Owner, e.SourceZone], e.Card) &&
                    !SpellFaceDown[e.Owner, e.SourceZone]))
            : MonsterWipeRules.Targets(spell.Id, source.Side, Monsters, MonsterFaceDown);
        return targets.Count != 0;
    }

    /// <summary>Existing fixed-effect executors; no target or cost selection at admission.</summary>
    public static bool SupportsQueuedFixedSpell(Card card) => HasCardActivation(card) || FieldSpellRules.Supports(card.Id) ||
        SupportsQueuedContinuousSpell(card) || card.ClassCode == 21 &&
        (DrawSpellRules.SupportsQueued(card) || LifePointSpellRules.SupportsQueued(card)) ||
        card.ClassCode == 22 &&
        (DrawSpellRules.SupportsQueued(card) || DeckSearchSpellRules.Filter(card.Id) is not null ||
         LifePointSpellRules.SupportsQueued(card.Id) || MonsterWipeRules.SupportsQueued(card.Id) ||
         SpellTrapWipeRules.SupportsQueued(card.Id) || IsHandManipulationSpell(card));

    /// <summary>Read-only UI/CPU admission query. Reuses the same source and target
    /// validators as the producer; does not reserve, spend or enqueue a card.</summary>
    public bool CanQueueFixedSpellActivation(DuelZone sourceZone, int index)
    {
        if (primitiveActionQueue is not { IsBusy: false } || ActionsBlocked ||
            PendingEndDiscards != 0 || Phase != DuelPhase.Main ||
            sourceZone is not (DuelZone.Hand or DuelZone.SpellTrap or DuelZone.FieldSpell) ||
            !TryCaptureCardTarget(ActivePlayer, sourceZone, index, out var source) ||
            !TryResolveCardTarget(source, out _, out var card) || !SupportsQueuedFixedSpell(card))
            return false;
        if (HasCardActivation(card)) return CanActivateCard(source);
        if (FieldSpellRules.Supports(card.Id)) return TryPlanFieldActivation(source, out _);
        if (SupportsQueuedContinuousSpell(card)) return CanActivateContinuousSpell(source, out _);
        if (IsHandManipulationSpell(card)) return CanResolveHandManipulationSpell(source);
        if (DrawSpellRules.SupportsQueued(card))
            return CanResolveQueuedDrawSpell(source, out _);
        if (DeckSearchSpellRules.Filter(card.Id) is not null)
            return CanResolveDeckSearchSpell(source, out _);
        if (LifePointSpellRules.SupportsQueued(card))
            return CanResolveQueuedLifePointSpell(source, out _);
        if (MonsterWipeRules.SupportsQueued(card.Id))
            return CanAdmitQueuedMonsterWipe(source);
        return TryPlanSpellTrapWipe(source, out _, out _);
    }

    /// <summary>Dispatch to the single C12 producer for each supported activation family.</summary>
    public bool TryQueueActivation(int index, bool fromSet, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a legal, migrated spell activation.";
        if (primitiveActionQueue is not { IsBusy: false } || ActionsBlocked || Phase != DuelPhase.Main || SpellTrapsLocked)
            return false;
        DuelZone zone = fromSet ? DuelZone.SpellTrap : DuelZone.Hand;
        if (!TryCaptureCardTarget(ActivePlayer, zone, index, out var source) ||
            !TryResolveCardTarget(source, out _, out var card))
            return false;
        if (HasCardActivation(card)) return TryQueueCardActivation(source, out message, origin);
        if (SupportsQueuedContinuousSpell(card)) return TryQueueContinuousSpell(source,out message,origin);
        if (FieldSpellRules.Supports(card.Id))
            return TryQueueFieldSpellActivation(zone,index,out message,origin);
        if (card.ClassCode != 22 && !(card.ClassCode == 21 &&
            (DrawSpellRules.SupportsQueued(card) || LifePointSpellRules.SupportsQueued(card)))) return false;
        if (IsHandManipulationSpell(card)) return TryQueueHandManipulationSpell(source,out message,origin);
        if (DrawSpellRules.SupportsQueued(card))
            return TryQueueDrawSpell(zone, index, out message, origin);
        if (DeckSearchSpellRules.Filter(card.Id) is not null)
            return TryQueueDeckSearchSpell(zone, index, out message, origin);
        if (LifePointSpellRules.SupportsQueued(card))
            return TryQueueLifePointSpell(zone, index, out message, origin);
        if (MonsterWipeRules.SupportsQueued(card.Id))
            return TryQueueMonsterWipe(zone, index, out message, origin);
        if (SpellTrapWipeRules.SupportsQueued(card.Id))
            return TryQueueSpellTrapWipe(zone, index, out message, origin);
        if (card.Id == TargetedMonsterSpellRules.Fissure)
        {
            // For a unique legal minimum no caller choice is necessary.
            // A tie requires the explicit occurrence API; never use slot order.
            var choices = QueuedTargetedMonsterSpellCandidates(source);
            if (choices.Count == 1)
            {
                int enemy = 1-source.Side;
                int minimum = AttackValue(enemy,choices[0].Zone);
                int tied = Enumerable.Range(0,5).Count(z => Monsters[enemy,z] is not null &&
                    !MonsterFaceDown[enemy,z] && AttackValue(enemy,z) == minimum);
                if (tied == 1)
                    return TryQueueTargetedMonsterSpell(source,choices[0].Target,out message,origin);
            }
            message = choices.Count == 0 ? "No eligible face-up opponent monster." :
                "Choose one of the tied minimum-ATK monsters explicitly.";
        }
        return false;
    }

    /// <summary>Opt-in normal Summon or monster Set; all costs validated before admission.</summary>
    public bool TryQueueNormalPlacement(int index, int zone, bool faceDown, out string message,
        IReadOnlyList<int>? tributeZones = null, ActionOrigin origin = ActionOrigin.Player, int? opponentTribute = null)
    {
        message = "Choose a legal Normal Summon/Set and distinct tracked tributes.";
        if (primitiveActionQueue is not { IsBusy: false } queue || !CanPlaceFromHand(index, faceDown) ||
            !TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out var source)) return false;
        // A monster summoned by its own Special Summon is never Set: faceDown asks for face-up Defense.
        bool special = SummonsAsSpecial(index), defense = special && faceDown;
        if (special) faceDown = false;
        // Light of Intervention: the Set is a Normal Summon in face-up Defense Position (005AD740 forces the face-up bit).
        if (faceDown && FaceDownForbidden(ActivePlayer))
        {
            if (!CanPlaceFromHand(index, false)) return false;
            faceDown = false;
            defense = true;
        }
        int side = ActivePlayer;
        int[] slots = tributeZones?.ToArray() ?? [];
        // Soul Exchange: one opponent's monster lent for this turn replaces one own Tribute (0058E160 link mode 3).
        if (opponentTribute is int lentSlot && (LentTributeSlot(side) != lentSlot || NamedTributes(Hand[index]) is not null ||
            !TryCaptureCardTarget(1 - side, DuelZone.Monster, lentSlot, out _)))
            return false;
        int lentCount = opponentTribute is null ? 0 : 1;
        if (zone is < 0 or >= 5 || slots.Length + lentCount != NormalTributesFor(side, Hand[index]) ||
            slots.Distinct().Count() != slots.Length ||
            (Monsters[side, zone] is not null && !slots.Contains(zone)) || ZoneBlocked(side, zone)) return false;
        var targets = new List<CardTarget>();
        foreach (int slot in slots)
        {
            if (slot is < 0 or >= 5 || !CanQueueMonsterRemoval(side, slot) || !CanTributeForSummon(side, slot) ||
                !TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target)) return false;
            targets.Add(target);
        }
        if (opponentTribute is int lent)
        {
            if (!CanQueueMonsterRemoval(1 - side, lent) || !TryCaptureCardTarget(1 - side, DuelZone.Monster, lent, out var lentTarget))
                return false;
            targets.Add(lentTarget);
        }
        if (!NamedTributesMatch(Hand[index], targets)) return false;
        queue.Enqueue(new PrepareNormalPlacementCommand(side, source, zone, faceDown,
            targets.Count > 0 ? targets[0] : null, targets.Count > 1 ? targets[1] : null)
        { Special = special, Defense = defense, MoreTributes = targets.Skip(2).ToArray() }, origin);
        message = "Normal placement admitted.";
        return true;
    }

    /// <summary>Opt-in Set of a non-monster in its usual leftmost/dedicated zone.</summary>
    public bool TryQueueSpellTrapSet(int index, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a legal Spell/Trap Set and an idle queue.";
        if (primitiveActionQueue is not { IsBusy: false } queue || !CanSetFromHand(index) || SpellTrapsLocked ||
            Hand[index].IsMonster || !TryCaptureCardTarget(ActivePlayer, DuelZone.Hand, index, out var source)) return false;
        bool field = FieldSpellRules.Supports(Hand[index].Id);
        queue.Enqueue(new SetCommand(ActivePlayer, source, field ? DuelZone.FieldSpell : DuelZone.SpellTrap,
            field ? 0 : FirstFreeSpellZone()), origin);
        message = "Set admitted.";
        return true;
    }

    /// <summary>Opt-in manual position change or Flip Summon. Battle and
    /// effect-driven reveals are distinct legacy paths, not this command.</summary>
    public bool TryQueueChangePosition(int zone, out string message, ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose a legal position change supported by the queue pilot.";
        if (primitiveActionQueue is not { IsBusy: false } queue || !CanChangePosition(zone) ||
            !TryCaptureCardTarget(ActivePlayer, DuelZone.Monster, zone, out var target)) return false;
        int side = ActivePlayer;
        DuelCommand command = MonsterFaceDown[side, zone] ? new FlipCommand(side, target)
            : new ChangePositionCommand(side, target, !DefensePosition[side, zone]);
        queue.Enqueue(command, origin);
        message = "Position change admitted.";
        return true;
    }


    // Snapshot linked consequences before the producer admits any removals.
    // Each is a normal typed command, in the legacy per-removal order.
    private bool TryPlanRemovalLinks(int player, int slot, out DuelCommand[] links, bool toGraveyard = true)
    {
        links = [];
        if (Monsters[player, slot] is not Card card) return false;
        var result = new List<DuelCommand>();
        foreach (var e in equipment.Where(e => e.TargetPlayer == player && e.TargetZone == slot))
        {
            if (!ReferenceEquals(e.TargetCard, card) ||
                !ReferenceEquals(Spells[e.Owner, e.SourceZone], e.Card) ||
                !TryCaptureCardTarget(e.Owner, DuelZone.SpellTrap, e.SourceZone, out var target))
                return false;
            result.Add(new DestroyCommand(e.Owner, target) { Cause = RemovalCause.LinkedCleanup });
        }
        links = result.ToArray();
        return true;
    }

    private bool CanQueueMonsterRemoval(int player, int slot) =>
        TryPlanRemovalLinks(player, slot, out _);

    private sealed partial class PrimitiveActionExecutor(Duel duel) : IDuelCommandExecutor
    {
        private sealed class Wipe(int caster, ushort resourceId, CardTarget source, IEnumerable<CardTarget> targets, bool monsterWipe = true)
        {
            public int Caster { get; } = caster;
            public ushort ResourceId { get; } = resourceId;
            public CardTarget Source { get; } = source;
            public bool SourceSpent { get; set; }
            public bool MonsterWipe { get; } = monsterWipe;
            public CardTarget? PrimaryTarget { get; init; }
            public bool PrimaryDestroyed { get; set; }
            public bool PrimaryReturned { get; set; }
            public HashSet<CardTarget>? FlipPair { get; init; }
            public HashSet<int> BoardReturned { get; } = [];
            public HashSet<CardTarget> Targets { get; } = new(targets);
            public int[] Counts { get; } = [0, 0];
            public int FaceDown { get; set; }
        }

        private Wipe? wipe;
        private bool finishScheduled;
        private bool deckOutDrawing;
        private PrepareNormalPlacementCommand? placement;
        private readonly HashSet<CardTarget> paidTributes = [];
        private readonly Queue<DuelCommand> reservedMandatoryDrawEffects = new();
        private CardTarget? drawSpellSource;
        private bool drawSpellSourceSpent;
        private CardTarget? searchSpellSource;
        private bool searchSpellSourceSpent;
        private sealed record TargetedMonsterSpellReservation(CardTarget Source, CardTarget? Cost, CardTarget Target, ushort ResourceId);
        private TargetedMonsterSpellReservation? targetedMonsterSpell;
        private bool targetedMonsterSpellPaid;
        private bool targetedMonsterSpellSpent;
        private ActivateFinalDestinyCommand? finalDestinyPayment;
        private int finalDestinyPaid;
        private bool finalDestinyFailed;
        private bool finalDestinySpent;
        private CardTarget? fieldActivationSource;
        private readonly Queue<CardTarget> fieldReplacementTargets=new();
        private bool fieldActivationFailed;
        private PrepareGraveyardBanishSummonCommand? banishSummon;
        private readonly Queue<CardTarget> banishSummonCosts = new();
        private int banishSummonPaid;
        private readonly Dictionary<CardTarget, DuelCommand[]> plannedLinks = new();
        private bool linkedRemovalBatch;
        private readonly HashSet<CardTarget> reservedDeckSearch = [];
        private int? reservedDeckSearchOwner;
        private bool deckSearchMoved;

        public CommandResult Execute(DuelCommand command, IActionCommandSink followups)
        {
            duel.currentEffectSide = command.EffectOfSide;
            CommandResult result;
            try { result = ExecuteCommand(command, followups); }
            finally { duel.currentEffectSide = null; }
            // Events raised by this command open the native "activate a card?" window, unless a FLIP is still
            // declaring its targets: its OfferRaisedEventsCommand opens the window after the picks.
            // The monsters of one field wipe go to the Graveyard together: their triggers form a single chain, offered when the wipe
            // finishes (esgota-cartas 513-528: Witch and Sangan are links 1 and 2, the last resolves first).
            if (!(finishScheduled && command is DestroyCommand)) duel.OfferRaisedEvents(followups);
            return result;
        }

        private CommandResult ExecuteCommand(DuelCommand command, IActionCommandSink followups)
        {
            if (command is ResolveCardChoiceCommand cardChoice)
                return duel.ResolveCardChoice(cardChoice, followups);
            if (command is ResolveZoneChoiceCommand zoneChoice)
                return duel.ResolveZoneChoice(zoneChoice, followups);
            if (command is PrepareFusionSummonCommand prepareFusion)
                return PrepareFusionSummon(prepareFusion, followups);
            if (command is FinishFusionSummonCommand finishFusion)
                return FinishFusionSummon(finishFusion);
            if (fusionBatch is not null) return ExecuteFusionStep(command);
            // The legacy public input gate also blocks when the queue is busy.
            // The executor itself must use only the legacy rule blockers.
            if (command is FinishGraveyardBanishSummonCommand finishBanishSummon)
                return FinishGraveyardBanishSummon(finishBanishSummon.Side);
            if (command is ResolveDeckSearchCommand search)
                return ResolveDeckSearch(search, followups);
            if (command is FinishDeckSearchCommand finishSearch)
                return FinishDeckSearch(finishSearch.Side);
            if (command is ResolveHandManipulationCommand handAnswer)
                return ResolveHandManipulation(handAnswer,followups);
            if (command is AdvanceHandManipulationCommand handAdvance)
                return AdvanceHandManipulation(handAdvance,followups);
            if (command is ResolveBattleDamageDrawCommand battleDraw)
                return ResolveBattleDamageDraw(battleDraw, followups);
            if (command is ResolveBattleDamageDiscardCommand battleDiscard)
                return ResolveBattleDamageDiscard(battleDiscard, followups);
            if (command is ResolveBattleParasiteSearchCommand parasiteSearch)
                return ResolveBattleParasiteSearch(parasiteSearch);
            if (command is FinishBattleDamageDrawCommand finishBattleDraw)
                return FinishBattleDamageDraw(finishBattleDraw);
            if (command is ContinueAttackCommand continueAttack)
                return ContinueAttack(continueAttack, followups);
            if (command is ApplyStatChangeCommand cardStatChange)
                return duel.ApplyStatChange(cardStatChange);
            if (command is RevealResponseActivationCommand responseReveal)
                return duel.RevealChainLink(responseReveal.Source);
            if (command is ShowCardEffectCommand)
                return new(CommandOutcome.Applied);
            if (command is RunBattleFlipCommand runBattleFlip)
                return duel.RunBattleFlip(runBattleFlip, followups);
            if (command is FinishBattleFlipCommand finishBattleFlip)
                return duel.FinishQueuedBattleFlip(finishBattleFlip, followups);
            // An exact battle reservation may still need cleanup after lethal damage or Exodia.
            if (duel.GameOver && command is SnapshotBattleRemovalCommand afterWin &&
                duel.queuedBattleRemoved[afterWin.Role] is { } marked && marked.Target == afterWin.Target)
                return duel.SnapshotQueuedBattleRemoval(afterWin);
            if (duel.GameOver && command is DetachBattleRemovalCommand detachAfterWin &&
                duel.queuedBattleRemoved[detachAfterWin.Role] is { } markedForDetach && markedForDetach.Target == detachAfterWin.Target)
                return duel.DetachQueuedBattleRemoval(detachAfterWin);
            if (command is FinishBattleRemovalCommand battleFinish)
                return duel.FinishQueuedBattleRemoval(battleFinish, followups);
            // The equipped monster's reserved cleanup still runs after lethal battle damage.
            if (command is DestroyCommand linkedEquip && duel.queuedBattleEquipmentRemovals.Remove(linkedEquip.Target))
                return DestroyQueuedSpellTrap(linkedEquip.Target);
            if (command is FinishFieldRemovalCommand)
                return FinishRemoval(followups);
            if (command is ResolveFinalDestinyCommand finalDestinyResolve)
                return ResolveFinalDestiny(finalDestinyResolve,followups);
            if (command is ResolveTargetedMonsterSpellCommand resolveDiscardSpell)
                return ResolveTargetedMonsterSpell(resolveDiscardSpell, followups);
            if (command is FinishRitualSummonCommand finishRitual)
                return FinishRitualSummon(finishRitual);
            if (ritualSummon is { } ritual && !ritualSpellSpent &&
                (command is not SendToGraveyardCommand spendRitual || spendRitual.Target != ritual.Spell))
                return new(CommandOutcome.Skipped, "Ritual spell was not spent.");
            if (command is FinishNormalPlacementCommand finish)
                return FinishPlacement(finish, followups);
            if (command is FinishCardDestructionCommand cardDestruction) return FinishCardDestruction(cardDestruction);
            // An unspent source cancels the entire reserved wipe, including linked consequences.
            if (wipe is { SourceSpent: false } pendingWipe &&
                (command is not SendToGraveyardCommand sendSource || sendSource.Target != pendingWipe.Source))
                return new(CommandOutcome.Skipped, "Wipe source was not spent.");
            // The cost must succeed before spending the spell. Recheck the
            // complete reservation before payment; after payment do not refund
            // just because the target disappears before resolution.
            if (targetedMonsterSpell is { } paidSpell)
            {
                if (command is DiscardCommand pay && pay.Target == paidSpell.Cost &&
                    !duel.TryPlanTargetedMonsterSpell(paidSpell.Source,paidSpell.Cost,paidSpell.Target))
                    return new(CommandOutcome.Skipped, "Reserved activation changed before payment.");
                if (command is SendToGraveyardCommand spend && spend.Target == paidSpell.Source &&
                    (!targetedMonsterSpellPaid || paidSpell.Cost is null &&
                     !duel.TryPlanTargetedMonsterSpell(paidSpell.Source,null,paidSpell.Target)))
                    return new(CommandOutcome.Skipped, "Payment or activation condition not satisfied.");
            }
            if (finalDestinyPayment is { } finalPayment)
            {
                if (command is DiscardCommand finalDiscard)
                {
                    var remaining = finalPayment.Costs.Skip(finalDestinyPaid).ToArray();
                    if (finalDestinyFailed || remaining.Length==0 || remaining[0]!=finalDiscard.Target ||
                        !duel.CanPayFinalDestiny(finalPayment.Source,remaining))
                    {
                        finalDestinyFailed=true;
                        return new(CommandOutcome.Skipped,"Reserved discard payment changed.");
                    }
                }
                if (command is SendToGraveyardCommand finalSpend && finalSpend.Target == finalPayment.Source &&
                    (finalDestinyFailed || finalDestinyPaid != FinalDestinyCost ||
                     !duel.IsFinalDestinySource(finalPayment.Source)))
                    return new(CommandOutcome.Skipped,"Final Destiny's complete cost was not paid.");
            }
            // Reserved battle removal consequences can finish after lethal battle damage.
            bool finishBattleRemovalEffect = duel.queuedBattlePostRemovalEffects.TryPeek(out var expectedBattleEffect) &&
                ReferenceEquals(expectedBattleEffect, command);
            if (finishBattleRemovalEffect) duel.queuedBattlePostRemovalEffects.Dequeue();
            bool finishMandatoryDrawEffect = reservedMandatoryDrawEffects.TryPeek(out var expectedDraw) && expectedDraw == command;
            if (finishMandatoryDrawEffect) reservedMandatoryDrawEffects.Dequeue();
            // A draw of several cards from an empty Deck logs every draw before the duel ends (chainlink 691-692).
            if (command is not DrawCommand) deckOutDrawing = false;
            // Admitted mandatory batches still finish after Exodia or lethal damage.
            if (duel.LegacyActionsBlocked && !(duel.GameOver &&
                ((command is DrawCommand && deckOutDrawing) || finishMandatoryDrawEffect || finishBattleRemovalEffect || (command is ShuffleDeckCommand reservedShuffle && reservedDeckSearchOwner == reservedShuffle.Side && deckSearchMoved) || wipe is not null || placement is not null || linkedRemovalBatch)))
                return new(CommandOutcome.Rejected, "Duel has ended or a legacy decision is pending.");

            if (duel.HasQueuedEndDiscard && command is not EndTurnDiscardCommand)
                return new(CommandOutcome.Rejected, "Resolve the queued end-turn discard first.");

            switch (command)
            {
                case LabResetSummonCommand reset: return duel.ExecuteLabResetSummon(reset);
                case LabSpawnCommand spawn: return duel.ExecuteLabSpawn(spawn);
                case LabMoveCommand move: return duel.ExecuteLabMove(move);
                case LabCoinResultCommand coin:
                    duel.LabCoinResultReported?.Invoke(coin.Result);
                    return new(CommandOutcome.Applied,
                        $"region={coin.Result.Region}; count={coin.Result.Count}; bits={coin.Result.Bits}; highlight={coin.Result.Highlight}");
                case LabDiceResultCommand die:
                    duel.LabDiceResultReported?.Invoke(die.Result);
                    return new(CommandOutcome.Applied, $"region={die.Result.Region}; index={die.Result.Index}");
                case DeclareDirectAttackCommand attack:
                    return duel.ExecuteQueuedDirectAttack(attack, followups);
                case DeclareTargetedAttackCommand attack:
                    return duel.ExecuteQueuedTargetedAttack(attack, followups);
                case RevealBattleDefenderCommand reveal:
                    return duel.RevealQueuedBattleDefender(reveal, followups);
                case ResolveRevealedBattleCommand revealed:
                    return duel.ResolveQueuedRevealedBattle(revealed, followups);
                case SnapshotBattleRemovalCommand snapshot:
                    return duel.SnapshotQueuedBattleRemoval(snapshot);
                case DetachBattleRemovalCommand detach:
                    return duel.DetachQueuedBattleRemoval(detach);
                case ChangeBattlePhaseCommand phase:
                    return duel.ExecuteQueuedBattlePhaseChange(phase, followups);
                case FinishBattlePhaseCommand finishBattle:
                    return duel.FinishQueuedBattlePhase(finishBattle);
                case GoblinAttackForceDefenseCommand forcedDefense:
                    return duel.ExecuteGoblinAttackForceDefense(forcedDefense);
                case TransferMonsterControlCommand transfer:
                    return duel.TransferControl(transfer);
                case ReturnMonsterControlCommand control:
                    return ReturnMonsterControl(control, followups);
                case ScheduleEndPhaseDestructionCommand scheduled:
                    return duel.ScheduleEndPhaseDestruction(scheduled);
                case AddCounterCommand counter:
                    return duel.AddCounter(counter);
                case BarAttackNextTurnCommand barred:
                    return duel.BarAttackNextTurn(barred);
                case EndPhaseDestroyCommand endDestroy:
                    return EndPhaseDestroy(endDestroy, followups);
                case EndPhaseTokenCommand endToken:
                {
                    var result = duel.SummonEndPhaseToken(endToken);
                    if (result.Outcome == CommandOutcome.Applied)
                        followups.ScheduleContinuation(_ => new([duel.PlanQueuedEndResolution(endToken.Side, endToken.ExpectedTurn)]));
                    return result;
                }
                case EndTurnCommand endTurn:
                    return duel.ExecuteQueuedEndTurn(endTurn, followups);
                case FinishEndPhaseReturnCommand endReturn:
                    return duel.FinishQueuedEndReturn(endReturn, followups);
                case EndTurnDiscardCommand endDiscard:
                    if (!duel.CanExecuteQueuedEndDiscard(endDiscard))
                        return new(CommandOutcome.Rejected, "End-turn discard is no longer legal.");
                    var endResult = SendHandToGraveyard(endDiscard.Target, discard: true, byHandLimit: true);
                    if (endResult.Outcome == CommandOutcome.Applied && duel.PendingEndDiscards == 0)
                        followups.Enqueue(duel.PlanQueuedEndResolution(endDiscard.Side, endDiscard.ExpectedTurn));
                    return endResult;
                case PlaceEndPhaseMessageCommand endMessage:
                    return duel.ExecuteQueuedEndMessage(endMessage, followups);
                case AdvanceTurnCommand advanceTurn:
                    return duel.ExecuteQueuedTurnAdvance(advanceTurn);
                case ContinueEndPhaseCommand continueEnd:
                    return duel.ContinueEndPhase(continueEnd, followups);
                case TurnDrawCommand turnDraw:
                    return duel.ExecuteQueuedTurnDraw(turnDraw, followups);
                case BeginStandbyPhaseCommand beginStandby:
                    return duel.BeginStandbyPhase(beginStandby, followups);
                case ResolveStandbyRevivalCommand standby:
                    return duel.ExecuteQueuedStandbyRevival(standby, followups);
                case SetAsideFromHandCommand setAside:
                    return duel.SetAsideFromHand(setAside);
                case ReturnSetAsideCommand returnSetAside:
                    return duel.ReturnSetAside(returnSetAside, followups);
                case BanishUntilStandbyCommand held:
                {
                    if (!duel.TryResolveCardTarget(held.Target, out int heldSlot, out var heldCard))
                        return new(CommandOutcome.Skipped, "Monster occurrence is no longer present.");
                    // 0058F2D0 leaves the tokens (resources 0x780-0x783) where they are.
                    if (Duel.IsToken(heldCard)) return new(CommandOutcome.Skipped, "A token is not removed from play.");
                    bool heldDefense = duel.DefensePosition[held.Target.Side, heldSlot], heldDown = duel.MonsterFaceDown[held.Target.Side, heldSlot];
                    var removal = DestroyMonster(held.Target, followups, RemovalCause.Banish, banish: true);
                    if (removal.Outcome == CommandOutcome.Applied)
                        duel.HoldMonster(held.Target.Side, heldSlot, heldCard, heldDefense, heldDown);
                    return removal;
                }
                case ReturnHeldMonsterCommand returnHeld:
                    return duel.ReturnHeldMonster(returnHeld, followups);
                case StandbyDefenseCommand standbyDefense:
                    return duel.ExecuteStandbyDefense(standbyDefense);
                case DrawCommand draw:
                    if (duel.decks[draw.Side].Count == 0)
                    {
                        duel.Winner = 1 - draw.Side;
                        deckOutDrawing = true;
                        return new(CommandOutcome.Applied, "Empty deck: player loses (sandbox policy).");
                    }
                    duel.DrawToHand(draw.Side, checkExodia: !resolvingCardDestructionDraws && !DeferHandManipulationExodia);
                    duel.OfferDrawnCardEffect(draw.Side, followups);
                    return new(CommandOutcome.Applied);
                case DamageCommand damage:
                    duel.ChangeLife(damage.Side, -damage.Amount, damage.DeferDuelResult);
                    // A paid cost is not damage (native 043 argument 3 = 0, no 0xBD): Numinous Healer and Attack and Receive
                    // do not answer it.
                    if (damage.Amount > 0 && !damage.DeferDuelResult && !damage.Paid)
                        duel.RaiseEvent(new(DuelEventKind.DamageTaken, damage.Side)
                            { Amount = damage.Amount, ByBattle = damage.Battle, DirectAttack = damage.DirectAttack }, damage.Inflictor);
                    return new(CommandOutcome.Applied);
                case ApplyBattleDestructionStatChangeCommand statChange when finishBattleRemovalEffect:
                    return duel.ApplyBattleDestructionStatChange(statChange);
                case OfferRaisedEventsCommand offer:
                    duel.RestoreRaisedEvents(offer.Held);
                    duel.OfferRaisedEvents(followups);
                    followups.ScheduleContinuation(offer.Then);
                    return new(CommandOutcome.Applied);
                case ContinueAfterResponsesCommand later:
                    followups.ScheduleContinuation(_ => new(later.Rest));
                    return new(CommandOutcome.Applied);
                case FinishJointDamageCommand:
                    if (duel.Life[0] == 0 && duel.Life[1] == 0) duel.IsDraw = true;
                    else if (duel.Life[0] == 0) duel.Winner = 1;
                    else if (duel.Life[1] == 0) duel.Winner = 0;
                    return new(CommandOutcome.Applied);
                case HealCommand heal:
                    duel.ChangeLife(heal.Side, heal.Amount);
                    if (heal.Amount > 0)
                        duel.RaiseEvent(new(DuelEventKind.LifePointsGained, heal.Side) { Amount = heal.Amount });
                    return new(CommandOutcome.Applied);
                case EquipCommand equip:
                    return duel.ApplyQueuedEquipment(equip, followups);
                case CardsDrawnCommand drawnCards:
                    duel.RaiseEvent(new(DuelEventKind.CardsDrawn, drawnCards.Side) { Amount = drawnCards.Count });
                    return new(CommandOutcome.Applied);
                case RollDieCommand die:
                    return duel.RollEffectDie(die);
                case TossCoinCommand coin:
                    return duel.TossEffectCoin(coin);
                case TossCoinsCommand coins:
                    return duel.TossEffectCoins(coins);
                case ActivateTemporaryStatCommand temporaryStat:
                    return ActivateTemporaryStat(temporaryStat, followups);
                case ResolveTemporaryStatCommand temporaryStatResult:
                    return ResolveTemporaryStat(temporaryStatResult);
                case ActivateHandManipulationSpellCommand handSpell:
                    return ActivateHandManipulation(handSpell,followups);
                case ActivateDrawSpellCommand drawSpell:
                    return ActivateDrawSpell(drawSpell, followups);
                case ActivateDiscardMonsterSpellCommand paidSpellActivation:
                    return ActivateDiscardMonsterSpell(paidSpellActivation, followups);
                case ActivateConditionalMonsterSpellCommand conditionalSpell:
                    return ActivateConditionalMonsterSpell(conditionalSpell, followups);
                case ActivateDeckSearchSpellCommand searchSpell:
                    return ActivateDeckSearchSpell(searchSpell, followups);
                case OpenDeckSearchSpellCommand openSearch:
                    return OpenDeckSearchSpell(openSearch);
                case ActivateLifePointSpellCommand lp:
                    return ActivateLifePointSpell(lp, followups);
                case ActivateTargetedSpellTrapCommand targeted:
                    return ActivateTargetedSpellTrap(targeted, followups);
                case ActivateFinalDestinyCommand finalDestiny:
                    return ActivateFinalDestiny(finalDestiny,followups);
                case PrepareFieldSpellActivationCommand fieldPrepare:
                    return PrepareFieldActivation(fieldPrepare,followups);
                case ActivateFieldSpellCommand fieldActivate:
                    return ApplyFieldActivation(fieldActivate, followups);
                case ActivateContinuousSpellCommand continuous:
                    return duel.ApplyContinuousSpell(continuous);
                case ActivateSpellTrapWipeCommand spellTrapWipe:
                    return ActivateSpellTrapWipe(spellTrapWipe.Source, followups);
                case ActivateMonsterWipeCommand monsterWipe:
                    return ActivateMonsterWipe(monsterWipe.Source, followups);
                case ActivateRaigekiCommand activate:
                    return ActivateMonsterWipe(activate.Source, followups, requireRaigeki: true);
                case PrepareRitualSummonCommand prepareRitual:
                    return PrepareRitualSummon(prepareRitual, followups);
                case BeginRitualSummonCommand beginRitual:
                    return BeginRitualSummon(beginRitual, followups);
                case PrepareNormalPlacementCommand prepare:
                    return PreparePlacement(prepare, followups);
                case TributeCommand tribute:
                    return duel.effectTributes.Remove(tribute.Target)
                        ? DestroyMonster(tribute.Target, followups, RemovalCause.Tribute)
                        : PayTribute(tribute);
                case SummonCommand summon:
                    return PlaceMonster(summon.Source, summon.Slot, false, followups, summon.Defense);
                case SetCommand set when set.Destination == DuelZone.Monster:
                    return PlaceMonster(set.Source, set.Slot, true, followups);
                case SetCommand set:
                    return SetSpellTrap(set);
                case FlipCommand flip:
                    return MovePosition(flip.Target, true, null, followups);
                case ChangePositionCommand position:
                    return MovePosition(position.Target, false, position.Defense, followups);
                case ChangePositionByFlipCommand flipPosition:
                    return ApplyFlipPositionChange(flipPosition);
                case ActivateCardCommand activateCard:
                    return duel.ActivateCard(activateCard, followups);
                case PayAttackCostCommand attackCost:
                    return duel.PayAttackCost(attackCost, followups);
                case ApplyHalvedAttackCommand halvedAttack:
                    return duel.ApplyHalvedAttack(halvedAttack);
                case ApplyCannotAttackCommand cannotAttack:
                    return duel.ApplyCannotAttack(cannotAttack);
                case ScheduleStandbyRevivalCommand standbyRevival:
                    return duel.ScheduleStandbyRevival(standbyRevival);
                case SkipNextDrawPhaseCommand skipDraw:
                    return duel.SkipNextDrawPhase(skipDraw);
                case SkipNextTurnCommand skipTurn:
                    return duel.SkipNextTurn(skipTurn);
                case PutInDeckCommand putInDeck:
                    return duel.PutInDeck(putInDeck);
                case LockSpellTrapsCommand lockSpellTraps:
                    return duel.LockSpellTraps(lockSpellTraps);
                case LockSummonsCommand lockSummons:
                    return duel.LockSummons(lockSummons);
                case PreventBattleDamageCommand noDamage:
                    return duel.PreventBattleDamage(noDamage);
                case SkipBattlePhaseCommand skipBattle:
                    return duel.SkipBattlePhase(skipBattle);
                case ReverseStatChangesCommand:
                    return duel.ReverseStatChanges();
                case NegateCardsThisTurnCommand negateKind:
                    return duel.NegateCardsThisTurn(negateKind.Kind);
                case EndBattlePhaseCommand endBattle:
                    return duel.EndBattlePhase(endBattle, followups);
                case LockPositionsCommand lockPositions:
                    return duel.LockPositions(lockPositions);
                case AdvanceEquipStandbyCommand advanceEquip:
                    return duel.AdvanceEquipStandby(advanceEquip);
                case TokenSummonCommand tokenSummon:
                    return duel.SummonToken(tokenSummon);
                case SkipNextStandbyPhaseCommand skipStandby:
                    duel.ScheduleNextStandbyPhaseSkip(skipStandby.Side);
                    return new(CommandOutcome.Applied);
                case OfferPhaseTrapsCommand phaseOffer:
                    return duel.OfferPhaseTraps(phaseOffer, followups);
                case OfferAttackResponsesCommand offer:
                    return duel.OfferAttackResponses(offer, followups);
                case RedirectAttackCommand redirect:
                    return duel.RedirectAttack(redirect);
                case ReplaceAttackerCommand replace:
                    return duel.ReplaceAttacker(replace);
                case NegateAttackCommand negate:
                    return duel.NegateAttack(negate, followups);
                case ShowChainLinksCommand or ReleaseChainLinkCommand:
                    return new(CommandOutcome.Applied);
                case RevealFaceUpAttackCommand reveal:
                    return duel.RevealFaceUpAttack(reveal, followups);
                case ShowMonsterCommand show:
                    return duel.TryResolveCardTarget(show.Target, out _, out _)
                        ? new(CommandOutcome.Applied) : new(CommandOutcome.Skipped, "The monster left the field.");
                case TurnFaceDownCommand hide:
                    return duel.TurnFaceDown(hide);
                case LinkEquipmentCommand link:
                    return duel.LinkEquipment(link);
                case LinkSpellTrapCommand spellLink:
                    return duel.LinkSpellTrap(spellLink);
                case AllowTributeCommand allowTribute:
                    return duel.AllowTribute(allowTribute);
                case MoveEquipmentCommand moveEquipment:
                    return duel.MoveEquipment(moveEquipment);
                case BecomeEquipCardCommand becomeEquip:
                    return duel.BecomeEquipCard(becomeEquip);
                case ResolvePositionCommand resolve:
                    return ResolvePosition(resolve, followups);
                case SendToGraveyardCommand send when send.Target.Zone == DuelZone.Deck:
                    return SendDeckCardToGraveyard(send.Target);
                case SendToGraveyardCommand send when send.Target.Zone == DuelZone.Banished:
                    return SendBanishedCardToGraveyard(send.Target);
                case SendToGraveyardCommand send when send.Target.Zone == DuelZone.Hand:
                    return ObserveFixedSpellSpend(send.Target, SendHandToGraveyard(send.Target, discard: false));
                case SendToGraveyardCommand send when send.Target.Zone == DuelZone.FieldSpell:
                    return RemoveReplacedField(send.Target);
                case SendToGraveyardCommand send when send.Target.Zone == DuelZone.SpellTrap:
                    return ObserveFixedSpellSpend(send.Target, SpendSetActivation(send.Target, send.ToOwnerDeck));
                case PrepareGraveyardBanishSummonCommand prepareBanish:
                    return PrepareGraveyardBanishSummon(prepareBanish, followups);
                case BanishCommand banish:
                    // A monster removed from play from the field (Dimensional Warrior): no Graveyard event.
                    return banish.Target.Zone == DuelZone.Monster
                        ? DestroyMonster(banish.Target, followups, RemovalCause.Banish, banish: true)
                        : BanishFromSource(banish.Target);
                case DiscardCommand discard:
                    var discarded = SendHandToGraveyard(discard.Target, discard: true);
                    if (finalDestinyPayment is not null)
                    {
                        if (discarded.Outcome==CommandOutcome.Applied) finalDestinyPaid++;
                        else finalDestinyFailed=true;
                    }
                    if (targetedMonsterSpell is { } reservedSpell && reservedSpell.Cost == discard.Target)
                        targetedMonsterSpellPaid = discarded.Outcome == CommandOutcome.Applied;
                    if (discarded.Outcome == CommandOutcome.Applied && cardDestructionDiscards is { } counts)
                        counts[discard.Side]++;
                    return discarded;
                case SpecialSummonCommand specialSummon:
                    return SpecialSummonFromSource(specialSummon);
                case BorrowFromGraveyardCommand borrow:
                {
                    if (!duel.TryResolveCardTarget(borrow.Source, out int graveIndex, out var lentCard))
                        return new(CommandOutcome.Skipped, "Borrowed Graveyard card gone.");
                    duel.graves[borrow.Source.Side].RemoveAt(graveIndex);
                    duel.hands[borrow.Borrower].Add(lentCard);
                    duel.borrowedCards.Add((lentCard, borrow.Borrower, duel.Turn));
                    return new(CommandOutcome.Applied);
                }
                case MoveToHandCommand move:
                {
                    var moved = MoveSelectedCardToHand(move.Source);
                    if (moved.Outcome == CommandOutcome.Applied)
                    {
                        // From a Deck the hand is shuffled right after that Deck's shuffle; otherwise at once.
                        if (move.Source.Zone == DuelZone.Deck) duel.handShuffleAfterDeckShuffle[move.Side] = true;
                        else followups.Enqueue(new ShuffleHandCommand(move.Side));
                    }
                    return moved;
                }
                case ShuffleDeckCommand shuffle:
                {
                    var shuffled = ShuffleDeck(shuffle.Side);
                    if (duel.handShuffleAfterDeckShuffle[shuffle.Side])
                    {
                        duel.handShuffleAfterDeckShuffle[shuffle.Side] = false;
                        followups.Enqueue(new ShuffleHandCommand(shuffle.Side));
                    }
                    return shuffled;
                }
                case ShuffleHandCommand shuffleHand:
                    return ShuffleHand(shuffleHand.Side);
                case RevealHandCardCommand revealHand:
                    return duel.RevealHandCard(revealHand);
                case BlockZonesCommand blockZones:
                    return duel.BlockZones(blockZones);
                case ShuffleFieldCommand shuffleField:
                    return ShuffleFaceDownMonsters(shuffleField.Side);
                case ReturnToDeckCommand returnDeck:
                    return returnDeck.Target.Zone == DuelZone.Hand
                        ? ReturnHandToDeck(returnDeck.Target) : ReturnMonsterToDeck(returnDeck.Target, returnDeck.ToOpponentDeck);
                case ReturnToHandCommand bounce:
                    if (duel.queuedEndReturn == bounce.Target)
                    {
                        int turn = duel.Turn;
                        var result = duel.TryResolveCardTarget(bounce.Target, out int slot, out _) &&
                            duel.IsEndPhaseReturnMonster(bounce.Side, slot)
                            ? ReturnQueuedMonster(bounce.Target, followups)
                            : new(CommandOutcome.Skipped, "The End Phase return source is no longer eligible.");
                        followups.ScheduleContinuation(_ => new([new FinishEndPhaseReturnCommand(
                            bounce.Side, turn, bounce.Target)]));
                        return result;
                    }
                {
                    var returned = bounce.Target.Zone == DuelZone.Monster ? ReturnQueuedMonster(bounce.Target, followups) : ReturnQueuedSpellTrap(bounce.Target);
                    if (returned.Outcome == CommandOutcome.Applied) followups.Enqueue(new ShuffleHandCommand(bounce.Side));
                    return returned;
                }
                case DestroyCommand destroy when destroy.Target.Zone == DuelZone.Monster:
                    return DestroyMonster(destroy.Target, followups, destroy.Cause, destroy.Banish);
                case DestroyCommand destroy when destroy.Target.Zone is DuelZone.SpellTrap or DuelZone.FieldSpell:
                    return DestroyQueuedSpellTrap(destroy.Target, destroy.Cause, destroy.Banish);
                default:
                    return new(CommandOutcome.Rejected, "Command not migrated to Duel.");
            }
        }

        private CommandResult ObserveFixedSpellSpend(CardTarget target, CommandResult result)
        {
            if (finalDestinyPayment?.Source == target) finalDestinySpent = result.Outcome == CommandOutcome.Applied;
            if (ritualSummon?.Spell == target) ritualSpellSpent = result.Outcome == CommandOutcome.Applied;
            if (temporaryStatActivation?.Source == target)
                temporaryStatSourceSpent = result.Outcome == CommandOutcome.Applied;
            if (handManipulation is { } handBatch && handBatch.Source == target)
                handBatch.SourceSpent = result.Outcome == CommandOutcome.Applied;
            if (drawSpellSource == target) drawSpellSourceSpent = result.Outcome == CommandOutcome.Applied;
            if (searchSpellSource == target) searchSpellSourceSpent = result.Outcome == CommandOutcome.Applied;
            if (targetedMonsterSpell is { } paidSpell && paidSpell.Source == target)
                targetedMonsterSpellSpent = result.Outcome == CommandOutcome.Applied;
            if (wipe is { } current && current.Source == target)
                current.SourceSpent = result.Outcome == CommandOutcome.Applied;
            return result;
        }

        private CommandResult PrepareFieldActivation(PrepareFieldSpellActivationCommand command,IActionCommandSink followups)
        {
            if(fieldActivationSource is not null || wipe is not null || finishScheduled ||
                followups is not IActionBatchSink {PendingCount:0} queue ||
                !duel.TryPlanFieldActivation(command.Source,out var replaced))
                return new(CommandOutcome.Rejected,"Field activation no longer legal.");
            fieldActivationSource=command.Source;
            fieldActivationFailed=false;
            fieldReplacementTargets.Clear();
            foreach(var target in replaced)fieldReplacementTargets.Enqueue(target);
            queue.EnqueueBatch([.. replaced.Select(t=>(DuelCommand)new SendToGraveyardCommand(t.Side,t)),
                new ActivateFieldSpellCommand(command.Side,command.Source)]);
            return new(CommandOutcome.Applied);
        }

        private CommandResult RemoveReplacedField(CardTarget target)
        {
            if(fieldActivationSource is not { } source || fieldActivationFailed ||
                !fieldReplacementTargets.TryPeek(out var expected)||expected!=target)
                return new(CommandOutcome.Rejected,"No reserved Field Spell replacement.");
            if(!duel.TryPlanFieldActivation(source,out var current)||
                !current.SequenceEqual(fieldReplacementTargets))
            {
                fieldActivationFailed=true;
                return new(CommandOutcome.Skipped,"Field replacement occurrences changed.");
            }
            fieldReplacementTargets.Dequeue();
            duel.SendFieldSpellToGraveyard(target.Side);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ApplyFieldActivation(ActivateFieldSpellCommand command, IActionCommandSink followups)
        {
            if(fieldActivationSource!=command.Source)
                return new(CommandOutcome.Rejected,"No matching Field Spell activation.");
            bool valid=!fieldActivationFailed&&fieldReplacementTargets.Count==0;
            fieldActivationSource=null;
            fieldReplacementTargets.Clear();
            fieldActivationFailed=false;
            if(!valid || !duel.TryPlanFieldActivation(command.Source,out var remaining)||remaining.Length!=0 ||
                !duel.TryResolveCardTarget(command.Source,out int index,out var card))
                return new(CommandOutcome.Skipped,"Field activation source or replacement changed.");
            duel.CommitFieldActivation(command.Side,
                command.Source.Zone == DuelZone.Hand ? index : null);
            // The activated Field Spell is chain link 1 (005BAFD0): the other player, then its controller, may chain.
            if (duel.TryCaptureCardTarget(command.Side, DuelZone.FieldSpell, 0, out var placed))
                followups.ScheduleContinuation(start => duel.BeginFieldSpellChain(placed, card));
            var result=new CommandResult(CommandOutcome.Applied);
            return command.Source.Zone==DuelZone.Hand?result with
            {Placement=new(command.Source,card.Id,index,DuelZone.FieldSpell,0,false,false,0)}:result;
        }

        private CommandResult ActivateFinalDestiny(ActivateFinalDestinyCommand activate,IActionCommandSink followups)
        {
            if (finalDestinyPayment is not null || wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount:0 } queue ||
                !duel.CanPayFinalDestiny(activate.Source,activate.Costs) ||
                !duel.TryPlanFinalDestinyField(activate.Source,out _,out var targets,out _) || targets.Length==0)
                return new(CommandOutcome.Rejected,"Final Destiny requires a legal field and five distinct hand costs.");
            finalDestinyPayment=activate;
            finalDestinyPaid=0;
            finalDestinyFailed=finalDestinySpent=false;
            queue.EnqueueBatch([.. activate.Costs.Select(t => (DuelCommand)new DiscardCommand(activate.Side,t)),
                new SendToGraveyardCommand(activate.Side,activate.Source),
                new ResolveFinalDestinyCommand(activate.Side,activate.Source)]);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ResolveFinalDestiny(ResolveFinalDestinyCommand resolve,IActionCommandSink followups)
        {
            if (finalDestinyPayment is not { } payment || payment.Source != resolve.Source)
                return new(CommandOutcome.Rejected,"No matching field wipe payment.");
            bool paid=finalDestinyPaid==FinalDestinyCost&&!finalDestinyFailed&&finalDestinySpent;
            finalDestinyPayment=null;
            finalDestinyPaid=0;
            finalDestinyFailed=finalDestinySpent=false;
            if (!paid || duel.LegacyActionsBlocked)
                return new(CommandOutcome.Skipped,"Field wipe cost or source spend incomplete.");
            if (wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount:0 } queue ||
                !duel.TryPlanFinalDestinyField(resolve.Source,out var commands,out var targets,out var plans))
                return new(CommandOutcome.Rejected,"Field wipe occurrences or links invalid.");
            // Non-targeting effect: snapshot the field after successful
            // payment, not at admission. Equipment appears only once.
            queue.EnqueueBatch(commands);
            foreach(var pair in plans) plannedLinks.Add(pair.Key,pair.Value);
            wipe=new(resolve.Side,FinalDestiny,resolve.Source,targets,monsterWipe:false){SourceSpent=true};
            ScheduleFinish(resolve.Side,followups);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateDiscardMonsterSpell(ActivateDiscardMonsterSpellCommand activate, IActionCommandSink followups)
        {
            if (targetedMonsterSpell is not null || wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Discard-cost spell needs isolated activation.");
            if (!duel.TryPlanTargetedMonsterSpell(activate.Source,activate.Cost,activate.Target))
                return new(CommandOutcome.Rejected, "Source, cost or target no longer legal.");
            targetedMonsterSpell = new(activate.Source,activate.Cost,activate.Target,TargetedMonsterSpellRules.TributeToTheDoomed);
            targetedMonsterSpellPaid = targetedMonsterSpellSpent = false;
            queue.EnqueueBatch([new DiscardCommand(activate.Side,activate.Cost),
                new SendToGraveyardCommand(activate.Side,activate.Source),
                new ResolveTargetedMonsterSpellCommand(activate.Side,activate.Source,activate.Target)]);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateConditionalMonsterSpell(ActivateConditionalMonsterSpellCommand activate, IActionCommandSink followups)
        {
            if (targetedMonsterSpell is not null || wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Conditional spell needs isolated activation.");
            if (!duel.TryPlanTargetedMonsterSpell(activate.Source,null,activate.Target) ||
                !duel.TryResolveCardTarget(activate.Source,out _,out var spell))
                return new(CommandOutcome.Rejected, "Source, condition or target no longer legal.");
            targetedMonsterSpell = new(activate.Source,null,activate.Target,spell.Id);
            targetedMonsterSpellPaid = true; // no payment required
            targetedMonsterSpellSpent = false;
            queue.EnqueueBatch([new SendToGraveyardCommand(activate.Side,activate.Source),
                new ResolveTargetedMonsterSpellCommand(activate.Side,activate.Source,activate.Target)]);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ResolveTargetedMonsterSpell(ResolveTargetedMonsterSpellCommand resolve, IActionCommandSink followups)
        {
            if (targetedMonsterSpell is not { } reserved || reserved.Source != resolve.Source ||
                reserved.Target != resolve.Target)
                return new(CommandOutcome.Rejected, "No matching targeted spell reservation.");
            bool paid = targetedMonsterSpellPaid && targetedMonsterSpellSpent;
            targetedMonsterSpell = null;
            targetedMonsterSpellPaid = targetedMonsterSpellSpent = false;
            if (!paid || duel.LegacyActionsBlocked)
                return new(CommandOutcome.Skipped, "Unpaid, unspent or blocked spell.");
            if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Isolated destruction required.");
            // Independent resolution clause, not an activation cost. It
            // still applies when the selected monster has become ineligible.
            bool skipDraw = reserved.ResourceId == TargetedMonsterSpellRules.OfferingsToTheDoomed;
            if (skipDraw) duel.ScheduleNextDrawPhaseSkip(reserved.Source.Side);
            if (!duel.IsMonsterSpellChoice(reserved.ResourceId,reserved.Source.Side,resolve.Target))
                return skipDraw ? new(CommandOutcome.Applied, "Next Draw Phase skipped; target no longer eligible.") :
                    new(CommandOutcome.Skipped, "Selected occurrence or effect criterion no longer valid.");
            if (reserved.ResourceId == Joey.Cards.ControlEffects.ChangeOfHeart)
            {
                queue.Enqueue(new TransferMonsterControlCommand(resolve.Side, resolve.Target, resolve.Side, duel.Turn));
                return new(CommandOutcome.Applied);
            }
            if (Joey.Cards.PositionAndRemovalEffects.DesiredDefense(reserved.ResourceId) is bool defense)
            {
                queue.Enqueue(new ChangePositionByFlipCommand(resolve.Target.Side, resolve.Target, defense,
                    FromPositionSpell: true));
                return new(CommandOutcome.Applied);
            }
            // Existing standalone DestroyMonster reserves live linked
            // consequences at execution, and opens deferred triggers only
            // after those commands drain. No replacement is selected.
            queue.Enqueue(new DestroyCommand(resolve.Target.Side,resolve.Target));
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateDeckSearchSpell(ActivateDeckSearchSpellCommand activate, IActionCommandSink followups)
        {
            if (searchSpellSource is not null || reservedDeckSearchOwner is not null ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Search spell requires isolated activation.");
            if (!duel.TryResolveCardTarget(activate.Source, out _, out var card))
                return new(CommandOutcome.Skipped, "Search spell occurrence gone.");
            if (!duel.CanResolveDeckSearchSpell(activate.Source, out _))
                return new(CommandOutcome.Rejected, "Search spell no longer legal.");
            searchSpellSource = activate.Source;
            searchSpellSourceSpent = false;
            queue.EnqueueBatch([new SendToGraveyardCommand(activate.Side, activate.Source),
                new OpenDeckSearchSpellCommand(activate.Side, activate.Source, card.Id)]);
            return new(CommandOutcome.Applied);
        }

        private CommandResult OpenDeckSearchSpell(OpenDeckSearchSpellCommand open)
        {
            if (searchSpellSource != open.Source)
                return new(CommandOutcome.Rejected, "No matching reserved search spell.");
            bool spent = searchSpellSourceSpent;
            searchSpellSource = null;
            searchSpellSourceSpent = false;
            if (!spent) return new(CommandOutcome.Skipped, "Search spell was not spent.");
            if (DeckSearchSpellRules.Filter(open.ResourceId) is not { } filter)
                return new(CommandOutcome.Rejected, "Unknown search spell.");
            var candidates = CardSelectionRules.Candidates(duel.decks[open.Side].ToArray(), filter);
            if (candidates.Count == 0)
                return new(CommandOutcome.Skipped, "No eligible cards remain.");
            duel.selectedBatchIndices.Clear();
            duel.PendingCardSelection = new(open.Side, CardSelectionSource.Deck,
                CardSelectionDestination.Hand, filter, candidates, 1, 1, open.ResourceId);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateDrawSpell(ActivateDrawSpellCommand activate, IActionCommandSink followups)
        {
            if (reservedMandatoryDrawEffects.Count != 0 || drawSpellSource is not null ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Draw spell requires isolated activation.");
            if (!duel.TryResolveCardTarget(activate.Source, out _, out _))
                return new(CommandOutcome.Skipped, "Draw spell occurrence gone.");
            if (!duel.CanResolveQueuedDrawSpell(activate.Source, out var card))
                return new(CommandOutcome.Rejected, "Draw spell no longer legal.");
            // Spending is a separate command; the continuation below is pure
            // with respect to duel state and emits effects only after a successful spend.
            drawSpellSource = activate.Source;
            drawSpellSourceSpent = false;
            queue.Enqueue(new SendToGraveyardCommand(activate.Side, activate.Source));
            queue.ScheduleContinuation(_ =>
            {
                bool spent = drawSpellSourceSpent;
                drawSpellSource = null;
                drawSpellSourceSpent = false;
                if (!spent || duel.GameOver) return new([]);
                if (DrawSpellRules.IsCardDestruction(card)) return PlanCardDestruction(activate.Side);
                var effect = DrawSpellRules.QueuedEffect(card) ??
                    throw new InvalidOperationException("Reserved draw spell has no effect.");
                // Recheck availability before issuing the reserved batch.
                // No other admitted action can run between these draws.
                if (duel.DeckCount(activate.Side) < effect.Cards)
                    throw new InvalidOperationException("Reserved draw spell deck changed during activation.");
                var context = new CommandPlan();
                context.Draw(activate.Side, effect.Cards);
                context.ChangeLifePoints(1 - activate.Side, effect.OpponentLifeGain);
                foreach (var next in context.Commands) reservedMandatoryDrawEffects.Enqueue(next);
                return new(context.Commands);
            });
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateLifePointSpell(ActivateLifePointSpellCommand activate, IActionCommandSink followups)
        {
            if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "LP spell requires an isolated activation.");
            if (!duel.TryResolveCardTarget(activate.Source, out _, out var card))
                return new(CommandOutcome.Skipped, "LP spell occurrence gone.");
            if (!duel.CanResolveQueuedLifePointSpell(activate.Source, out var change))
                return new(CommandOutcome.Rejected, "LP spell no longer legal.");
            var context = new CommandPlan();
            context.SendToGraveyard(activate.Source);
            if (change.JointDamage)
            {
                // Resolve the two losses in emission order. Check for a
                // winner only after both commands complete their gates.
                context.ChangeLifePoints(1 - activate.Side, change.OpponentDelta, deferDuelResult: true);
                context.ChangeLifePoints(activate.Side, change.CasterDelta, deferDuelResult: true);
                queue.EnqueueBatch(context.Commands);
                queue.Enqueue(new FinishJointDamageCommand(activate.Side));
                return new(CommandOutcome.Applied);
            }
            // Existing spells retain caster-first order.
            context.ChangeLifePoints(activate.Side, change.CasterDelta);
            context.ChangeLifePoints(1 - activate.Side, change.OpponentDelta);
            queue.EnqueueBatch(context.Commands);
            return new(CommandOutcome.Applied);
        }

        private CommandResult SpendSetActivation(CardTarget target, bool toDeck = false)
        {
            if (!duel.TryResolveCardTarget(target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "Set spell occurrence gone.");
            bool fixedSpell = card.ClassCode == 22 && (LifePointSpellRules.SupportsQueued(card.Id) ||
                DrawSpellRules.SupportsQueued(card) || MonsterWipeRules.SupportsQueued(card.Id) ||
                DeckSearchSpellRules.Filter(card.Id) is not null || SpellTrapWipeRules.SupportsQueued(card.Id) ||
                SpellTrapTargetRules.SupportsQueued(card.Id) || TargetedMonsterSpellRules.Supports(card) ||
                handManipulation?.Source == target && IsHandManipulationSpell(card) || card.Id == FinalDestiny ||
                ritualSummon?.Spell == target && RitualSearchRules.IsRitualSpell(card));
            bool ownMainTrap = HasCardActivation(card) &&
                (card.ClassCode == 21 ? duel.CanActivateOwnMainTrap(target, slot) : duel.CanActivateOwnSpell(target, slot)) ||
                duel.IsRespondingCard(target);
            bool temporaryModifier = temporaryStatActivation?.Source == target &&
                TemporaryStatRules.For(card.Id)?.ClassCode == card.ClassCode;
            // A chain link stays face-up on the field until it has resolved.
            bool resolvedLink = duel.IsRespondingCard(target) && !duel.SpellFaceDown[target.Side, slot];
            if (!(fixedSpell || ownMainTrap || temporaryModifier) ||
                !duel.SpellFaceDown[target.Side, slot] && !resolvedLink ||
                duel.equipment.Any(e => e.Owner == target.Side && e.SourceZone == slot))
                return new(CommandOutcome.Rejected, "Only supported unlinked Set activations are migrated here.");
            duel.ClearSpellTrapSlot(target.Side, slot);
            if (toDeck)
            {
                // On top before the seeded shuffle, as Parasite Paracide: only then do the replays draw what the original drew.
                var deck = duel.decks[duel.OwnerOr(card, target.Side)];
                var rest = deck.ToArray(); deck.Clear(); deck.Enqueue(card); foreach (var c in rest) deck.Enqueue(c);
            }
            else duel.SendToOwnerGraveyard(target.Side, card, DuelZone.SpellTrap);
            duel.chainLinks.Remove(target);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateTargetedSpellTrap(ActivateTargetedSpellTrapCommand activate, IActionCommandSink followups)
        {
            if (wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Targeted Spell/Trap needs isolated activation.");
            if (!duel.TryResolveCardTarget(activate.Source, out _, out _) ||
                !duel.TryResolveCardTarget(activate.Target, out _, out _))
                return new(CommandOutcome.Skipped, "Source or selected occurrence gone.");
            if (!duel.TryPlanTargetedSpellTrap(activate.Source, activate.Target, out var spell, out var targets))
                return new(CommandOutcome.Rejected, "Targeted Spell/Trap no longer legal.");

            var context = new CommandPlan();
            context.SendToGraveyard(activate.Source);
            if (SpellTrapTargetRules.ReturnsToHand(spell.Id))
            {
                queue.EnqueueBatch([.. context.Commands,
                    new ReturnToHandCommand(activate.Target.Side, activate.Target),
                    .. targets.Where(t => t != activate.Target).Select(t => (DuelCommand)new DestroyCommand(t.Side, t)
                         { Cause = RemovalCause.LinkedCleanup })]);
            }
            else
            {
                queue.EnqueueBatch([.. context.Commands, .. targets.Select(t => (DuelCommand)new DestroyCommand(t.Side,t)
                    { Cause = t == activate.Target ? RemovalCause.EffectDestruction : RemovalCause.LinkedCleanup })]);
            }
            wipe = new(activate.Side, spell.Id, activate.Source, targets, monsterWipe: false)
                { PrimaryTarget = activate.Target };
            ScheduleFinish(activate.Side, followups);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateSpellTrapWipe(CardTarget source, IActionCommandSink followups)
        {
            if (wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Spell/Trap wipe requires an isolated activation.");
            if (!duel.TryResolveCardTarget(source, out _, out _))
                return new(CommandOutcome.Skipped, "Wipe source occurrence gone.");
            if (!duel.TryPlanSpellTrapWipe(source, out var spell, out var targets))
                return new(CommandOutcome.Rejected, "Spell/Trap wipe no longer legal.");

            var context = new CommandPlan();
            context.SendToGraveyard(source);
            if (SpellTrapWipeRules.ReturnsToHand(spell.Id))
                queue.EnqueueBatch([.. context.Commands, .. targets.Select(t => (DuelCommand)new ReturnToHandCommand(t.Side, t))]);
            else
            {
                foreach (var target in targets) context.Destroy(target);
                queue.EnqueueBatch(context.Commands);
            }
            wipe = new(source.Side, spell.Id, source, targets, monsterWipe: false);
            ScheduleFinish(source.Side, followups);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ActivateMonsterWipe(CardTarget source, IActionCommandSink followups, bool requireRaigeki = false)
        {
            if (wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Monster wipe requires an isolated activation.");
            if (!duel.TryResolveCardTarget(source, out _, out _))
                return new(CommandOutcome.Skipped, "Wipe source occurrence gone.");
            if (!duel.CanResolveQueuedMonsterWipe(source, out var spell, out var snapshot) ||
                (requireRaigeki && spell.Id != MonsterWipeRules.Raigeki))
                return new(CommandOutcome.Rejected, "Monster wipe no longer legal.");
            return TryReserveMonsterWipe(source, spell.Id, snapshot, queue)
                ? new(CommandOutcome.Applied)
                : new(CommandOutcome.Rejected, "Untracked occurrence or linked equipment.");
        }

        private bool TryReserveMonsterWipe(CardTarget source, ushort resourceId,
            IReadOnlyList<MonsterWipeTarget> snapshot, IActionBatchSink queue)
        {
            var targets = new List<CardTarget>();
            var context = new CommandPlan();
            context.SendToGraveyard(source);
            var plans = new Dictionary<CardTarget, DuelCommand[]>();
            foreach (var item in snapshot)
            {
                if (!duel.TryPlanRemovalLinks(item.Player, item.Zone, out var links) ||
                    !duel.TryCaptureCardTarget(item.Player, DuelZone.Monster, item.Zone, out var target))
                    return false;
                targets.Add(target);
                plans.Add(target, links);
                context.Destroy(target, links);
            }
            // Use the existing sandbox target order, not an invented visual order.
            // Each actual movement receives its own command. No spell/monster
            // movement happens in this activation producer.
            queue.EnqueueBatch(context.Commands);
            foreach (var pair in plans) plannedLinks.Add(pair.Key, pair.Value);
            wipe = new(source.Side, resourceId, source, targets);
            ScheduleFinish(source.Side, queue);
            return true;
        }

        private static CardTarget[] Tributes(PrepareNormalPlacementCommand command) =>
            new CardTarget?[] { command.FirstTribute, command.SecondTribute }
                .OfType<CardTarget>().Concat(command.MoreTributes).ToArray();

        private bool CanPlaceSpecial(PrepareNormalPlacementCommand prepare, Card card) =>
            duel.ActivePlayer == prepare.Side && duel.Phase == DuelPhase.Main && !prepare.FaceDown &&
            duel.HandSpecialSummonAllowed(prepare.Side, card);

        // The Special Summon that ends a reserved hand placement with paid Tributes (Toons).
        private bool IsPaidHandSpecialSummon(SpecialSummonCommand summon) =>
            placement is { Special: true } special && special.Source == summon.Source && special.Slot == summon.Slot &&
            !summon.FaceDownDefense && summon.FaceUpDefense == special.Defense && paidTributes.SetEquals(Tributes(special));

        private bool CanPlace(int side, Card card, bool faceDown = false) =>
            duel.ActivePlayer == side && duel.Phase == DuelPhase.Main && !duel.summoned && !duel.SummonsLocked(side, null, faceDown) &&
            card.IsMonster && !NormalSummonRules.RequiresSpecialSummon(card);

        private CommandResult PreparePlacement(PrepareNormalPlacementCommand prepare, IActionCommandSink followups)
        {
            if (placement is not null || wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 } queue)
                return new(CommandOutcome.Rejected, "Normal placement requires an isolated batch.");
            if (!duel.TryResolveCardTarget(prepare.Source, out _, out var card))
                return new(CommandOutcome.Skipped, "Hand occurrence gone.");
            var targets = Tributes(prepare);
            if (!(prepare.Special ? CanPlaceSpecial(prepare, card) : CanPlace(prepare.Side, card, prepare.FaceDown)) ||
                targets.Length != duel.NormalTributesFor(prepare.Side, card) ||
                targets.Distinct().Count() != targets.Length || !duel.NamedTributesMatch(card, targets))
                return new(CommandOutcome.Rejected, "Illegal normal placement or tribute count.");
            var slots = new List<int>();
            var plans = new Dictionary<CardTarget, DuelCommand[]>();
            var batch = new List<DuelCommand>();
            foreach (var target in targets)
            {
                if (!duel.TryResolveCardTarget(target, out int slot, out _) ||
                    !duel.TryPlanRemovalLinks(target.Side, slot, out var links))
                    return new(CommandOutcome.Rejected, "Tribute no longer eligible.");
                slots.Add(slot);
                plans.Add(target, links);
                batch.Add(new TributeCommand(target.Side, target));
                batch.AddRange(links);
            }
            if (duel.Monsters[prepare.Side, prepare.Slot] is not null && !slots.Contains(prepare.Slot) || duel.ZoneBlocked(prepare.Side, prepare.Slot))
                return new(CommandOutcome.Rejected, "Destination occupied.");
            DuelCommand move = prepare.Special
                ? new SpecialSummonCommand(prepare.Side, prepare.Source, prepare.Slot, FaceUpDefense: prepare.Defense)
                : prepare.FaceDown
                ? new SetCommand(prepare.Side, prepare.Source, DuelZone.Monster, prepare.Slot)
                : new SummonCommand(prepare.Side, prepare.Source, prepare.Slot) { Defense = prepare.Defense };
            queue.EnqueueBatch(batch.Append(move));
            foreach (var pair in plans) plannedLinks.Add(pair.Key, pair.Value);
            placement = prepare;
            paidTributes.Clear();
            return new(CommandOutcome.Applied);
        }

        private CommandResult PayTribute(TributeCommand tribute)
        {
            bool isRitual = ritualSummon is { } ritual && ritualSpellSpent && ritual.Materials.Contains(tribute.Target);
            bool isNormal = placement is { } normal && Tributes(normal).Contains(tribute.Target);
            if (!(isNormal || isRitual) || paidTributes.Contains(tribute.Target))
                return new(CommandOutcome.Rejected, "No matching unpaid tribute.");
            if (tribute.Target.Zone == DuelZone.Hand)
            {
                var result = SendHandToGraveyard(tribute.Target, discard: false);
                if (result.Outcome != CommandOutcome.Applied)
                    throw new InvalidOperationException("Reserved hand tribute changed during Ritual Summon.");
                paidTributes.Add(tribute.Target);
                return result;
            }
            if (!duel.TryResolveCardTarget(tribute.Target, out int slot, out _) ||
                !duel.TryPlanRemovalLinks(tribute.Side, slot, out var links) ||
                !plannedLinks.Remove(tribute.Target, out var expected) || !links.SequenceEqual(expected))
            {
                // External mutation during a reserved batch is unsupported.
                // Fault rather than allow a partially paid summon to proceed.
                throw new InvalidOperationException("Reserved tribute changed during placement.");
            }
            duel.deferringFieldRemovalTriggers = true;
            try { duel.RemoveMonster(tribute.Side, slot, isTribute: true, queueLinkedConsequences: true,
                removalCause: isRitual ? RemovalCause.RitualMaterial : RemovalCause.Tribute); }
            finally { duel.deferringFieldRemovalTriggers = false; }
            paidTributes.Add(tribute.Target);
            return new(CommandOutcome.Applied);
        }

        private CommandResult PlaceMonster(CardTarget source, int slot, bool faceDown, IActionCommandSink followups,
            bool defense = false)
        {
            if (placement is { } current && (current.Source != source || current.Slot != slot ||
                current.FaceDown != faceDown || !paidTributes.SetEquals(Tributes(current))))
                throw new InvalidOperationException("Reserved normal placement does not match paid costs.");
            if (!duel.TryResolveCardTarget(source, out int index, out var card) ||
                !CanPlace(source.Side, card, faceDown) || duel.Monsters[source.Side, slot] is not null || duel.ZoneBlocked(source.Side, slot) ||
                duel.NormalTributesFor(source.Side, card) != paidTributes.Count)
            {
                if (placement is not null)
                    throw new InvalidOperationException("Reserved normal placement invalidated after admission.");
                return new(CommandOutcome.Rejected, "Illegal placement or unpaid cost.");
            }
            // Direct, unprepared commands may only place level 1–4 monsters.
            // A response/choice is opened on a later pass, after the summon gate.
            var observation = new PlacementObservation(source, card.Id, index, DuelZone.Monster,
                slot, faceDown, faceDown || defense, paidTributes.Count, TributeWaived: Duel.NormalTributes(card) > 0 && paidTributes.Count == 0);
            duel.CommitNormalPlacement(index, source.Side, slot, faceDown, defense);
            // A summon that waived its Tribute is an inherent Special Summon: the turn's Normal Summon stays available (relinquished 598-618).
            if (observation.TributeWaived) duel.summoned = false;
            placement = null;
            paidTributes.Clear();
            var target = source with { Zone = DuelZone.Monster };
            followups.ScheduleContinuation(_ => new([new FinishNormalPlacementCommand(source.Side, target, faceDown)]));
            return new(CommandOutcome.Applied) { Placement = observation };
        }

        private CommandResult FinishPlacement(FinishNormalPlacementCommand finish, IActionCommandSink followups)
        {
            if (!duel.TryResolveCardTarget(finish.Target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "Placed occurrence gone.");
            string message = "";
            duel.FinishNormalPlacement(finish.Side, slot, finish.FaceDown, ref message);
            if (!finish.FaceDown && NormalSummonRules.DestroysAfterNormalSummon(card))
            {
                // Summon responses first; then the monster destroys itself if still there.
                duel.OfferRaisedEvents(followups);
                var summoned = finish.Target;
                followups.ScheduleContinuation(next => !duel.GameOver && duel.TryResolveCardTarget(summoned, out _, out _)
                    ? new([new DestroyCommand(finish.Side, summoned)]) : new([]));
            }
            return new(CommandOutcome.Applied, message);
        }

        private CommandResult SetSpellTrap(SetCommand set)
        {
            if (!duel.TryResolveCardTarget(set.Source, out int index, out var card))
                return new(CommandOutcome.Skipped, "Hand occurrence gone.");
            if (!set.ByCardEffect && (duel.ActivePlayer != set.Side || duel.Phase != DuelPhase.Main) ||
                card.ClassCode is not (21 or 22 or 23) || DestinyBoardRules.IsMessage(card.Id))
                return new(CommandOutcome.Rejected, "Illegal Spell/Trap Set.");
            bool field = FieldSpellRules.Supports(card.Id);
            if (field)
            {
                if (set.Destination != DuelZone.FieldSpell || duel.FieldSpells[set.Side] is not null)
                    return new(CommandOutcome.Rejected, "Invalid Field Spell destination.");
                // The dedicated FIELD slot is separate from the five S/T slots.
            }
            else
            {
                if (set.Destination != DuelZone.SpellTrap || duel.Spells[set.Side, set.Slot] is not null)
                    return new(CommandOutcome.Rejected, "Invalid Spell/Trap destination.");
            }
            duel.CommitSpellTrapSet(set.Side, index, set.Destination, set.Slot);
            return new(CommandOutcome.Applied) { Placement = new(set.Source, card.Id, index,
                set.Destination, set.Slot, true, false, 0) };
        }

        private CommandResult MovePosition(CardTarget target, bool flip, bool? defense, IActionCommandSink followups)
        {
            if (placement is not null || wipe is not null || finishScheduled ||
                followups is not IActionBatchSink { PendingCount: 0 })
                return new(CommandOutcome.Rejected, "Position change requires an isolated action.");
            if (!duel.TryResolveCardTarget(target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "Monster occurrence gone.");
            int side = target.Side;
            if (side != duel.ActivePlayer || duel.Phase != DuelPhase.Main || duel.IsManualPositionLocked(side, slot, card) ||
                duel.MonsterFaceDown[side, slot] != flip ||
                (!flip && defense != !duel.DefensePosition[side, slot]))
                return new(CommandOutcome.Rejected, "Illegal position change.");
            var change = duel.CommitManualPosition(side, slot);
            followups.ScheduleContinuation(_ => new([new ResolvePositionCommand(side, target,
                change.WasFaceDown, change.WasInDefense)]));
            return new(CommandOutcome.Applied);
        }

        private CommandResult ResolvePosition(ResolvePositionCommand position, IActionCommandSink followups)
        {
            if (!duel.TryResolveCardTarget(position.Target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "Position occurrence gone.");
            int side = position.Side;
            var change = new DuelMonsterPositionChange(side, slot, card, position.WasFaceDown,
                position.WasInDefense, duel.MonsterFaceDown[side, slot], duel.DefensePosition[side, slot]);
            // 005AC990 stage 2: a face-up Goblin Fan is shown and the monster is destroyed; the summon ends there.
            if (change.FlipSummoned && duel.FlipSummonDestroyer(side, slot) is { } fan)
            {
                followups.Enqueue(new ShowCardEffectCommand(fan.Side, fan));
                followups.Enqueue(new DestroyCommand(side, position.Target));
                return new(CommandOutcome.Applied, "Flip Summon: destroyed at once.");
            }
            if (!change.FlipSummoned || duel.FlipEffectsNegated || CardRegistry.For(card.Id) is not FlipMonster flipper)
            {
                duel.FinishManualPosition(change, out var message);
                return new(CommandOutcome.Applied, message);
            }
            // The summon response window (e.g. Trap Hole) comes first. The FLIP effect is chain link 1 and still
            // resolves when the response destroyed its monster (esgota-cartas-2 records 53-65: Torrential Tribute
            // resolves as link 2, then Needle Worm's FLIP still discards 5 cards).
            System.Collections.Generic.IEnumerator<EffectStep> steps = flipper.OnFlip(duel.FieldContext(card, side, slot)).GetEnumerator();
            duel.FinishManualPosition(change, out var flipMessage);
            var flipped = position.Target;
            ActionContinuationStep ResolveEffect() => duel.GameOver || duel.FlipEffectsNegated ||
                duel.TryResolveCardTarget(flipped, out int at, out _) && duel.MonsterFaceDown[flipped.Side, at]
                    ? new([]) : duel.RunSteps(card, steps);
            // The targets a FLIP picks are chosen when it is declared, before the response window (esgota-cartas 358-364: Tornado Bird's two 008
            // come before Chain Destruction is offered). The window opens once those picks are answered.
            bool hasStep = steps.MoveNext();
            if (hasStep && steps.Current.AtActivation)
            {
                var declaration = new Duel.ActivationSteps(steps);
                var held = duel.HoldRaisedEvents();
                followups.ScheduleContinuation(_ => duel.RunSteps(card, declaration, () =>
                {
                    steps = declaration.Rest;
                    return new([new OfferRaisedEventsCommand(side, _ => ResolveEffect(), held)]);
                }));
                return new(CommandOutcome.Applied, flipMessage);
            }
            // The first step was read and is not a declaration: put it back.
            if (hasStep) steps = Duel.PrependStep(steps.Current, steps);
            duel.OfferRaisedEvents(followups);
            followups.ScheduleContinuation(next => ResolveEffect());
            return new(CommandOutcome.Applied, flipMessage);
        }

        // A card class's ReturnToDeck step; its equipment links were planned with it.
        private CommandResult ReturnMonsterToDeck(CardTarget target, bool toOpponentDeck = false)
        {
            if (!duel.TryResolveCardTarget(target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "The monster is no longer on the field.");
            duel.ClearMonsterSlot(target.Side, slot, removeEquipment: false);
            int owner = toOpponentDeck ? 1 - target.Side : duel.OwnerOr(card, target.Side);
            if (FusionRules.IsFusionMonster(card)) duel.fusionDecks[owner].Add(card);
            else // A monster returned to a Deck goes in at the top before the seeded shuffle (Parasite Paracide: jam replay 841; Morphing Jar #2: esgota-cartas-2 428-469)
            {
                var rest = duel.decks[owner].ToArray(); duel.decks[owner].Clear(); duel.decks[owner].Enqueue(card);
                foreach (var c in rest) duel.decks[owner].Enqueue(c);
            }
            return new(CommandOutcome.Applied);
        }




        private CommandResult PrepareGraveyardBanishSummon(PrepareGraveyardBanishSummonCommand prepare, IActionCommandSink followups)
        {
            var cost = new CardTarget?[] { prepare.First, prepare.Second, prepare.Third }.OfType<CardTarget>().ToArray();
            if (banishSummon is not null || followups is not IActionBatchSink { PendingCount: 0 } queue ||
                !duel.TryPlanGraveyardBanishSummon(prepare.Source, prepare.Slot, cost))
                return new(CommandOutcome.Rejected, "Inherent summon source, cost or destination changed.");
            banishSummon = prepare;
            banishSummonCosts.Clear();
            foreach (var target in cost) banishSummonCosts.Enqueue(target);
            banishSummonPaid = 0;
            queue.EnqueueBatch(cost.Select(t => new BanishCommand(prepare.Side,t)));
            queue.ScheduleContinuation(_ =>
            {
                var finish = new FinishGraveyardBanishSummonCommand(prepare.Side);
                return new(banishSummonPaid == cost.Length
                    ? [new SpecialSummonCommand(prepare.Side,prepare.Source,prepare.Slot,false,prepare.Defense), finish]
                    : [finish]);
            });
            return new(CommandOutcome.Applied);
        }

        private CommandResult FinishGraveyardBanishSummon(int side)
        {
            if (banishSummon is not { } current || current.Side != side)
                return new(CommandOutcome.Rejected, "No reserved inherent summon.");
            banishSummon = null;
            banishSummonCosts.Clear();
            banishSummonPaid = 0;
            return new(CommandOutcome.Applied);
        }

        private CommandResult BanishFromSource(CardTarget target)
        {
            if (!duel.TryResolveCardTarget(target, out int index, out var card))
                return new(CommandOutcome.Skipped, "Banishment occurrence gone.");
            if (target.Zone is not (DuelZone.Deck or DuelZone.Hand or DuelZone.Graveyard))
                return new(CommandOutcome.Rejected, "Unsupported banishment zone.");
            if (banishSummon is not null && (!banishSummonCosts.TryPeek(out var expectedCost) || expectedCost != target))
                return new(CommandOutcome.Rejected, "Unexpected inherent summon cost occurrence.");
            if (target.Zone == DuelZone.Deck)
            {
                var remaining = duel.decks[target.Side].Where((_, i) => i != index).ToArray();
                duel.decks[target.Side].Clear();
                foreach (var kept in remaining) duel.decks[target.Side].Enqueue(kept);
            }
            else if (target.Zone == DuelZone.Graveyard) duel.graves[target.Side].RemoveAt(index);
            else duel.hands[target.Side].RemoveAt(index);
            duel.banished[target.Side].Add(card);
            if (banishSummon is not null)
            {
                banishSummonCosts.Dequeue();
                banishSummonPaid++;
            }
            // Observe the committed destination, without turning it into a
            // destruction/discard event. No private hand/deck identity escapes.
            duel.CardBanished?.Invoke(new(target.Side,target.Zone,
                target.Zone==DuelZone.Graveyard ? card : null));
            return new(CommandOutcome.Applied);
        }



        private CommandResult ReturnQueuedSpellTrap(CardTarget target)
        {
            if (wipe is not { MonsterWipe: false, SourceSpent: true } current ||
                !current.Targets.Contains(target))
            {
                // A card class's ReturnSpellTrapToHand step (no Destiny Board cascade).
                if (!duel.TryResolveCardTarget(target, out int ownSlot, out var own))
                    return new(CommandOutcome.Skipped, "Spell/Trap occurrence gone.");
                if (!duel.SpellTrapRemovalLinkMatches(target.Side, target.Zone, ownSlot, own))
                    return new(CommandOutcome.Rejected, "Spell/Trap link changed.");
                duel.ReturnSpellTrapCardToOwnerHand(target.Side, target.Zone == DuelZone.FieldSpell ? SpellTrapTargetRules.FieldZone : ownSlot);
                return new(CommandOutcome.Applied);
            }
            bool massReturn = SpellTrapWipeRules.ReturnsToHand(current.ResourceId);
            bool singleReturn = SpellTrapTargetRules.ReturnsToHand(current.ResourceId) &&
                current.PrimaryTarget == target && SpellTrapTargetRules.AcceptsSide(current.ResourceId, current.Caster, target.Side);
            if (!massReturn && !singleReturn)
                return new(CommandOutcome.Rejected, "Not a reserved return target.");
            if (!duel.TryResolveCardTarget(target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "Spell/Trap occurrence gone.");
            int zone = target.Zone == DuelZone.FieldSpell ? SpellTrapTargetRules.FieldZone : slot;
            if (card.ClassCode is not (21 or 22) || !duel.SpellTrapRemovalLinkMatches(target.Side, target.Zone, slot, card))
                return new(CommandOutcome.Rejected, "Spell/Trap return no longer eligible.");
            if (card.Id == DestinyBoardRules.BoardResourceId && !duel.IsSpellTrapFaceDown(target.Side, zone) &&
                DestinyBoardRules.HasActiveBoard(target.Side, duel.Spells, duel.SpellFaceDown))
                current.BoardReturned.Add(target.Side);
            duel.ReturnSpellTrapCardToOwnerHand(target.Side, zone);
            if (singleReturn) current.PrimaryReturned = true;
            current.Targets.Remove(target);
            return new(CommandOutcome.Applied);
        }









        private CommandResult SendBanishedCardToGraveyard(CardTarget target)
        {
            if (!duel.TryResolveCardTarget(target, out int index, out var card))
                return new(CommandOutcome.Skipped, "Removed-from-play occurrence gone.");
            duel.banished[target.Side].RemoveAt(index);
            duel.SendToOwnerGraveyard(target.Side, card, DuelZone.Banished);
            return new(CommandOutcome.Applied);
        }

        private CommandResult SendDeckCardToGraveyard(CardTarget target)
        {
            if (!duel.TryResolveCardTarget(target, out int index, out var card))
                return new(CommandOutcome.Skipped, "Deck occurrence gone.");
            var remaining = duel.decks[target.Side].Where((_, i) => i != index).ToArray();
            duel.decks[target.Side].Clear();
            foreach (var kept in remaining) duel.decks[target.Side].Enqueue(kept);
            duel.SendToOwnerGraveyard(target.Side, card, DuelZone.Deck);
            return new(CommandOutcome.Applied);
        }




        private CommandResult SendHandToGraveyard(CardTarget target, bool discard, bool byHandLimit = false)
        {
            if (!duel.TryResolveCardTarget(target, out int index, out var card))
                return new(CommandOutcome.Skipped, "Hand occurrence is no longer present.");
            duel.hands[target.Side].RemoveAt(index);
            duel.SendToOwnerGraveyard(target.Side, card, DuelZone.Hand, discard, byHandLimit);
            // Match legacy activation (no discard notification for a spent Spell).
            if (discard) duel.HandTransferred?.Invoke(new(target.Side, index, card, FromDeck: false));
            return new(CommandOutcome.Applied);
        }

        private CommandResult ResolveDeckSearch(ResolveDeckSearchCommand answer, IActionCommandSink followups)
        {
            if (reservedDeckSearchOwner is not null || followups is not IActionBatchSink { PendingCount: 0 } queue ||
                !duel.TryPlanQueuedDeckSearch(answer.Request, answer.Target))
                return new(CommandOutcome.Rejected, "Deck search request or target changed.");

            ReserveDeckTransfer(answer.Side, answer.Target is { } chosen
                ? [new MoveToHandCommand(answer.Side, chosen)] : [], queue);
            return new(CommandOutcome.Applied);
        }



        private void ReserveDeckTransfer(int side, IReadOnlyList<DuelCommand> movements, IActionBatchSink queue)
        {
            duel.PendingCardSelection = null;
            duel.selectedBatchIndices.Clear();
            reservedDeckSearchOwner = side;
            reservedDeckSearch.Clear();
            foreach (var movement in movements)
                reservedDeckSearch.Add(movement switch
                {
                    MoveToHandCommand toHand => toHand.Source,
                    SpecialSummonCommand summon => summon.Source,
                    _ => throw new InvalidOperationException("Unsupported deck transfer.")
                });
            deckSearchMoved = false;
            if (movements.Count != 0) queue.EnqueueBatch(movements);
            // Exactly one shuffle after the complete reserved batch if at
            // least one transfer succeeded; none on decline or total failure.
            queue.ScheduleContinuation(_ => new(deckSearchMoved
                ? [new ShuffleDeckCommand(side), new FinishDeckSearchCommand(side)]
                : [new FinishDeckSearchCommand(side)]));
        }

        private CommandResult SpecialSummonFromSource(SpecialSummonCommand summon)
        {
            if (!duel.TryResolveCardTarget(summon.Source, out int index, out var card))
                return new(CommandOutcome.Skipped, "Special Summon source occurrence gone.");
            if (duel.SpecialSummonsLocked(summon.Side))
                return new(CommandOutcome.Skipped, "Summons are locked for this side.");
            if (!card.IsMonster || NormalSummonRules.IsFlipOnlySummon(card) ||
                duel.Monsters[summon.Side, summon.Slot] is not null || duel.ZoneBlocked(summon.Side, summon.Slot))
                return new(CommandOutcome.Rejected, "Special Summon requires a monster and a free slot.");
            if (summon.Source.Zone == DuelZone.Hand)
            {
                bool paidInherentSummon = banishSummon is { } paidSummon && paidSummon.Source == summon.Source &&
                    paidSummon.Slot == summon.Slot && paidSummon.Defense == summon.FaceUpDefense &&
                    banishSummonPaid == GraveyardBanishSummonRules.QueuedRequiredCount(card) && banishSummonCosts.Count == 0;
                bool paidHandSummon = IsPaidHandSpecialSummon(summon);
                // A card effect may summon from the hand face-down (Major Riot); the paid procedures are face-up only.
                if (summon.FaceDownDefense && !summon.ByCardEffect ||
                    !(summon.ByCardEffect || paidInherentSummon || IsPaidRitualSummon(summon) || paidHandSummon))
                    return new(CommandOutcome.Rejected, "Hand Special Summon requires the reserved fully paid procedure.");
                duel.hands[summon.Side].RemoveAt(index);
                if (paidHandSummon) { placement = null; paidTributes.Clear(); }
            }
            else if (summon.Source.Zone == DuelZone.Graveyard)
                duel.graves[summon.Source.Side].RemoveAt(index);
            else if (summon.Source.Zone == DuelZone.Deck)
            {
                Card[] remaining = duel.decks[summon.Side].Where((_, i) => i != index).ToArray();
                duel.decks[summon.Side].Clear();
                foreach (var other in remaining) duel.decks[summon.Side].Enqueue(other);
            }
            else if (summon.Source.Zone == DuelZone.FusionDeck && summon.ByCardEffect)
                duel.fusionDecks[summon.Source.Side].RemoveAt(index); // Cyber-Stein: the Fusion Monster is Special Summoned without materials
            else return new(CommandOutcome.Rejected, "Unsupported Special Summon source.");

            // Position is supplied by the admitted effect. No generic summon response is introduced here.
            duel.PlaceSelectedMonster(summon.Side, summon.Slot, card, summon.FaceDownDefense, summon.FaceUpDefense,
                from: summon.Source.Zone switch
                {
                    DuelZone.Hand => Joey.Cards.CardZone.Hand,
                    DuelZone.Graveyard => Joey.Cards.CardZone.Graveyard,
                    DuelZone.FusionDeck => (Joey.Cards.CardZone?)null,
                    _ => Joey.Cards.CardZone.Deck,
                });
            if (reservedDeckSearch.Contains(summon.Source)) deckSearchMoved = true;
            return new(CommandOutcome.Applied);
        }

        private CommandResult ShuffleFaceDownMonsters(int side)
        {
            var zones = Enumerable.Range(0, 5).Where(z => duel.Monsters[side, z] is not null && duel.MonsterFaceDown[side, z]).ToArray();
            if (zones.Length < 2) return new(CommandOutcome.Skipped, "Fewer than two face-down monsters.");
            // Every per-zone fact travels with its monster; all of them are face-down here.
            var moving = zones.Select(z => (Card: duel.Monsters[side, z]!, Defense: duel.DefensePosition[side, z],
                Flipped: duel.MonsterWasFlipped[side, z], Turn: duel.MonsterSummonTurn[side, z],
                Changed: duel.changedPosition[side, z], Attacks: duel.attackDeclarations[side, z])).ToArray();
            Duel.ShuffleLikeNative(moving, duel.NextShuffleSeed());
            for (int i = 0; i < zones.Length; i++)
            {
                int z = zones[i];
                duel.Monsters[side, z] = moving[i].Card;
                duel.DefensePosition[side, z] = moving[i].Defense;
                duel.MonsterWasFlipped[side, z] = moving[i].Flipped;
                duel.MonsterSummonTurn[side, z] = moving[i].Turn;
                duel.changedPosition[side, z] = moving[i].Changed;
                duel.attackDeclarations[side, z] = moving[i].Attacks;
            }
            duel.FieldShuffled?.Invoke(side);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ShuffleHand(int side)
        {
            Card[] cards = duel.hands[side].ToArray();
            Duel.ShuffleLikeNative(cards, duel.NextShuffleSeed());
            duel.hands[side].Clear();
            duel.hands[side].AddRange(cards);
            duel.HandShuffled?.Invoke(side);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ShuffleDeck(int side)
        {
            Card[] cards = duel.decks[side].ToArray();
            Duel.ShuffleLikeNative(cards, duel.NextShuffleSeed());
            duel.decks[side].Clear();
            foreach (var card in cards) duel.decks[side].Enqueue(card);
            duel.DeckShuffled?.Invoke(side);
            return new(CommandOutcome.Applied);
        }

        private CommandResult FinishDeckSearch(int side)
        {
            if (reservedDeckSearchOwner != side)
                return new(CommandOutcome.Rejected, "No matching deck search to finalize.");
            reservedDeckSearchOwner = null;
            reservedDeckSearch.Clear();
            deckSearchMoved = false;
            return new(CommandOutcome.Applied);
        }


        private CommandResult MoveSelectedCardToHand(CardTarget source)
        {
            if (!duel.TryResolveCardTarget(source, out int index, out var card))
                return new(CommandOutcome.Skipped, "Selected occurrence gone.");
            if (source.Zone == DuelZone.Graveyard)
                duel.graves[source.Side].RemoveAt(index);
            else if (source.Zone == DuelZone.Deck)
            {
                Card[] remaining = duel.decks[source.Side].Where((_, i) => i != index).ToArray();
                duel.decks[source.Side].Clear();
                foreach (var other in remaining) duel.decks[source.Side].Enqueue(other);
            }
            else return new(CommandOutcome.Rejected, "Unsupported source zone.");
            duel.hands[source.Side].Add(card);
            if (reservedDeckSearch.Contains(source)) deckSearchMoved = true;
            // Recovery is not a draw; do not emit the deck-draw event.
            duel.CheckExodia(source.Side);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ApplyFlipPositionChange(ChangePositionByFlipCommand command)
        {
            if (!duel.TryResolveCardTarget(command.Target, out int slot, out _) ||
                duel.MonsterFaceDown[command.Side, slot] || duel.DefensePosition[command.Side, slot] == command.Defense)
                return new(CommandOutcome.Skipped, "FLIP position target is no longer eligible.");

            var change = duel.CommitManualPosition(command.Side, slot, countsAsManualChange: false);
            if (command.FromPositionSpell)
                duel.FinishManualPosition(change, out _);
            if (command.LocksForTurn) duel.changedPosition[command.Side, slot] = true;
            return new(CommandOutcome.Applied);
        }

        private CommandResult ReturnQueuedMonster(CardTarget target, IActionCommandSink followups)
        {
            if (!duel.TryResolveCardTarget(target, out int slot, out _))
            {
                if (plannedLinks.ContainsKey(target))
                    throw new InvalidOperationException("Reserved return occurrence changed.");
                return new(CommandOutcome.Skipped, "Monster occurrence gone.");
            }
            if (duel.IsMarkedForBattleDestruction(target.Side, slot))
                return new(CommandOutcome.Rejected, "Battle-destroyed monsters cannot return.");
            if (!duel.TryPlanRemovalLinks(target.Side, slot, out var links, toGraveyard: false))
                return new(CommandOutcome.Rejected, "Untracked linked equipment.");
            if (plannedLinks.Remove(target, out var expected))
            {
                if (!links.SequenceEqual(expected))
                    throw new InvalidOperationException("Reserved return links changed.");
            }
            else if (links.Length > 0)
            {
                if (followups is not IActionBatchSink { PendingCount: 0 } queue || finishScheduled)
                    return new(CommandOutcome.Rejected, "Linked return requires isolated action.");
                queue.EnqueueBatch(links);
                linkedRemovalBatch = true;
            }

            // Reuse the single-occurrence legacy movement (including Fusion
            // Deck replacement). Linked equipment is handled separately.
            duel.ReturnMonsterToHand(target.Side, slot, removeEquipment: false);
            ScheduleFinish(target.Side, followups);
            return new(CommandOutcome.Applied);
        }

        private CommandResult ReturnMonsterControl(ReturnMonsterControlCommand command, IActionCommandSink followups)
        {
            if (!duel.queuedEndTurn || duel.Phase != DuelPhase.End ||
                command.Side != duel.ActivePlayer || command.ExpectedTurn != duel.Turn ||
                !duel.TryResolveCardTarget(command.Source, out _, out var card) ||
                duel.Modifier<ControlReturnModifier>(card) is not { } pending ||
                pending.Controller != command.Source.Side || pending.Turn != command.ExpectedTurn)
                return new(CommandOutcome.Skipped, "No matching End Phase control return.");

            // A full destination destroys the monster through the normal removal path.
            var result = duel.FreeControlSlot(pending.RestoreSide) < 0
                ? DestroyMonster(command.Source, followups)
                : duel.TransferControl(new(command.Side, command.Source, pending.RestoreSide));
            if (result.Outcome == CommandOutcome.Applied)
                followups.ScheduleContinuation(_ => new([duel.PlanQueuedEndResolution(command.Side, command.ExpectedTurn)]));
            return result;
        }

        private CommandResult EndPhaseDestroy(EndPhaseDestroyCommand command, IActionCommandSink followups)
        {
            if (!duel.queuedEndTurn || duel.Phase != DuelPhase.End ||
                command.Side != duel.ActivePlayer || command.ExpectedTurn != duel.Turn ||
                !duel.TryResolveCardTarget(command.Target, out _, out var card) ||
                duel.Modifier<EndPhaseDestructionModifier>(card) is not { } due || due.Turn != command.ExpectedTurn)
                return new(CommandOutcome.Skipped, "No matching End Phase destruction.");
            duel.RemoveModifiers(modifier => modifier is EndPhaseDestructionModifier, card);
            var result = DestroyMonster(command.Target, followups);
            if (result.Outcome == CommandOutcome.Applied)
                followups.ScheduleContinuation(_ => new([duel.PlanQueuedEndResolution(command.Side, command.ExpectedTurn)]));
            return result;
        }

        private CommandResult DestroyMonster(CardTarget target, IActionCommandSink followups,
            RemovalCause cause = RemovalCause.EffectDestruction, bool banish = false)
        {
            if (!duel.TryResolveCardTarget(target, out int slot, out _))
            {
                if (plannedLinks.ContainsKey(target))
                    throw new InvalidOperationException("Reserved removal occurrence changed.");
                return new(CommandOutcome.Skipped, "Monster occurrence is no longer present.");
            }
            if (!duel.TryPlanRemovalLinks(target.Side, slot, out var links))
                return new(CommandOutcome.Rejected, "Untracked linked equipment.");
            if (plannedLinks.Remove(target, out var expected))
            {
                if (!links.SequenceEqual(expected))
                    throw new InvalidOperationException("Reserved removal links changed.");
            }
            else if (links.Length > 0)
            {
                // A standalone destroy must reserve the whole linked sequence;
                // never splice it ahead of an already admitted FIFO tail.
                if (followups is not IActionBatchSink { PendingCount: 0 } queue)
                    return new(CommandOutcome.Rejected, "Linked destruction requires an isolated action.");
                queue.EnqueueBatch(links);
                linkedRemovalBatch = true;
            }
            bool hidden = duel.MonsterFaceDown[target.Side, slot];
            duel.deferringFieldRemovalTriggers = true;
            try { duel.RemoveMonster(target.Side, slot, queueLinkedConsequences: true,
                removalCause: cause, banish: banish); }
            finally { duel.deferringFieldRemovalTriggers = false; }
            if (wipe is { } current && current.Targets.Remove(target))
            {
                current.Counts[target.Side]++;
                if (hidden) current.FaceDown++;
            }
            ScheduleFinish(target.Side, followups);
            return new(CommandOutcome.Applied);
        }

        private CommandResult DestroyQueuedSpellTrap(CardTarget target,
            RemovalCause cause = RemovalCause.LinkedCleanup, bool banish = false)
        {
            bool reserved = wipe is { MonsterWipe: false, SourceSpent: true } current &&
                current.Targets.Contains(target);
            if (!duel.TryResolveCardTarget(target, out int slot, out var card))
                return new(CommandOutcome.Skipped, "Spell/Trap occurrence gone.");

            if (reserved && wipe is { PrimaryTarget: { } primary } targeted)
            {
                int zone = target.Zone == DuelZone.FieldSpell ? SpellTrapTargetRules.FieldZone : slot;
                if (target == primary)
                {
                    if (SpellTrapTargetRules.ReturnsToHand(targeted.ResourceId) ||
                        !SpellTrapTargetRules.Accepts(targeted.ResourceId, card,
                        duel.IsSpellTrapFaceDown(target.Side, zone)))
                        return new(CommandOutcome.Skipped, "Selected target no longer satisfies the effect.");
                }
                else if (!(targeted.PrimaryDestroyed || targeted.PrimaryReturned) ||
                    duel.IsSpellTrapFaceDown(target.Side, zone) || !IsDestinyBoardPiece(card))
                    return new(CommandOutcome.Skipped, "No qualifying Destiny Board cascade.");
            }

            // Outside a reserved wipe: a linked equipment or a card class's DestroySpellTrap step.
            // Limitation: no Destiny Board cascade for a standalone destruction.
            if (!duel.SpellTrapRemovalLinkMatches(target.Side, target.Zone, slot, card))
                return new(CommandOutcome.Rejected, "Spell/Trap link changed.");

            // This low-level helper moves a single occurrence and removes its
            // equipment link. It does not run the bulk Destiny Board resolver.
            int removedZone = target.Zone == DuelZone.FieldSpell ? SpellTrapTargetRules.FieldZone : slot;
            bool wasHidden = duel.IsSpellTrapFaceDown(target.Side, removedZone);
            // Primary selected targets and direct wipes are effect destruction.
            // Do not synthesize Break for dependent equipment/Board cleanup.
            bool directEffect = cause == RemovalCause.EffectDestruction && (!reserved || wipe is { } removal &&
                (removal.PrimaryTarget is null || removal.PrimaryTarget == target) &&
                (removal.FlipPair is not { } directPair || directPair.Contains(target)));
            duel.DestroySpellTrapCard(target.Side, removedZone, banish);
            if (directEffect)
                duel.SpellTrapDestroyed?.Invoke(new(target.Side, removedZone, card, wasHidden));
            if (reserved)
            {
                wipe!.Targets.Remove(target);
                if (wipe.PrimaryTarget == target) wipe.PrimaryDestroyed = true;
            }
            return new(CommandOutcome.Applied);
        }

        private void ScheduleFinish(int side, IActionCommandSink followups)
        {
            if (finishScheduled) return;
            finishScheduled = true;
            // This continuation proposes a command, without mutating state.
            // It runs only after the FIFO and its last presentation gate drain.
            followups.ScheduleContinuation(_ => new([new FinishFieldRemovalCommand(side)]));
        }

        private CommandResult FinishRemoval(IActionCommandSink followups)
        {
            if (!finishScheduled) return new(CommandOutcome.Rejected, "No field removal to finalize.");
            finishScheduled = false;
            linkedRemovalBatch = false;
            plannedLinks.Clear();
            if (wipe is { } current)
            {
                if (current.SourceSpent)
                {
                    if (current.MonsterWipe)
                        duel.LastMonsterWipe = new(current.ResourceId, current.Caster,
                            current.Counts[0], current.Counts[1], current.FaceDown);
                }
                wipe = null;
            }
            return new(CommandOutcome.Applied);
        }
    }
}
