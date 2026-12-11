using Joey.Cards;

namespace Joey.Core;

/// <summary>One field card (a monster or a Spell/Trap) a player may pick for a card's choice step.</summary>
public sealed record CardChoiceOption(CardTarget Target, FieldMonster? Monster, FieldSpellTrap? SpellTrap = null);

/// <summary>A card effect waiting for its chooser to pick a field card (A10).</summary>
public sealed record PendingCardChoice(long Id, int Owner, Card Source, IReadOnlyList<CardChoiceOption> Options,
    Func<CardChoiceOption, int> CpuPreference, bool MayDecline = false, string? Prompt = null)
{
    public bool PicksSpellTrap => Options.Count > 0 && Options[0].SpellTrap is not null;
}

/// <summary>The chooser's answer to a pending card choice (null target: declined).</summary>
internal sealed record ResolveCardChoiceCommand(int Side, long ChoiceId, CardTarget? Target) : DuelCommand(Side);

public sealed partial class Duel
{
    public PendingCardChoice? PendingCardChoice { get; private set; }

    // Where the paused effect resumes once the choice is answered.
    private (Card Source, Action<CardChoiceOption?> Answer, IEnumerator<EffectStep> Steps, Func<ActionContinuationStep>? After)? cardChoiceResume;
    private long nextCardChoiceId;
    private bool admittingCardChoice;

    // Card events raised by state changes; the executor offers responses after each command.
    private readonly List<(DuelEventView View, Card? Card)> raisedEvents = [];

    internal void RaiseEvent(DuelEventView e, Card? card = null) => raisedEvents.Add((e, card));

    /// <summary>Sets the events raised so far aside, so a command that runs before their response window does not offer them.</summary>
    internal (DuelEventView View, Card? Card)[] HoldRaisedEvents()
    {
        var held = raisedEvents.ToArray();
        raisedEvents.Clear();
        return held;
    }

