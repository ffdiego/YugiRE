using Joey.Cards;
using Joey.Core;

// Engine-level checks of the generic modifier store: apply, replace, lifetime
// and two-way cleanup. Card data comes from TargetModifierEffects; no per-card rule.
internal static class CardModifierChecks
{
    private const ushort WhileOnFieldSource = 729;  // TargetModifierEffects: Flip, WhileSourceOnField
    private const ushort WhileFaceUpSource = 1332;  // TargetModifierEffects: Summon, WhileSourceFaceUp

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
        check(TargetModifierEffects.For(WhileOnFieldSource) is { Lifetime: ModifierLifetime.WhileSourceOnField } &&
              TargetModifierEffects.For(WhileFaceUpSource) is { Lifetime: ModifierLifetime.WhileSourceFaceUp, OpponentOnly: true },
            "Modifiers: fixture sources carry the expected card data");

        var duel = DemoDuel.FromPartialObservation(1, [], Slots(Monster(24)),
            Slots(Monster(WhileOnFieldSource), Monster(25), Monster(26)), 8000,
            checkpoint: new DuelCheckpoint(2, DemoPhase.Battle));
        var queue = duel.Actions;
        Card first = duel.Monsters[1, 1]!, second = duel.Monsters[1, 2]!;
        var source = Capture(duel, 1, 0);
        var firstTarget = Capture(duel, 1, 1);
        var secondTarget = Capture(duel, 1, 2);
        check(duel.CanAttack(1), "Modifiers: the target can attack before any modifier");

        queue.Enqueue(new ApplyCardModifierCommand(1, source, firstTarget));
        Drain(queue);
        check(duel.Modifiers(first) is [{ Kind: CardModifierKind.CannotAttack } applied] &&
              ReferenceEquals(applied.Source, duel.Monsters[1, 0]) && !duel.CanAttack(1),
            "Modifiers: CannotAttack is stored on the target instance and blocks its attack");

        queue.Enqueue(new ApplyCardModifierCommand(1, source, secondTarget));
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
        var ownTarget = Capture(faceUp, 0, 1);
        var faceUpTarget = Capture(faceUp, 1, 0);
        faceUpQueue.Enqueue(new ApplyCardModifierCommand(0, faceUpSource, ownTarget));
        Drain(faceUpQueue);
        check(faceUp.Modifiers(faceUp.Monsters[0, 1]!).Count == 0,
            "Modifiers: an opponent-only effect cannot bind its own side");
        faceUpQueue.Enqueue(new ApplyCardModifierCommand(0, faceUpSource, faceUpTarget));
        Drain(faceUpQueue);
        check(faceUp.Modifiers(bound).Count == 1 && !faceUp.CanAttack(0),
            "Modifiers: an opponent-only effect binds the opposing target");
        faceUp.MonsterFaceDown[0, 0] = true;
        check(faceUp.Modifiers(bound).Count == 1 && faceUp.CanAttack(0),
            "Modifiers: WhileSourceFaceUp is inactive while its source is face-down");
        faceUp.MonsterFaceDown[0, 0] = false;
        check(!faceUp.CanAttack(0), "Modifiers: the same modifier applies again once the source is face-up");

        faceUpQueue.Enqueue(new DestroyCommand(1, faceUpTarget));
        Drain(faceUpQueue);
        check(faceUp.Modifiers(bound).Count == 0, "Modifiers: a target leaving the field drops its own modifiers");
    }
}
