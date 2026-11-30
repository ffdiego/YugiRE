using Joey.Cards;
namespace Joey.Core;

public enum CpuStepStatus { Acted, WaitingForOpponent, GameOver, Blocked }
public enum CpuAction { None, Draw, Summon, Set, Spell, Equip, Position, BeginBattle, Attack, Selection, Response, Decision, Discard, EndTurn, EndBattle }
public sealed record CpuStep(CpuStepStatus Status, CpuAction Action, int Player, string Message,
    Card? Card = null, int? SourceZone = null, int? TargetZone = null, int? HandIndex = null,
    IReadOnlyList<int>? AdditionalSpentHandIndices = null, int? FieldOwner = null);

/// <summary>
/// Deterministic alpha strategy, NOT a reproduction of Joey's native selector.
/// One Step commits or admits one engine action. The host drives the attached queue.
/// Responds to its own choices even during the opponent's turn. Create per duel/side.
/// </summary>
public sealed class CpuDuelController
{
    public int Player { get; }
    public const int TacticalActionLimit = 48;
    public const int MaxActionsPerTurn = 256;
    public int ActionsThisTurn { get; private set; }
    private int observedTurn = -1;
    private int tacticalActions;
    private DemoDuel? observedDuel;

    public CpuDuelController(int player)
    {
        if (player is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(player));
        Player = player;
    }

    private static (CardTarget Source, CardTarget Target)? FindTargetedMonsterSpell(DemoDuel duel, int player)
    {
        foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
        {
            int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
            for (int index = 0; index < count; index++)
            {
                Card? card = zone == DuelZone.Hand ? duel.Hand[index] : duel.Spells[player, index];
                if (card is null || !TargetedMonsterSpellRules.UsesBoardSelection(card) ||
                    !duel.TryCaptureCardTarget(player, zone, index, out var source)) continue;
                // Deterministic CPU tie choice. The selected occurrence still
                // passes the same legality checks as a player's choice.
                if (duel.QueuedTargetedMonsterSpellCandidates(source)
                    .FirstOrDefault() is { } choice)
                    return (source, choice.Target);
            }
        }
        return null;
    }

    /// <summary>Who owns the current blocking choice; null means ordinary turn play.</summary>
    public static int? PendingOwner(DemoDuel duel) =>
        duel.PendingCardChoice?.Owner ?? duel.PendingCardSelection?.Owner ??
        duel.PendingFusionSummon?.Owner;

    private delegate bool Operation(out string message);

    /// <summary>
    /// Position of a summon that asks it (window 0xF7). Approximates native 005AE270/005AE0A0, which
    /// compare the monster's ATK with the opponent's strongest (not ported): Defense for a monster
    /// that is weaker than a visible enemy attacker and defends better than it attacks.
    /// </summary>
    public static bool PrefersDefense(DemoDuel duel, int side, Card card) =>
        card.Attack < Enumerable.Range(0, 5).Where(z => duel.Monsters[1 - side, z] is not null)
            .Select(z => duel.MonsterFaceDown[1 - side, z] ? 1200 : duel.AttackValue(1 - side, z)).DefaultIfEmpty(0).Max() &&
        card.Defense > card.Attack;

    // A CPU-owned queue decision must not wait for a human preference or click.
    // It answers the opponent's activations but does not chain onto its own.
    public static EffectDecisionAnswer DecideOptionalEffect(DemoDuel duel, PendingEffectDecision request) =>
        request.Kind == EffectDecisionKind.SummonPosition
            ? (PrefersDefense(duel, request.Owner, request.Source) ? EffectDecisionAnswer.Decline : EffectDecisionAnswer.Accept) :
        request.Prompt is { Event: ActivationPromptEvent.ChainLink, Actor: var linked } && linked == request.Owner
            ? EffectDecisionAnswer.Decline :
        request.Kind is EffectDecisionKind.ActivateCard or EffectDecisionKind.PayLifePointsForRevival or
            EffectDecisionKind.OptionalEffect
            ? EffectDecisionAnswer.Accept : EffectDecisionAnswer.Decline;

