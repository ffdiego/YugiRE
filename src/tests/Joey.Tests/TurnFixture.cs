using Joey.Core;

// Test preparation uses the real scheduler. Keep every setup command in the
// trace; callers configure any presentation gate before the first admission.
internal static class TurnFixture
{
    internal static bool End(DemoDuel duel, out string message)
    {
        if (!duel.TryQueueEndTurn(out message, ActionOrigin.Test)) return false;
        var queue = duel.Actions;
        for (int tick = 0; tick < 1000 && queue.IsBusy; tick++)
            TickDecliningActivations(queue);
        if (queue.IsBusy || queue.Fault is not null)
            throw new InvalidOperationException("Fixture end-turn queue did not drain.");
        return true;
    }

    internal static bool Battle(DemoDuel duel, bool enterBattle, out string message)
    {
        if (!duel.TryQueueBattlePhaseChange(enterBattle, out message, ActionOrigin.Test)) return false;
        var queue = duel.Actions;
        for (int tick = 0; tick < 1000 && queue.IsBusy; tick++)
            TickDecliningActivations(queue);
        if (queue.IsBusy || queue.Fault is not null)
            throw new InvalidOperationException("Fixture battle-phase queue did not drain.");
        return duel.Phase == (enterBattle ? DemoPhase.Battle : DemoPhase.Main);
    }

    // Passing the turn answers "no" to activation prompts; other decisions stay explicit.
    private static void TickDecliningActivations(ActionQueue queue)
    {
        if (queue.PendingDecision is { Kind: EffectDecisionKind.ActivateCard } offer)
            queue.SubmitDecision(offer.Id, EffectDecisionAnswer.Decline);
        queue.Tick();
    }

    internal static void Advance(DemoDuel duel)
    {
        int turn = duel.Turn;
        if (!End(duel, out var message) || duel.Turn != turn + 1)
            throw new InvalidOperationException("Fixture turn did not advance: " + message);
    }

    // Normal Summon/Set fixtures admit the same typed placement as the App and
    // CPU, with Test origin, and drain it. Pending responses or searches stay open.
    internal static bool Summon(DemoDuel duel, int index, int player, int zone, bool monsterZone,
        out string message, IReadOnlyList<int>? tributeZones = null, bool faceDown = false)
    {
        if (player != duel.ActivePlayer || !monsterZone)
        {
            message = "Choose an empty monster zone on the active player's side.";
            return false;
        }
        return Drain(duel, duel.TryQueueNormalPlacement(index, zone, faceDown, out message, tributeZones,
            ActionOrigin.Test), "normal placement");
    }

    internal static bool SummonLeftmost(DemoDuel duel, int index, bool faceDown, out string message,
        IReadOnlyList<int>? tributes = null) =>
        Summon(duel, index, duel.ActivePlayer, duel.FirstFreeMonsterZone(tributes), true, out message, tributes, faceDown);

    internal static bool SetFromHand(DemoDuel duel, int index, out string message, IReadOnlyList<int>? tributes = null)
    {
        if (index >= 0 && index < duel.Hand.Count && duel.Hand[index].IsMonster)
            return SummonLeftmost(duel, index, true, out message, tributes);
        return Drain(duel, duel.TryQueueSpellTrapSet(index, out message, ActionOrigin.Test), "spell/trap set");
    }

    internal static bool ChangePosition(DemoDuel duel, int zone, out string message) =>
        Drain(duel, duel.TryQueueChangePosition(zone, out message, ActionOrigin.Test), "position change");

    // Set activation dispatches to the same queued producers as the App:
    // Fusion opens its queued selection; other families admit their command.
    internal static bool ActivateSet(DemoDuel duel, int zone, out string message)
    {
        if (zone is >= 0 and < 5 && duel.Spells[duel.ActivePlayer, zone] is { } card && FusionRules.Supports(card))
            return duel.TryBeginQueuedFusionSelection(DuelZone.SpellTrap, zone, out message);
        return Drain(duel, duel.TryQueueActivation(zone, fromSet: true, out message, ActionOrigin.Test), "Set activation");
    }

    internal static bool ActivateSetField(DemoDuel duel, out string message) =>
        Drain(duel, duel.TryQueueFieldSpellActivation(DuelZone.FieldSpell, 0, out message, ActionOrigin.Test),
            "Field Spell activation");

    private static bool Drain(DemoDuel duel, bool admitted, string what)
    {
        if (!admitted) return false;
        var queue = duel.Actions;
        for (int tick = 0; tick < 1000 && queue.IsBusy; tick++)
            queue.Tick();
        if (queue.IsBusy || queue.Fault is not null)
            throw new InvalidOperationException($"Fixture {what} queue did not drain.");
        return true;
    }
}
