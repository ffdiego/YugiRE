namespace Joey.Core;

// Console-only location parsing for a card class's ChooseMonster / ChooseSpellTrap step.
// All eligibility and resolution stay in the engine.
public sealed partial class DuelConsoleSession
{
    private bool HasPendingFlipSelection => duel.PendingCardChoice is not null;

    public string PendingChoicePrompt => Queue.PendingDecision is { } decision
        ? $"Decision {decision.Id} requires explicit answer."
        : PendingSummonTrapResponse is not null ? "Pending summon response requires respond-summon."
        : PendingAttackTrapResponse is not null ? "Pending attack response requires respond-attack."
        : HasPendingEndDiscard ? "End Phase requires discard-end INDEX."
        : PendingHandSelection is not null ? "Pending hand selection requires select-hand."
        : duel.PendingCardChoice is not null ? "Pending card effect choice requires select-flip SIDE SLOT."
        : PendingFieldSelection is { Source: CardSelectionSource.Graveyard } ? "Pending revival requires select-revive."
        : "No pending choice.";

    private DuelConsoleResult ReadFlipChoices()
    {
        if (Queue.IsBusy) return new(false, "Wait for the current command.");
        if (duel.PendingCardChoice is not { } choice) return new(false, "No pending card choice.");
        return new(true, string.Join("\n", new[] { $"Side {choice.Owner} chooses for {choice.Source.Name}; " +
                (choice.PicksSpellTrap ? "select-flip SIDE st SLOT|SIDE field" : "select-flip SIDE SLOT") +
                (choice.MayDecline ? "|decline:" : ":") }
            .Concat(choice.Options.Select(o => o.Monster is { } m
                ? $"{m.Side} {m.Slot}: {(m.FaceDown ? "hidden" : m.Card.Id.ToString())}"
                : $"{o.SpellTrap!.Side} {(o.SpellTrap.IsFieldSpell ? "field" : "st " + o.SpellTrap.Slot)}: {(o.SpellTrap.FaceDown ? "hidden" : o.SpellTrap.Card.Id.ToString())}"))));
    }

    private DuelConsoleResult SelectMonsterFlip(string[] words)
    {
        if (duel.PendingCardChoice is not { } choice) return new(false, "No pending card choice.");
        string choiceMessage = "Expected select-flip SIDE SLOT | SIDE st SLOT | SIDE field | decline.";
        bool admitted = words switch
        {
            [_, "decline"] => duel.TryDeclineCardChoice(choice, out choiceMessage, ActionOrigin.Console),
            [_, var s0, "field"] when Side(s0, out int fieldSide) =>
                duel.TrySubmitSpellTrapChoice(choice, fieldSide, 5, out choiceMessage, ActionOrigin.Console),
            [_, var s1, "st", var z1] when Side(s1, out int stSide) && Slot(z1, out int stSlot) =>
                duel.TrySubmitSpellTrapChoice(choice, stSide, stSlot, out choiceMessage, ActionOrigin.Console),
            [_, var s2, var z2] when !choice.PicksSpellTrap && Side(s2, out int monsterSide) && Slot(z2, out int monsterSlot) =>
                duel.TrySubmitCardChoice(choice, monsterSide, monsterSlot, out choiceMessage, ActionOrigin.Console),
            _ => false,
        };
        return new(admitted, choiceMessage, admitted);
    }
}