    private ActionContinuationStep RunOwnTriggers(Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)> pending,
        Func<ActionContinuationStep>? after = null)
    {
        while (pending.Count > 0 && !GameOver)
        {
            var (card, side, steps) = pending.Dequeue();
            if (!steps.MoveNext()) continue;
            var started = Prepend(steps.Current, steps);
            return CardEffectShown(card, side) is { } show
                ? new([show], shown => RunSteps(card, started, () => RunOwnTriggers(pending, after)))
                : RunSteps(card, started, () => RunOwnTriggers(pending, after));
        }
        return after?.Invoke() ?? new([]);
    }

    internal void RestoreRaisedEvents((DuelEventView View, Card? Card)[] held) => raisedEvents.InsertRange(0, held);

    private void RaiseMonsterEvent(DuelEventKind kind, int side, int slot, bool specialSummon = false,
        bool flipSummon = false, CardZone? summonedFrom = null)
    {
        if (Monsters[side, slot] is not Card monster) return;
        if (kind == DuelEventKind.MonsterSummoned) RecordSummon(side);
        var view = Monster(side, slot, monster);
        RaiseEvent(new(kind, side)
        {
            Card = view.Card, Monster = view, SpecialSummon = specialSummon, FlipSummon = flipSummon,
            SummonedFrom = summonedFrom,
        }, monster);
    }

    // Face-up Spells/Traps that left the field with an effect for it (Toon World).
    private readonly List<(Card Card, int Owner, Card? Linked, bool Destroyed)> leftField = [];

    private FieldMonster? MonsterViewOf(Card card)
    {
        for (int side = 0; side < 2; side++)
            for (int slot = 0; slot < 5; slot++)
                if (ReferenceEquals(Monsters[side, slot], card)) return Monster(side, slot, card);
        return null;
    }

    internal void OfferRaisedEvents(IActionCommandSink followups)
    {
        foreach (var (card, owner, linked, destroyed) in leftField.ToArray())
        {
            var ctx = new Joey.Cards.EffectContext(CardEffects.Info(card), owner, CardZone.Graveyard, DestroyedByBattle: false)
                { Board = Board(), Destroyed = destroyed, LinkedMonster = linked is null ? null : MonsterViewOf(linked) };
            var steps = CardRegistry.For(card.Id).OnLeftField(ctx).GetEnumerator();
            followups.ScheduleContinuation(start => StartMonsterEffect(card, owner, steps));
        }
        leftField.Clear();
        DestroyOrphanedSpellTrapLinks(followups);
        if (raisedEvents.Count == 0) return;
        var events = raisedEvents.ToArray();
        raisedEvents.Clear();
        var ownTriggers = new Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)>();
        // Several monsters' own triggers from one destruction form a chain, so the last one resolves first (esgota-cartas 513-528:
        // Witch of the Black Forest is link 1 and Sangan, link 2, picks first).
        if (events.Count(e => e.Card is not null && e.View.Kind == DuelEventKind.MonsterSentToGraveyard && CardRegistry.For(e.Card.Id) is EffectMonster &&
                Overrides(e.Card, nameof(CardBehavior.OnSentToGraveyard))) >= 2)
            Array.Reverse(events);
        foreach (var (e, card) in events)
        {
            // The monster whose battle damaged its opponent (Kycoo the Ghost Destroyer), while it is still face-up there.
            if (card is not null && e is { Kind: DuelEventKind.DamageTaken, ByBattle: true } &&
                CardRegistry.For(card.Id) is EffectMonster inflictor && Overrides(card, nameof(EffectMonster.OnBattleDamageInflicted)) &&
                Enumerable.Range(0, 5).FirstOrDefault(z => ReferenceEquals(Monsters[1 - e.Side, z], card) && !MonsterFaceDown[1 - e.Side, z], -1) is >= 0 and int zone)
            {
                int controller = 1 - e.Side;
                var ctx = new Joey.Cards.EffectContext(CardEffects.Info(card), controller, CardZone.Field, true)
                    { Board = Board(), SelfOnField = Monster(controller, zone, card) };
                if (ownTriggers.Count == 0) followups.ScheduleContinuation(_ => RunOwnTriggers(ownTriggers));
                ownTriggers.Enqueue((card, controller, inflictor.OnBattleDamageInflicted(ctx, e).GetEnumerator()));
            }
            // The card's own trigger first (e.g. Sangan), then the Trap response window.
            if (card is not null && CardRegistry.For(card.Id) is EffectMonster monster &&
                e.Kind is DuelEventKind.MonsterSentToGraveyard or DuelEventKind.MonsterSummoned or DuelEventKind.MonsterChangedToDefense
                    or DuelEventKind.MonsterChangedToAttack or DuelEventKind.MonsterControlChanged
                    or DuelEventKind.EquipmentAttached)
            {
                var ctx = new Joey.Cards.EffectContext(CardEffects.Info(card), e.Side, CardZone.Field, e.ByBattle)
                    { Board = Board(), WasFlipped = e.WasFlipped, Destroyed = e.Destroyed, SelfOnField = e.Monster };
                var steps = (e.Kind switch
                {
                    DuelEventKind.MonsterSummoned => monster.OnSummoned(ctx, e),
                    DuelEventKind.MonsterChangedToDefense => monster.OnChangedToDefense(ctx),
                    DuelEventKind.MonsterChangedToAttack => monster.OnChangedToAttack(ctx),
                    DuelEventKind.MonsterControlChanged => monster.OnControlChanged(ctx, e),
                    DuelEventKind.EquipmentAttached => monster.OnEquipped(ctx, e),
                    _ => monster.OnSentToGraveyard(ctx),
                }).GetEnumerator();
                int side = e.Side;
                // One trigger finishes (its picks included) before the next starts: a pick is a legacy choice that does not hold the queue.
                if (ownTriggers.Count == 0) followups.ScheduleContinuation(_ => RunOwnTriggers(ownTriggers));
                ownTriggers.Enqueue((card, side, steps));
            }
            // A card's own trigger on reaching its Graveyard from anywhere (Cockroach Knight).
            if (card is not null && e.Kind == DuelEventKind.CardSentToGraveyard &&
                Overrides(card, nameof(CardBehavior.OnArrivedInGraveyard)))
            {
                var ctx = new Joey.Cards.EffectContext(CardEffects.Info(card), e.Side, CardZone.Graveyard, false) { Board = Board(), Arrival = e };
                var arrival = (card, e.Side, CardRegistry.For(card.Id).OnArrivedInGraveyard(ctx).GetEnumerator());
                // Sent there in the middle of an effect or chain (Delinquent Duo's random discard): it waits for it to finish.
                if (TriggersWait) deferredArrivals.Enqueue(arrival);
                else
                {
                    if (ownTriggers.Count == 0) followups.ScheduleContinuation(_ => RunOwnTriggers(ownTriggers));
                    ownTriggers.Enqueue(arrival);
                }
            }
            // Face-up cards that react to the event (continuous triggers): together, one chain.
            var watchers = EventWatchers().Select(watcher => (watcher.Card, watcher.At, e)).ToList();
            if (watchers.Count > 0 && TriggersWait)
                deferredTriggers.AddRange(watchers); // joins what the open chain will hand on
            else if (watchers.Count > 0)
                followups.ScheduleContinuation(start => RunTriggers(watchers));
            if (e.Kind == DuelEventKind.CardsDrawn && drawWatches.Any(w => w.Victim == e.Side && Turn >= w.FirstTurn && Turn <= w.LastTurn))
            {
                int drawnSide = e.Side, drawnCount = Math.Max(1, e.Amount);
                followups.ScheduleContinuation(_ => CheckWatchedDraws(drawnSide, drawnCount));
            }
            // No native response window is known for a Life Point gain; only face-up cards hear it.
            if (e.Kind is not (DuelEventKind.LifePointsGained or DuelEventKind.EquipmentAttached
                or DuelEventKind.CardSentToGraveyard))
                OfferEventResponses(e, followups, e is { Kind: DuelEventKind.MonsterSentToGraveyard, ByBattle: true } ? ResolveDeclaredRevivals : null);
        }
    }

    // Crush Card: the cards just drawn are looked at; each monster with enough ATK is destroyed, then the hand is shuffled
    // (replaycomrelinquishe 280-284: 073, the draw, 075/01F for the card seen, 079 when destroyed, 0C6).
    private ActionContinuationStep CheckWatchedDraws(int side, int count)
    {
        int minAttack = drawWatches.Where(w => w.Victim == side && Turn >= w.FirstTurn && Turn <= w.LastTurn).Min(w => w.MinAttack);
        var commands = new List<DuelCommand>();
        int start = Math.Max(0, hands[side].Count - count);
        for (int i = start; i < hands[side].Count; i++)
            if (TryCaptureCardTarget(side, DuelZone.Hand, i, out var target))
            {
                commands.Add(new RevealHandCardCommand(side, target));
                if (hands[side][i] is { IsMonster: true } drawn && CardEffects.Info(drawn).Attack >= minAttack)
                    commands.Add(new DiscardCommand(side, target));
            }
        commands.Add(new ShuffleHandCommand(side));
        return new(commands);
    }

    // A declared revival is paid for and scheduled once its declaration resolves: not if a response already took the monster out of
    // the Graveyard, and only if the player pays (the question comes now, not at the declaration).
    private ActionContinuationStep ResolveDeclaredRevivals()
    {
        while (declaredRevivals.Count > 0)
        {
            var (side, card, cost) = declaredRevivals[0];
            declaredRevivals.RemoveAt(0);
            int index = graves[side].FindIndex(held => ReferenceEquals(held, card));
            if (index < 0 || Life[side] <= cost) continue;
            var ask = new PendingEffectDecision(++nextEffectDecisionId, side, card, EffectDecisionKind.PayLifePointsForRevival, cost, Turn);
            return new([], answer =>
            {
                int before = Life[side];
                bool pays = answer == EffectDecisionAnswer.Accept && Life[side] > cost;
                effectDecisionHistory.Add(new(ask.Id, side, ask.Kind, answer ?? EffectDecisionAnswer.Decline, Turn, before, pays ? before - cost : before));
                int now = graves[side].FindIndex(held => ReferenceEquals(held, card));
                if (!pays || now < 0 || !TryCaptureCardTarget(side, DuelZone.Graveyard, now, out var target)) return ResolveDeclaredRevivals();
                return new([new DamageCommand(side, cost) { Paid = true }, new ScheduleStandbyRevivalCommand(side, target)], flushed => ResolveDeclaredRevivals());
            }, ask);
        }
        return new([]);
    }

    // Triggers of face-up cards raised while another effect is paused for a choice, or while
    // a chain is open: they wait, and all of them form one chain once that has finished
    // (maintainer replay, 30/11/2026: two Card of Safe Return, then two Appropriate payouts,
    // each pair a chain of 2 resolved last first).
    private readonly List<(Card Card, CardTarget At, DuelEventView Event)> deferredTriggers = [];

    private bool EffectPaused => PendingCardSelection is not null || PendingCardChoice is not null;

    private bool TriggersWait => EffectPaused || openChain is not null;

    private ActionContinuationStep RunTriggers(IReadOnlyList<(Card Card, CardTarget At, DuelEventView Event)> triggers,
        Func<ActionContinuationStep>? after = null)
    {
        if (TriggersWait)
        {
            deferredTriggers.AddRange(triggers);
            return after?.Invoke() ?? new([]);
        }
        // A card triggers when its reaction has steps; it is read again when its link resolves.
        IEnumerable<EffectStep> Reaction(Card card, CardTarget at, DuelEventView e) =>
            CardRegistry.For(card.Id).OnDuelEvent(ActivationContext(card, at.Side, at), e);
        var links = new List<(CardTarget At, Card Card, Func<IEnumerable<EffectStep>> Steps)>();
        // The turn player's cards are linked first, so the other player's resolve first.
        // A card that heard two events is two links (two Appropriate payouts in the replay).
        foreach (var (card, at, e) in triggers.OrderBy(trigger => trigger.At.Side == ActivePlayer ? 0 : 1))
        {
            if (!TryResolveCardTarget(at, out _, out var still) || !ReferenceEquals(still, card) ||
                !Reaction(card, at, e).Any())
                continue;
            links.Add((at, card, () => Reaction(card, at, e)));
        }
        if (links.Count == 0) return after?.Invoke() ?? new([]);
        var chain = new Chain(() => [], (card, at) => [], after, null);
        return chain.BeginTriggers(this, links);
    }

    // OnArrivedInGraveyard triggers raised while an effect was paused or a chain open; they run before the waiting face-up triggers.
    private readonly Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)> deferredArrivals = new();

    private bool HasDeferredTriggers => deferredTriggers.Count > 0 || deferredArrivals.Count > 0;

    private ActionContinuationStep FlushDeferredTriggers(Func<ActionContinuationStep>? after)
    {
        if (deferredArrivals.Count > 0)
        {
            var arrivals = new Queue<(Card Card, int Side, IEnumerator<EffectStep> Steps)>(deferredArrivals);
            deferredArrivals.Clear();
            return RunOwnTriggers(arrivals, () => FlushDeferredTriggers(after));
        }
        var pending = deferredTriggers.ToList();
        deferredTriggers.Clear();
        return RunTriggers(pending, after);
    }

    private List<(Card Card, CardTarget At)> EventWatchers()
    {
        var found = new List<(Card, CardTarget)>();
        for (int side = 0; side < 2; side++)
        {
            for (int slot = 0; slot < 5; slot++)
                if (Monsters[side, slot] is Card monster && !MonsterFaceDown[side, slot] &&
                    Overrides(monster, nameof(CardBehavior.OnDuelEvent)) &&
                    TryCaptureCardTarget(side, DuelZone.Monster, slot, out var at))
                    found.Add((monster, at));
            for (int slot = 0; slot < 5; slot++)
                if (Spells[side, slot] is Card spell && !SpellFaceDown[side, slot] &&
                    !CardEffectsNegated(spell, side) && Overrides(spell, nameof(CardBehavior.OnDuelEvent)) &&
                    TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var at))
                    found.Add((spell, at));
        }
        return found;
    }

    internal List<CardChoiceOption> ChoiceOptions(ChooseMonster choose, Card? source = null)
    {
        var options = new List<CardChoiceOption>();
        foreach (var monster in Board().Monsters)
            if (!IsMarkedForBattleDestruction(monster.Side, monster.Slot) && (choose.IgnoresShield || !monster.Shielded) &&
                !(source is { ClassCode: 22 } && !choose.IgnoresShield && monster.UnaffectedBySpells) &&
                choose.Filter(monster) &&
                TryCaptureCardTarget(monster.Side, DuelZone.Monster, monster.Slot, out var target))
                options.Add(new(target, monster));
        return options;
    }

    private List<CardChoiceOption> ChoiceOptions(ChooseSpellTrap choose)
    {
        var options = new List<CardChoiceOption>();
        foreach (var card in Board().SpellTraps)
            if (choose.Filter(card) && TryCaptureCardTarget(card.Side, card.IsFieldSpell ? DuelZone.FieldSpell : DuelZone.SpellTrap,
                    card.IsFieldSpell ? 0 : card.Slot, out var target))
                options.Add(new(target, null, card));
        return options;
    }

    private ActionContinuationStep OpenCardChoice(Card source, int chooser, IReadOnlyList<CardChoiceOption> options,
        Func<CardChoiceOption, int> cpuPreference, bool optional, Action<CardChoiceOption?> answer,
        IEnumerator<EffectStep> steps, Func<ActionContinuationStep>? after, string? prompt = null)
    {
        PendingCardChoice = new(++nextCardChoiceId, chooser, source, options, cpuPreference, optional, prompt);
        cardChoiceResume = (source, answer, steps, after);
        return new([]);
    }

    internal bool CanAdmitCardChoice() => admittingCardChoice &&
        (PendingCardChoice is not null || PendingCardSelection is { Destination: CardSelectionDestination.Effect });

    /// <summary>Answer the pending choice with one of its options.</summary>
    public bool TrySubmitCardChoice(PendingCardChoice choice, CardTarget? target, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose one of the highlighted cards.";
        if (!ReferenceEquals(PendingCardChoice, choice) || primitiveActionQueue is not { IsBusy: false } queue ||
            (target is null ? !choice.MayDecline : !choice.Options.Any(option => option.Target == target)))
            return false;
        admittingCardChoice = true;
        try { queue.Enqueue(new ResolveCardChoiceCommand(choice.Owner, choice.Id, target), origin); }
        finally { admittingCardChoice = false; }
        message = "Choice admitted.";
        return true;
    }

    public bool TrySubmitCardChoice(PendingCardChoice choice, int side, int slot, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose one of the highlighted cards.";
        return TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target) &&
            TrySubmitCardChoice(choice, target, out message, origin);
    }

    /// <summary>Pick a Spell/Trap Zone (slot 0-4) or the Field Spell Zone (slot 5).</summary>
    public bool TrySubmitSpellTrapChoice(PendingCardChoice choice, int side, int slot, out string message,
        ActionOrigin origin = ActionOrigin.Player)
    {
        message = "Choose one of the highlighted cards.";
        return TryCaptureCardTarget(side, slot == 5 ? DuelZone.FieldSpell : DuelZone.SpellTrap, slot == 5 ? 0 : slot, out var target) &&
            TrySubmitCardChoice(choice, target, out message, origin);
    }

    /// <summary>Pick nothing, when the effect allows it.</summary>
    public bool TryDeclineCardChoice(PendingCardChoice choice, out string message, ActionOrigin origin = ActionOrigin.Player) =>
        TrySubmitCardChoice(choice, null, out message, origin);

    private CommandResult ResolveCardChoice(ResolveCardChoiceCommand command, IActionCommandSink followups)
    {
        CardChoiceOption? picked = null;
        if (PendingCardChoice is not { } choice || choice.Id != command.ChoiceId || cardChoiceResume is not { } resume ||
            (command.Target is { } target ? (picked = choice.Options.FirstOrDefault(option => option.Target == target)) is null
                                          : !choice.MayDecline))
            return new(CommandOutcome.Rejected, "No matching pending choice.");
        PendingCardChoice = null;
        cardChoiceResume = null;
        // The pick is re-read now: the card may have changed since the choice opened.
        resume.Answer(picked is null ? null : Reread(picked));
        followups.ScheduleContinuation(answer => RunSteps(resume.Source, resume.Steps, resume.After));
        return new(CommandOutcome.Applied);
    }

    private CardChoiceOption? Reread(CardChoiceOption picked)
    {
        if (!TryResolveCardTarget(picked.Target, out int slot, out var card)) return null;
        if (picked.Monster is not null) return picked with { Monster = Monster(picked.Target.Side, slot, card) };
        bool field = picked.Target.Zone == DuelZone.FieldSpell;
        return picked with { SpellTrap = new(picked.Target.Side, field ? 5 : slot, CardEffects.Info(card),
            field ? FieldSpellFaceDown[picked.Target.Side] : SpellFaceDown[picked.Target.Side, slot], field) };
    }
}
