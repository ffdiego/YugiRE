using Joey.Cards;

namespace Joey.Core;

/// <summary>One field card (a monster or a Spell/Trap) a player may pick for a card's choice step.</summary>
public sealed record CardChoiceOption(CardTarget Target, FieldMonster? Monster, FieldSpellTrap? SpellTrap = null);

/// <summary>A card effect waiting for its chooser to pick a field card (A10).</summary>
public sealed record PendingCardChoice(long Id, int Owner, Card Source, IReadOnlyList<CardChoiceOption> Options,
    Func<CardChoiceOption, int> CpuPreference, bool MayDecline = false)
{
    public bool PicksSpellTrap => Options.Count > 0 && Options[0].SpellTrap is not null;
}

/// <summary>The chooser's answer to a pending card choice (null target: declined).</summary>
internal sealed record ResolveCardChoiceCommand(int Side, long ChoiceId, CardTarget? Target) : DuelCommand(Side);

public sealed partial class DemoDuel
{
    public PendingCardChoice? PendingCardChoice { get; private set; }

    // Where the paused effect resumes once the choice is answered.
    private (Card Source, Action<CardChoiceOption?> Answer, IEnumerator<EffectStep> Steps, Func<ActionContinuationStep>? After)? cardChoiceResume;
    private long nextCardChoiceId;
    private bool admittingCardChoice;

    // Card events raised by state changes; the executor offers responses after each command.
    private readonly List<(DuelEventView View, Card? Card)> raisedEvents = [];

    internal void RaiseEvent(DuelEventView e, Card? card = null) => raisedEvents.Add((e, card));

    private void RaiseMonsterEvent(DuelEventKind kind, int side, int slot, bool specialSummon = false,
        bool flipSummon = false, CardZone? summonedFrom = null)
    {
        if (Monsters[side, slot] is not Card monster) return;
        var view = Monster(side, slot, monster);
        RaiseEvent(new(kind, side)
        {
            Card = view.Card, Monster = view, SpecialSummon = specialSummon, FlipSummon = flipSummon,
            SummonedFrom = summonedFrom,
        }, monster);
    }

    internal void OfferRaisedEvents(IActionCommandSink followups)
    {
        if (raisedEvents.Count == 0) return;
        var events = raisedEvents.ToArray();
        raisedEvents.Clear();
        foreach (var (e, card) in events)
        {
            // The card's own trigger first (e.g. Sangan), then the Trap response window.
            if (card is not null && CardRegistry.For(card.Id) is EffectMonster monster &&
                e.Kind is DuelEventKind.MonsterSentToGraveyard or DuelEventKind.MonsterSummoned or DuelEventKind.MonsterChangedToDefense)
            {
                var ctx = new Joey.Cards.EffectContext(CardEffects.Info(card), e.Side, CardZone.Field, e.ByBattle)
                    { Board = Board(), WasFlipped = e.WasFlipped, SelfOnField = e.Monster };
                var steps = (e.Kind switch
                {
                    DuelEventKind.MonsterSummoned => monster.OnSummoned(ctx, e),
                    DuelEventKind.MonsterChangedToDefense => monster.OnChangedToDefense(ctx),
                    _ => monster.OnSentToGraveyard(ctx),
                }).GetEnumerator();
                int side = e.Side;
                followups.ScheduleContinuation(start => StartMonsterEffect(card, side, steps));
            }
            // Face-up cards that react to the event (continuous triggers), one at a time.
            foreach (var (watcher, at) in EventWatchers())
            {
                var watching = CardRegistry.For(watcher.Id).OnDuelEvent(ActivationContext(watcher, at.Side, at), e).GetEnumerator();
                followups.ScheduleContinuation(start => RunTrigger(watcher, at, watching));
            }
            // No native response window is known for a Life Point gain; only face-up cards hear it.
            if (e.Kind != DuelEventKind.LifePointsGained) OfferEventResponses(e, followups);
        }
    }

    // Triggers of face-up cards that found another effect paused for a choice: they run once
    // that effect has finished, not in the middle of it.
    private readonly List<(Card Card, CardTarget At, IEnumerator<EffectStep> Steps)> deferredTriggers = [];

    private bool EffectPaused => PendingCardSelection is not null || PendingCardChoice is not null;

    private ActionContinuationStep RunTrigger(Card watcher, CardTarget at, IEnumerator<EffectStep> steps,
        Func<ActionContinuationStep>? after = null)
    {
        if (EffectPaused)
        {
            deferredTriggers.Add((watcher, at, steps));
            return after?.Invoke() ?? new([]);
        }
        return TryResolveCardTarget(at, out _, out _) ? RunSteps(watcher, steps, after) : after?.Invoke() ?? new([]);
    }

    private ActionContinuationStep FlushDeferredTriggers(Func<ActionContinuationStep>? after)
    {
        var pending = new Queue<(Card Card, CardTarget At, IEnumerator<EffectStep> Steps)>(deferredTriggers);
        deferredTriggers.Clear();
        ActionContinuationStep Next() => pending.TryDequeue(out var trigger)
            ? RunTrigger(trigger.Card, trigger.At, trigger.Steps, Next)
            : after?.Invoke() ?? new([]);
        return Next();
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
                    !(spell.ClassCode == 21 && TrapEffectsNegated(side)) && Overrides(spell, nameof(CardBehavior.OnDuelEvent)) &&
                    TryCaptureCardTarget(side, DuelZone.SpellTrap, slot, out var at))
                    found.Add((spell, at));
        }
        return found;
    }

    private List<CardChoiceOption> ChoiceOptions(ChooseMonster choose)
    {
        var options = new List<CardChoiceOption>();
        foreach (var monster in Board().Monsters)
            if (!IsMarkedForBattleDestruction(monster.Side, monster.Slot) && choose.Filter(monster) &&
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
        IEnumerator<EffectStep> steps, Func<ActionContinuationStep>? after)
    {
        PendingCardChoice = new(++nextCardChoiceId, chooser, source, options, cpuPreference, optional);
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
