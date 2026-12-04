namespace Joey.Core;

public sealed record MonsterControlTransfer(Card Card, CardOccurrenceId Occurrence, int OriginalOwner,
    int FromSide, int FromSlot, int ToSide, int ToSlot, bool FaceDown, bool Defense);

public sealed partial class Duel
{
    public event Action<MonsterControlTransfer>? MonsterControlTransferred;

    private int FreeControlSlot(int side)
    {
        for (int slot = 0; slot < 5; slot++)
            if (ZoneFree(side, slot)) return slot;
        return -1;
    }

    private bool CanTransferControl(CardTarget source, int destination) =>
        destination is 0 or 1 && source.Side != destination && source.Zone == DuelZone.Monster &&
        TryResolveCardTarget(source, out int slot, out _) &&
        !IsMarkedForBattleDestruction(source.Side, slot) && FreeControlSlot(destination) >= 0;

    private CommandResult TransferControl(TransferMonsterControlCommand command)
    {
        var source = command.Source;
        int from = source.Side, to = command.Destination;
        if (command.ReturnTurn is int turn && turn < Turn ||
            !CanTransferControl(source, to) || !TryResolveCardTarget(source, out int slot, out var card))
            return new(CommandOutcome.Skipped, "Control transfer source or destination is unavailable.");

        int destination = FreeControlSlot(to);
        Monsters[to, destination] = card;
        bool hidden = MonsterFaceDown[to, destination] = MonsterFaceDown[from, slot];
        bool defense = DefensePosition[to, destination] = DefensePosition[from, slot];
        MonsterWasFlipped[to, destination] = MonsterWasFlipped[from, slot];
        MonsterSummonTurn[to, destination] = MonsterSummonTurn[from, slot];
        changedPosition[to, destination] = changedPosition[from, slot];
        attackDeclarations[to, destination] = attackDeclarations[from, slot];
        ResetMonsterSlot(from, slot);

        for (int i = 0; i < equipment.Count; i++)
            if (ReferenceEquals(equipment[i].TargetCard, card))
                equipment[i] = equipment[i] with { TargetPlayer = to, TargetZone = destination };

        // Modifiers follow the instance across controllers; only the return is replaced.
        if (command.ReturnTurn is int expires)
            SetModifier(card, new ControlReturnModifier(to, from, expires));
        else
            RemoveModifiers(modifier => modifier is ControlReturnModifier, card);

        MonsterControlTransferred?.Invoke(new(card, source.Occurrence, OwnerOr(card, from),
            from, slot, to, destination, hidden, defense));
        var view = Monster(to, destination, card);
        RaiseEvent(new(Joey.Cards.DuelEventKind.MonsterControlChanged, to)
            { Card = view.Card, Monster = view, FieldSide = from, CardOwner = OwnerOr(card, from) }, card);
        return new(CommandOutcome.Applied);
    }

    private ReturnMonsterControlCommand? PlanControlReturn(int endingPlayer, int turn)
    {
        for (int controller = 0; controller < 2; controller++)
        for (int slot = 0; slot < 5; slot++)
            if (Monsters[controller, slot] is Card card &&
                Modifier<ControlReturnModifier>(card) is { } pending &&
                pending.Controller == controller && pending.Turn == turn &&
                TryCaptureCardTarget(controller, DuelZone.Monster, slot, out var target))
                return new(endingPlayer, target, turn);
        return null;
    }
}
