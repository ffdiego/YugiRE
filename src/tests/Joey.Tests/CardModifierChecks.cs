using Joey.Cards;
using Joey.Core;

// Engine-level checks of the generic modifier store: apply, replace, lifetime
// and two-way cleanup. The lifetime comes with the command (a card's PreventAttack step).
internal static class CardModifierChecks
{
    private const ushort WhileOnFieldSource = 729;
    private const ushort WhileFaceUpSource = 1332;

    private static Card Monster(ushort id, int attack = 1000) =>
        new(id, id, $"Monster {id}", "", (1u << 20) | (4u << 25) | ((uint)attack / 10 << 9));

    private static Card?[] Slots(params Card?[] cards) => [.. cards, .. new Card?[5 - cards.Length]];

    private static void Drain(ActionQueue queue)
    {
        for (int tick = 0; tick < 100 && queue.IsBusy; tick++) queue.Tick();
        if (queue.IsBusy) throw new InvalidOperationException("Modifier fixture queue did not drain.");
    }

    private static CardTarget Capture(DemoDuel duel, int side, int slot) =>
        duel.TryCaptureCardTarget(side, DuelZone.Monster, slot, out var target)
            ? target : throw new InvalidOperationException("Untracked modifier fixture monster.");

    public static void Run(Action<bool, string> check)
    {
        var duel = DemoDuel.FromPartialObservation(1, [], Slots(Monster(24)),
            Slots(Monster(WhileOnFieldSource), Monster(25), Monster(26)), 8000,
            checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
        var queue = duel.Actions;
        Card first = duel.Monsters[1, 1]!, second = duel.Monsters[1, 2]!;
        var source = Capture(duel, 1, 0);
        var firstTarget = Capture(duel, 1, 1);
        var secondTarget = Capture(duel, 1, 2);
        check(duel.CanAttack(1), "Modifiers: the target can attack before any modifier");

        queue.Enqueue(new ApplyCannotAttackCommand(1, source, firstTarget, ModifierLifetime.WhileSourceOnField));
        Drain(queue);
        check(duel.Modifiers(first) is [CannotAttackModifier applied] &&
              ReferenceEquals(applied.Source, duel.Monsters[1, 0]) && !duel.CanAttack(1),
            "Modifiers: CannotAttack is stored on the target instance and blocks its attack");

        queue.Enqueue(new ApplyCannotAttackCommand(1, source, secondTarget, ModifierLifetime.WhileSourceOnField));
        Drain(queue);
        check(duel.Modifiers(first).Count == 0 && duel.Modifiers(second).Count == 1 &&
              duel.CanAttack(1) && !duel.CanAttack(2),
            "Modifiers: a new designation from the same source replaces the previous one");

        queue.Enqueue(new DestroyCommand(1, source));
        Drain(queue);
        check(duel.Monsters[1, 0] is null && duel.Modifiers(second).Count == 0 && duel.CanAttack(2),
            "Modifiers: the source leaving the field clears what it applied");

        var faceUp = DemoDuel.FromPartialObservation(1, [], Slots(Monster(WhileFaceUpSource), Monster(27)),
            Slots(Monster(25), Monster(26)), 8000, checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
        var faceUpQueue = faceUp.Actions;
        Card bound = faceUp.Monsters[1, 0]!;
        var faceUpSource = Capture(faceUp, 0, 0);
        var faceUpTarget = Capture(faceUp, 1, 0);
        faceUpQueue.Enqueue(new ApplyCannotAttackCommand(0, faceUpSource, faceUpTarget, ModifierLifetime.WhileSourceFaceUp));
        Drain(faceUpQueue);
        check(faceUp.Modifiers(bound).Count == 1 && !faceUp.CanAttack(0),
            "Modifiers: the modifier binds the opposing target");
        faceUp.MonsterFaceDown[0, 0] = true;
        check(faceUp.Modifiers(bound).Count == 1 && faceUp.CanAttack(0),
            "Modifiers: WhileSourceFaceUp is inactive while its source is face-down");
        faceUp.MonsterFaceDown[0, 0] = false;
        check(!faceUp.CanAttack(0), "Modifiers: the same modifier applies again once the source is face-up");

        faceUpQueue.Enqueue(new DestroyCommand(1, faceUpTarget));
        Drain(faceUpQueue);
        check(faceUp.Modifiers(bound).Count == 0, "Modifiers: a target leaving the field drops its own modifiers");

        CheckStatsAndPositionLock(check);
    }

    private static void CheckStatsAndPositionLock(Action<bool, string> check)
    {
        var duel = DemoDuel.FromPartialObservation(0, [], Slots(Monster(24, 1000)), Slots(Monster(25, 1000)), 8000,
            side1Deck: [Monster(26)], side0Deck: [Monster(27)]);
        Card own = duel.Monsters[0, 0]!;
        duel.AddStat(own, 300, 300, untilEndOfTurn: true);
        duel.AddStat(own, 100, 0, untilEndOfTurn: false);
        check(duel.AttackValue(0, 0) == 1400 && duel.Modifiers(own).Count == 2,
            "Modifiers: temporary and persistent stat changes add up");
        TurnFixture.Advance(duel);
        check(duel.AttackValue(0, 0) == 1100 && duel.Modifiers(own) is [StatModifier { UntilEndOfTurn: false }],
            "Modifiers: end of turn expires only the temporary change");

        Card nextActive = duel.Monsters[1, 0]!; // side 1 is active after the first turn advance
        check(duel.CanChangePosition(0), "Modifiers: position change allowed before a lock");
        duel.SetModifier(nextActive, new PositionLockModifier(duel.Turn));
        duel.SetModifier(nextActive, new PositionLockModifier(duel.Turn + 1));
        check(!duel.CanChangePosition(0) && duel.Modifiers(nextActive) is [PositionLockModifier { ThroughTurn: var through }] &&
              through == duel.Turn + 1, "Modifiers: a position lock blocks the change and a new lock replaces it");
        TurnFixture.Advance(duel);
        TurnFixture.Advance(duel);
        check(duel.CanChangePosition(0) && duel.Modifiers(nextActive).Count == 1,
            "Modifiers: an expired lock no longer applies");

        // A stat change "until the end of the opponent's next turn" survives the owner's End Phase and ends with the next one.
        var span = DemoDuel.FromPartialObservation(0, [], Slots(Monster(30)), Slots(), 8000,
            side0Deck: Enumerable.Repeat(Monster(32), 5).ToArray(), side1Deck: Enumerable.Repeat(Monster(33), 5).ToArray());
        var spanQueue = span.Actions;
        spanQueue.Enqueue(new ApplyStatChangeCommand(0, Capture(span, 0, 0), 300, 0, false, ThroughTurn: span.Turn + 1), ActionOrigin.Test);
        Drain(spanQueue);
        bool boosted = span.AttackValue(0, 0) == 1300;
        span.TryQueueEndTurn(out _, ActionOrigin.Test); Drain(spanQueue);
        bool survivesOwnEnd = span.AttackValue(0, 0) == 1300;
        span.TryQueueTurnDraw(out _, ActionOrigin.Test); Drain(spanQueue);
        span.TryQueueEndTurn(out _, ActionOrigin.Test); Drain(spanQueue);
        check(boosted && survivesOwnEnd && span.AttackValue(0, 0) == 1000,
            "Modifiers: a stat change through the opponent's next turn lasts across the owner's End Phase and expires after it");
    }
}
