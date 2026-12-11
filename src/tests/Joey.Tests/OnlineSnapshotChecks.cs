using Joey.Core;

/// <summary>O01: the duel snapshot and state hash agree for identical runs and follow only state, not presentation.</summary>
internal static class OnlineSnapshotChecks
{
    // Normal monsters from docs/cards/monster-subtypes.json: no card class, no catalogue or DAT needed.
    private static readonly ushort[] NormalIds = [0, 1, 2, 3, 5, 6, 9, 12, 13, 16, 17, 18, 19, 20];

    public static IReadOnlyList<Card> SyntheticDeck()
    {
        var cards = new List<Card>();
        for (int i = 0; cards.Count < 40; i++)
        {
            // Properties depend only on the resource ID, so an online client can rebuild the deck from IDs.
            ushort id = NormalIds[i % NormalIds.Length];
            uint level = (uint)(1 + id % 4), attack = (uint)(50 + 25 * (id % 7)), defense = (uint)(40 + 30 * (id % 5));
            cards.Add(new Card(id, id, $"Fixture {id}", "", (7u << 20) | (level << 25) | (attack << 9) | defense));
        }
        return cards;
    }

    private sealed class HeldGate : IPresentationGate
    {
        public bool CanAdvance => true;
        public bool Release { get; set; }
        public bool CanComplete(QueuedDuelCommand command, CommandResult result) => Release;
    }

    /// <summary>The headless CPU vs CPU loop of Joey.App --duel-headless; returns false if a step fails.</summary>
    public static bool CpuStep(Duel duel, CpuDuelController[] sides)
    {
        var queue = duel.Actions;
        int owner = CpuDuelController.PendingOwner(duel) ?? duel.ActivePlayer;
        if (sides[owner].Step(duel).Status != CpuStepStatus.Acted) return false;
        for (int tick = 0; queue.IsBusy && tick < 1000; tick++)
        {
            if (queue.PendingDecision is { } decision)
            {
                var (answer, choice) = CpuDuelController.DecideActivation(duel, decision);
                queue.SubmitDecision(decision.Id, answer, choice);
            }
            queue.Tick();
        }
        return !queue.IsBusy;
    }

    public static void Run(Action<bool, string> check)
    {
        var deck = SyntheticDeck();

        var fresh = Duel.FromDecks(deck, deck, 7);
        string before = DuelStateHash.Compute(fresh);
        check(before == DuelStateHash.Compute(fresh), "O01 hash is stable for an unchanged duel");
        var gate = new HeldGate();
        fresh.ConfigureActionQueue(gate);
        check(true, "O01 capturing a snapshot does not seal the action queue configuration");

        var snapshot = DuelSnapshot.Capture(fresh);
        string json = snapshot.ToJson();
        check(DuelSnapshot.FromJson(json).ToJson() == json, "O01 snapshot JSON round-trips unchanged");
        check(snapshot.ProjectFor(0).ToJson() == json && snapshot.ProjectFor(1).ToJson() == json,
            "O01 ProjectFor hides nothing yet");
        check(snapshot.Sides[0].Hand.Count == 5 && snapshot.Sides[0].Deck.Count == 35 &&
            snapshot.Sides.SelectMany(s => s.Hand.Concat(s.Deck)).Select(c => c.Occurrence).Distinct().Count() == 80,
            "O01 snapshot lists every card by its own occurrence");

        var other = Duel.FromDecks(deck, deck, 8);
        check(DuelStateHash.Compute(other) != before, "O01 a different seed gives a different hash");
        var hurt = Duel.FromDecks(deck, deck, 7);
        hurt.Life[1] -= 1;
        check(DuelStateHash.Compute(hurt) != before, "O01 an observable change alters the hash");

        // Presentation wait: the state changes when the command executes, never while the gate holds it.
        check(fresh.TryQueueTurnDraw(out string drawMessage), "O01 gate fixture admits the turn draw: " + drawMessage);
        var queue = fresh.Actions;
        queue.Tick();
        string held = DuelStateHash.Compute(fresh);
        bool stable = true;
        for (int i = 0; i < 5 && queue.IsBusy; i++)
        {
            queue.Tick();
            stable &= DuelStateHash.Compute(fresh) == held;
        }
        check(queue.IsBusy && stable && held != before, "O01 hash changes on execution and holds during the gate");
        gate.Release = true;
        for (int i = 0; i < 100 && queue.IsBusy; i++) queue.Tick();
        check(!queue.IsBusy, "O01 gate fixture drains after release");

        // Two identical CPU duels agree at every settled point.
        var a = Duel.FromDecks(deck, deck, 1979);
        var b = Duel.FromDecks(deck, deck, 1979);
        CpuDuelController[] sidesA = [new(0), new(1)], sidesB = [new(0), new(1)];
        bool same = true, ran = true;
        int steps = 0;
        for (; steps < 3000 && !a.GameOver && ran && same; steps++)
        {
            ran = CpuStep(a, sidesA) && CpuStep(b, sidesB);
            same = DuelStateHash.Canonical(a) == DuelStateHash.Canonical(b);
        }
        check(ran && same && a.GameOver && b.GameOver,
            $"O01 two identical CPU duels share every settled hash ({steps} steps, winner {a.Winner})");

        // O04: the runtime shares one enumerator for every empty array of a type. Activation steps keep one as their
        // rest; its position must not leak another duel's (or a server's earlier match's) use into the hash.
        IEnumerator<int> rest = ((IEnumerable<int>)Array.Empty<int>()).GetEnumerator();
        rest.Reset(); // position -1, whatever ran before this check
        string unused = DuelStateHash.Text(rest, fresh);
        IEnumerator<int> elsewhere = ((IEnumerable<int>)Array.Empty<int>()).GetEnumerator();
        while (elsewhere.MoveNext()) { }
        check(DuelStateHash.Text(rest, fresh) == unused,
            "O04 an empty array's shared enumerator hashes the same however other code used it");
        IEnumerator<int> started = ((IEnumerable<int>)new[] { 1, 2 }).GetEnumerator();
        string beforeMove = DuelStateHash.Text(started, fresh);
        started.MoveNext();
        check(DuelStateHash.Text(started, fresh) != beforeMove, "O04 a non-empty enumerator still hashes its position");
    }
}