    /// <summary>
    /// The CPU's answer with the card it picks: an activation offer is accepted only
    /// for a card whose class wants to be activated now (first such choice).
    /// </summary>
    public static (EffectDecisionAnswer Answer, CardTarget? Choice) DecideActivation(DemoDuel duel,
        PendingEffectDecision request)
    {
        var answer = DecideOptionalEffect(duel, request);
        if (answer != EffectDecisionAnswer.Accept || request.Kind != EffectDecisionKind.ActivateCard ||
            request.Choices is not { Count: > 0 } choices)
            return (answer, null);
        foreach (var choice in choices)
            if (duel.TryResolveCardTarget(choice, out _, out var card) && duel.CpuWantsToActivate(card, request.Owner))
                return (EffectDecisionAnswer.Accept, choice);
        return (EffectDecisionAnswer.Decline, null);
    }

    // Historical source compatibility only: false cannot select an executor.
    [Obsolete("Use Step(duel); the typed action queue is mandatory.")]
    internal CpuStep Step(DemoDuel duel, bool queueTurnActions) =>
        queueTurnActions ? Step(duel) : new(CpuStepStatus.Blocked, CpuAction.None, Player,
            "Legacy CPU execution has been removed.");

    public CpuStep Step(DemoDuel duel)
    {
        ArgumentNullException.ThrowIfNull(duel);
        if (!ReferenceEquals(duel, observedDuel) || observedTurn != duel.Turn)
        {
            observedDuel = duel; observedTurn = duel.Turn;
            ActionsThisTurn = tacticalActions = 0;
        }
        CpuStep Idle(CpuStepStatus status, string message) => new(status, CpuAction.None, Player, message);
        if (duel.GameOver) return Idle(CpuStepStatus.GameOver, "Duel finished.");
        if (duel.ActionQueueBusy) return Idle(CpuStepStatus.Blocked, "Waiting for the current action to finish.");
        int? pendingOwner = PendingOwner(duel);
        if (pendingOwner is int owner && owner != Player || pendingOwner is null && duel.ActivePlayer != Player)
            return Idle(CpuStepStatus.WaitingForOpponent, "Waiting for opponent.");
        if (ActionsThisTurn >= MaxActionsPerTurn)
            return Idle(CpuStepStatus.Blocked, "CPU safety limit reached; unsupported state. Reset the duel.");

        CpuStep Act(CpuAction action, Operation operation, Card? card = null,
            int? source = null, int? target = null, int? handIndex = null,
            IReadOnlyList<int>? additionalSpentHandIndices = null, int? fieldOwner = null)
        {
            if (!operation(out string message))
                return new(CpuStepStatus.Blocked, action, Player, "CPU action rejected: " + message);
            ActionsThisTurn++;
            if (pendingOwner is null) tacticalActions++;
            // A set card's identity is private, even in the public action log.
            return new(CpuStepStatus.Acted, action, Player,
                action switch
                {
                    CpuAction.Set => "Set a card face-down.",
                    CpuAction.Summon => $"Summoned {card!.Name}.",
                    _ => message
                }, card, source, target, handIndex, additionalSpentHandIndices, fieldOwner);
        }

        if (duel.PendingCardChoice is { } cardChoice)
        {
            // An optional choice is declined when no option is worth it (preference <= 0).
            var best = cardChoice.Options.MaxBy(cardChoice.CpuPreference)!;
            CardTarget? pick = cardChoice.MayDecline && cardChoice.CpuPreference(best) <= 0 ? null : best.Target;
            return Act(CpuAction.Selection, (out string m) =>
                duel.TrySubmitCardChoice(cardChoice, pick, out m, ActionOrigin.Cpu));
        }
        if (duel.PendingFusionSummon is { } fusion)
        {
            var option = fusion.Options.MaxBy(option => option.Result.Attack)!;
            return Act(CpuAction.Spell, (out string m) => duel.TryQueueFusionSummon(
                fusion, option.DeckIndex, option.SuggestedMaterials, out m, PrefersDefense(duel, Player, option.Result),
                origin: ActionOrigin.Cpu));
        }
        if (duel.PendingCardSelection is { } zoneSelection && duel.UsesZoneChoice(zoneSelection))
        {
            var picks = zoneSelection.EligibleCards
                .OrderByDescending(option => zoneSelection.CpuPreference?.Invoke(option.Card) ?? 0)
                .ThenBy(option => option.SourceIndex)
                .Take(zoneSelection.MaxSelections).Select(option => option.SourceIndex).ToArray();
            bool setDefense = zoneSelection.MaySelectFaceDownDefense && picks.Length == 1 &&
                zoneSelection.EligibleCards.First(option => option.SourceIndex == picks[0]).Card is { } pickCard &&
                pickCard.Defense > pickCard.Attack;
            return Act(CpuAction.Selection, (out string m) =>
                duel.TrySubmitZoneChoice(zoneSelection, picks, out m, ActionOrigin.Cpu, setDefense));
        }
        if (duel.PendingCardSelection is { } selection)
        {
            var candidate = selection.EligibleCards
                .Where(c => !duel.SelectedBatchIndices.Contains(c.SourceIndex))
                .OrderByDescending(c => selection.Source == CardSelectionSource.Hand && selection.SourceSide == Player
                    ? -CardValue(c.Card) : CardValue(c.Card)).ThenBy(c => c.SourceIndex).FirstOrDefault();
            if (duel.UsesQueuedHandSelection(selection))
            {
                if (candidate is not null || selection.MinSelections == 0)
                    return Act(CpuAction.Selection, (out string m) => duel.TrySubmitQueuedHandSelection(
                        selection, candidate?.SourceIndex, out m, ActionOrigin.Cpu), candidate?.Card);
                return Idle(CpuStepStatus.Blocked, "Mandatory queued hand selection has no candidate.");
            }
            if (duel.UsesQueuedFieldSelection(selection))
            {
                int free = Enumerable.Range(0, 5).Count(z => duel.Monsters[Player, z] is null);
                var choices = selection.EligibleCards.OrderByDescending(c => CardValue(c.Card))
                    .ThenBy(c => c.SourceIndex).Take(Math.Min(free, selection.MaxSelections)).ToArray();
                var targets = new List<CardTarget>();
                foreach (var choice in choices)
                {
                    if (!duel.TryCaptureQueuedFieldSelection(selection, choice.SourceIndex, out var target))
                        return Idle(CpuStepStatus.Blocked, "Queued field selection occurrence changed.");
                    targets.Add(target);
                }
                bool set = selection.MaySelectFaceDownDefense && choices.Length == 1 &&
                    choices[0].Card.Defense > choices[0].Card.Attack;
                bool faceUpDefense = duel.SelectionAsksPosition(selection) && choices.Length == 1 &&
                    PrefersDefense(duel, Player, choices[0].Card);
                return Act(CpuAction.Selection, (out string m) => duel.TrySubmitQueuedFieldSelection(
                    selection, targets, set, out m, ActionOrigin.Cpu, faceUpDefense: faceUpDefense),
                    choices.FirstOrDefault()?.Card);
            }
            return Idle(CpuStepStatus.Blocked, "Unsupported card selection.");
        }
        bool DrawTurnCard(out string pending) => duel.TryQueueTurnDraw(out pending, ActionOrigin.Cpu);
        bool EnterBattle(out string pending) => duel.TryQueueBattlePhaseChange(true, out pending, ActionOrigin.Cpu);
        bool LeaveBattle(out string pending) => duel.TryQueueBattlePhaseChange(false, out pending, ActionOrigin.Cpu);
        bool EndTurn(out string pending) => duel.TryQueueEndTurn(out pending, ActionOrigin.Cpu);
        bool AttackFrom(int source, int target, out string pending) =>
            duel.TryQueueAttack(source, target, out pending, ActionOrigin.Cpu);

        if (duel.PendingEndDiscards > 0)
        {
            int discard = Enumerable.Range(0, duel.Hand.Count).OrderBy(i => CardValue(duel.Hand[i])).ThenBy(i => i).First();
            return Act(CpuAction.Discard, (out string m) => duel.TryQueueEndTurnDiscard(discard, out m, ActionOrigin.Cpu));
        }
        if (tacticalActions >= TacticalActionLimit)
            return Act(CpuAction.EndTurn, EndTurn);
        if (duel.CanDraw) return Act(CpuAction.Draw, DrawTurnCard);
        if (duel.Phase == DemoPhase.Main)
        {
            int gate = Enumerable.Range(0, 2).FirstOrDefault(duel.CanUseFusionGate, -1);
            if (gate >= 0)
                return Act(CpuAction.Selection, (out string m) => duel.BeginFusionGate(gate, out m));
            int gateInHand = Enumerable.Range(0, duel.Hand.Count)
                .FirstOrDefault(i => duel.Hand[i].Id == FusionRules.FusionGate, -1);
            if (gateInHand >= 0 && duel.HasFusionCombination() &&
                duel.CanQueueFixedSpellActivation(DuelZone.Hand, gateInHand))
                return Act(CpuAction.Spell, (out string m) => duel.TryQueueActivation(gateInHand, false, out m, ActionOrigin.Cpu), duel.Hand[gateInHand],
                    handIndex: gateInHand, fieldOwner: Player);
            {
                // Preserve the existing LP/draw/S/T-clear priorities. The
                // typed producer owns all movement and its presentation.
                foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
                {
                    int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
                    for (int i = 0; i < count; i++)
                    {
                        var candidate = zone == DuelZone.Hand ? duel.Hand[i] : duel.Spells[Player, i];
                        if (candidate is not { ClassCode: 21 or 22 }) continue;
                        var lp = LifePointSpellRules.SupportsQueued(candidate)
                            ? duel.ResolveQueuedLifePoints(candidate.Id, Player) : null;
                        bool useLpSpell = lp is { } change && (duel.Life[Player] > -change.CasterDelta ||
                            change.JointDamage && duel.Life[1 - Player] <= -change.OpponentDelta);
                        if (!(useLpSpell ||
                              candidate is { ClassCode: 22, Id: Joey.Cards.RevivalSpellEffects.MonsterReborn } ||
                              candidate.ClassCode == 22 && Joey.Cards.HandManipulationEffects.For(candidate.Id) is not null ||
                              duel.ShouldPlayAttackRestrictionSpell(Player, candidate) ||
                              candidate is { ClassCode: 21, Id: Joey.Cards.CountedAndContinuousEffects.DestinyBoard } ||
                              duel.CpuWantsToActivate(candidate, Player, zone, i) ||
                              ShouldClearSpellTraps(duel, candidate.Id,
                                  excludedSlot: zone == DuelZone.SpellTrap ? i : -1) ||
                              DrawSpellRules.QueuedEffect(candidate) is { } draw && duel.DeckCount(Player) > draw.Cards ||
                              DrawSpellRules.IsCardDestruction(candidate) &&
                                  duel.DeckCount(1 - Player) < duel.HandFor(1 - Player).Count) ||
                            !duel.CanQueueFixedSpellActivation(zone, i)) continue;
                        int index = i;
                        return Act(CpuAction.Spell, (out string m) =>
                            duel.TryQueueActivation(index, zone == DuelZone.SpellTrap, out m, ActionOrigin.Cpu));
                    }
                }
            }
            for (int slot = 0; slot < 5; slot++)
            {
                int zone = slot;
                if (duel.CanQueueMonsterEffect(zone) && duel.CpuWantsMonsterEffect(zone))
                    return Act(CpuAction.Selection, (out string m) => duel.TryQueueMonsterEffect(zone, out m, ActionOrigin.Cpu));
            }
            if (FindTargetedMonsterSpell(duel, Player) is { } targetedSpell)
                return Act(CpuAction.Selection, (out string m) =>
                    duel.TryQueueTargetedMonsterSpell(targetedSpell.Source, targetedSpell.Target, out m, ActionOrigin.Cpu));
            {
                int searchInHand = Enumerable.Range(0, duel.Hand.Count)
                    .FirstOrDefault(i => duel.CanQueueDeckSearchSpell(DuelZone.Hand, i), -1);
                if (searchInHand >= 0)
                    return Act(CpuAction.Selection, (out string m) =>
                        duel.TryQueueDeckSearchSpell(DuelZone.Hand, searchInHand, out m, ActionOrigin.Cpu));
                int searchSet = Enumerable.Range(0, 5)
                    .FirstOrDefault(i => duel.CanQueueDeckSearchSpell(DuelZone.SpellTrap, i), -1);
                if (searchSet >= 0)
                    return Act(CpuAction.Selection, (out string m) =>
                        duel.TryQueueDeckSearchSpell(DuelZone.SpellTrap, searchSet, out m, ActionOrigin.Cpu));
            }
            int fusionSpell = Enumerable.Range(0, duel.Hand.Count)
                .FirstOrDefault(i => duel.CanBeginQueuedFusionSelection(DuelZone.Hand, i), -1);
            if (fusionSpell >= 0)
                return Act(CpuAction.Selection, (out string m) => duel.TryBeginQueuedFusionSelection(DuelZone.Hand, fusionSpell, out m));
            {
                foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
                {
                    int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
                    for (int i = 0; i < count; i++)
                    {
                        var candidate = zone == DuelZone.Hand ? duel.Hand[i] : duel.Spells[Player, i];
                        if (candidate is not { ClassCode: 22 } ||
                            !SpellTrapTargetRules.SupportsQueued(candidate.Id) ||
                            !duel.TryCaptureCardTarget(Player, zone, i, out var source)) continue;
                        var target = duel.QueuedSpellTrapTargetCandidates(source)
                            .FirstOrDefault(c => c.Target.Side != Player);
                        if (target is not null)
                            return Act(CpuAction.Selection, (out string m) =>
                                duel.TryQueueTargetedSpellTrap(source, target.Target, out m, ActionOrigin.Cpu));
                    }
                }
            }
            if (duel.SuggestQueuedRitualSummon() is { } ritual)
                return Act(CpuAction.Spell, (out string m) => duel.TryQueueRitualSummon(
                    ritual.Spell, ritual.Monster, ritual.Slot, ritual.Materials, ritual.Defense, out m, ActionOrigin.Cpu));

            for (int z = 0; z < 5; z++)
            {
                if (!duel.CanChangePosition(z)) continue;
                // Hidden opponent cards use a fixed prior, never their actual DAT stats.
                bool wantDefense = duel.AttackValue(Player, z) < MaxVisibleEnemyAttack(duel) &&
                    duel.DefenseValue(Player, z) > duel.AttackValue(Player, z);
                bool flipUseful = duel.MonsterFaceDown[Player, z] && FlipUseful(duel, duel.Monsters[Player, z]!);
                bool positionEffectUseful = !duel.MonsterFaceDown[Player, z] &&
                    !duel.DefensePosition[Player, z] &&
                    CardRegistry.For(duel.Monsters[Player, z]!.Id) is EffectMonster positionEffect &&
                    positionEffect.CpuWantsToChangeToDefense(duel.ActivationContext(duel.Monsters[Player, z]!, Player));
                if (positionEffectUseful || flipUseful ||
                    !duel.MonsterFaceDown[Player, z] && duel.DefensePosition[Player, z] != wantDefense ||
                    duel.MonsterFaceDown[Player, z] && !wantDefense && duel.AttackValue(Player, z) >= 1000)
                {
                    int zone = z;
                    return Act(CpuAction.Position, (out string m) => duel.TryQueueChangePosition(zone, out m, ActionOrigin.Cpu), duel.Monsters[Player, zone], zone);
                }
            }
            int summonIndex = Enumerable.Range(0, duel.Hand.Count).Where(duel.CanSummonFromHand)
                .Where(i => DemoDuel.NormalTributes(duel.Hand[i]) == 0 ||
                    duel.Hand[i].Attack > Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
                        .OrderBy(z => duel.AttackValue(Player, z)).Take(DemoDuel.NormalTributes(duel.Hand[i]))
                        .Sum(z => duel.AttackValue(Player, z)))
                .OrderByDescending(i => Math.Max(duel.Hand[i].Attack, duel.Hand[i].Defense) +
                    (FlipUseful(duel, duel.Hand[i]) ? 1400 : 0)).ThenBy(i => i).FirstOrDefault(-1);
            if (summonIndex >= 0)
            {
                var card = duel.Hand[summonIndex];
                int[] tributes = Enumerable.Range(0, 5).Where(z => duel.CanTributeForSummon(Player, z))
                    .OrderBy(z => duel.AttackValue(Player, z)).ThenBy(z => z).Take(DemoDuel.NormalTributes(card)).ToArray();
                // A Toon goes to face-up Defense on the same weak-attacker test (native 005AE270 is not ported).
                bool set = duel.SummonsAsSpecial(summonIndex)
                    ? PrefersDefense(duel, Player, card)
                    : (HasFlip(card) ||
                    NormalSummonRules.DestroysAfterNormalSummon(card) ||
                    card.Attack < MaxVisibleEnemyAttack(duel) && card.Defense > card.Attack);
                int destination = duel.FirstFreeMonsterZone(tributes);
                return Act(set ? CpuAction.Set : CpuAction.Summon,
                    (out string m) => duel.TryQueueNormalPlacement(summonIndex, destination, set, out m, tributes, ActionOrigin.Cpu),
                    card, target: destination, handIndex: summonIndex);
            }
            int specialSlot = duel.FirstFreeMonsterZone();
            if (specialSlot >= 0)
            {
                for (int index = 0; index < duel.Hand.Count; index++)
                {
                    Card card = duel.Hand[index];
                    int required = GraveyardBanishSummonRules.QueuedRequiredCount(card);
                    if (required == 0 || !duel.TryCaptureCardTarget(Player, DuelZone.Hand, index, out var source))
                        continue;
                    var candidates = duel.QueuedGraveyardBanishSummonCandidates(source);
                    if (candidates.Count == 0) continue;
                    var cost = candidates.Take(required).Select(candidate => candidate.Target).ToArray();
                    bool defense = card.Attack < MaxVisibleEnemyAttack(duel) && card.Defense > card.Attack;
                    return Act(CpuAction.Summon, (out string m) =>
                        duel.TryQueueGraveyardBanishSummon(source, specialSlot, cost, defense, out m, ActionOrigin.Cpu),
                        card, target: specialSlot, handIndex: index);
                }
            }
            // Preserve the CPU's preference for its own strongest compatible
            // monster. In queue mode the candidates include tracked Set sources.
            {
                foreach (var zone in new[] { DuelZone.Hand, DuelZone.SpellTrap })
                {
                    int count = zone == DuelZone.Hand ? duel.Hand.Count : 5;
                    for (int i = 0; i < count; i++)
                    {
                        var candidate = zone == DuelZone.Hand ? duel.Hand[i] : duel.Spells[Player, i];
                        if (candidate is not { ClassCode: 22 } || !EquipmentRules.SupportsQueued(candidate.Id) ||
                            !duel.TryCaptureCardTarget(Player, zone, i, out var source)) continue;
                        var definition = Joey.Cards.EquipmentEffects.For(candidate.Id);
                        // This is an intentionally conservative sandbox policy.
                        // Partial riders are not used by CPU until implemented.
                        if (definition is { HasPendingRider: true }) continue;
                        var target = duel.QueuedEquipmentCandidates(source).Where(c => c.Target.Side == Player)
                            .OrderByDescending(c => duel.AttackValue(Player, c.Slot)).ThenBy(c => c.Slot).FirstOrDefault();
                        if (target is not null)
                            return Act(CpuAction.Equip, (out string m) =>
                                duel.TryQueueEquipment(source, target.Target, out m, ActionOrigin.Cpu));
                    }
                }
            }
            int trapIndex = Enumerable.Range(0, duel.Hand.Count).FirstOrDefault(i =>
                (IsResponseTrap(duel.Hand[i]) ||
                 duel.Hand[i].ClassCode == 21 && DemoDuel.SupportsQueuedFixedSpell(duel.Hand[i])) && duel.CanSetFromHand(i), -1);
            if (trapIndex >= 0)
                return Act(CpuAction.Set, (out string m) => duel.TryQueueSpellTrapSet(trapIndex, out m, ActionOrigin.Cpu), duel.Hand[trapIndex], target: duel.FirstFreeSpellZone(), handIndex: trapIndex);
            if (duel.CanBeginBattle) return Act(CpuAction.BeginBattle, EnterBattle);
        }
        if (duel.Phase == DemoPhase.Battle)
        {
            int enemy = 1 - Player;
            foreach (int source in Enumerable.Range(0, 5).Where(duel.CanAttack)
                .OrderByDescending(z => duel.AttackValue(Player, z)))
            {
                int power = duel.AttackValue(Player, source);
                var enemies = Enumerable.Range(0, 5).Where(z => duel.Monsters[enemy, z] is not null).ToArray();
                if ((power > 0 || enemies.Length == 0) && duel.CanAttackDirectly(source))
                {
                    // A queue rejection (e.g. outside the battle pilot) skips this
                    // candidate; it never leaves the CPU retrying the same attack.
                    var directAttempt = Act(CpuAction.Attack, (out string m) => AttackFrom(source, -1, out m),
                        duel.Monsters[Player, source], source, -1);
                    if (directAttempt.Status != CpuStepStatus.Blocked) return directAttempt;
                }
                var targets = enemies.Select(z => (Zone: z,
                        Margin: !duel.MonsterFaceDown[enemy, z]
                            ? duel.QueuedTargetedBattlePower(Player, source, z).Difference
                            : power - KnownPower(duel, enemy, z)))
                    .Where(candidate => candidate.Margin > 0)
                    .OrderByDescending(candidate => !duel.MonsterFaceDown[enemy, candidate.Zone] &&
                        !duel.DefensePosition[enemy, candidate.Zone] ? candidate.Margin + 1000 : 500)
                    .ThenBy(candidate => candidate.Zone).Select(candidate => candidate.Zone);
                foreach (int target in targets)
                {
                    var targetedAttempt = Act(CpuAction.Attack, (out string m) => AttackFrom(source, target, out m),
                        duel.Monsters[Player, source], source, target);
                    if (targetedAttempt.Status != CpuStepStatus.Blocked) return targetedAttempt;
                }
            }
            return Act(CpuAction.EndBattle, LeaveBattle);
        }
        return Act(CpuAction.EndTurn, EndTurn);
    }

    private bool ShouldClearSpellTraps(DemoDuel duel, ushort resourceId, int excludedSlot = -1)
    {
        if (!SpellTrapWipeRules.SupportsQueued(resourceId))
            return false;
        bool hitsOwnSide = SpellTrapWipeRules.HitsOwnSideQueued(resourceId);
        int own = hitsOwnSide
            ? SpellTrapWipeRules.CountOnSide(Player, duel.Spells, duel.FieldSpells, excludedSlot) : 0;
        return SpellTrapWipeRules.CountOnSide(1 - Player, duel.Spells, duel.FieldSpells) > own;
    }

    private static int CardValue(Card c) => c.IsMonster ? Math.Max(c.Attack, c.Defense) +
        (HasFlip(c) ? 800 : 0) : DrawSpellRules.Effect(c) is { Cards: 2 } ? 2400 : LifePointSpellRules.Supports(c.Id) ? 1800 :
        IsResponseTrap(c) ? 2000 : 100;
    // Traps that answer an attack or a summon are worth Setting early.
    private static bool IsResponseTrap(Card c) => c.ClassCode == 21 &&
        Joey.Cards.CardRegistry.For(c.Id) is Joey.Cards.AttackResponseTrap or Joey.Cards.EventResponseTrap;
    private static int KnownPower(DemoDuel d, int p, int z) => d.MonsterFaceDown[p, z] ? 1200 :
        d.DefensePosition[p, z] ? d.DefenseValue(p, z) : d.AttackValue(p, z);
    private static int BoardPower(DemoDuel d, int p) => Enumerable.Range(0, 5)
        .Where(z => d.Monsters[p, z] is not null).Sum(z => KnownPower(d, p, z));
    private int MaxVisibleEnemyAttack(DemoDuel d) => Enumerable.Range(0, 5)
        .Where(z => d.Monsters[1 - Player, z] is not null)
        .Select(z => d.MonsterFaceDown[1 - Player, z] ? 1200 : d.AttackValue(1 - Player, z)).DefaultIfEmpty(0).Max();
    private static bool HasFlip(Card c) => CardRegistry.For(c.Id) is FlipMonster;

    private bool FlipUseful(DemoDuel d, Card c) =>
        CardRegistry.For(c.Id) is FlipMonster flip && flip.CpuWantsToFlip(d.ActivationContext(c, Player));
}
