using System.Reflection;
using System.Text.Json.Serialization;
using Joey.Core;
using Joey.Online;

/// <summary>O02: intents, sender validation and an in-process online match equal to the direct duel.</summary>
internal static class OnlineMatchChecks
{
    // Every public producer overload (input parameters only) that an intent dispatches to. A new public producer
    // must get an intent (Duel.Submit) and an entry here; laboratory edits stay unreachable.
    private static readonly string[] Covered =
    [
        "BeginFusionGate(Int32)", "CancelFusionSummon()", "TryBeginQueuedFusionSelection(DuelZone,Int32)",
        "TryDeclineCardChoice(PendingCardChoice)", "TryQueueActivation(Int32,Boolean)", "TryQueueAttack(Int32,Int32)",
        "TryQueueAttack(Int32,Int32,Boolean&)", "TryQueueBattlePhaseChange(Boolean)", "TryQueueChangePosition(Int32)",
        "TryQueueDeckSearch(PendingCardSelection,Nullable`1)", "TryQueueDeckSearchSpell(DuelZone,Int32)",
        "TryQueueDirectAttack(Int32)", "TryQueueDrawSpell(DuelZone,Int32)", "TryQueueEndTurn()",
        "TryQueueEndTurnDiscard(Int32)", "TryQueueEquipment(CardTarget,CardTarget)",
        "TryQueueEquipment(DuelZone,Int32,Int32,Int32)", "TryQueueFieldSpellActivation(DuelZone,Int32)",
        "TryQueueFinalDestiny(CardTarget,IReadOnlyList`1)",
        "TryQueueFusionSummon(PendingFusionSummon,Int32,IReadOnlyList`1,Nullable`1)",
        "TryQueueGraveyardBanishSummon(CardTarget,Int32,IReadOnlyList`1,Boolean)", "TryQueueHandMonsterEffect(Int32)",
        "TryQueueLifePointSpell(DuelZone,Int32)", "TryQueueMonsterEffect(Int32)", "TryQueueMonsterWipe(DuelZone,Int32)",
        "TryQueueNormalPlacement(Int32,Int32,Boolean,IReadOnlyList`1,Nullable`1)", "TryQueueRaigekiFromHand(Int32)",
        "TryQueueRitualSummon(CardTarget,CardTarget,Int32,IReadOnlyList`1,Boolean)", "TryQueueSpellTrapSet(Int32)",
        "TryQueueSpellTrapWipe(DuelZone,Int32)", "TryQueueTargetedAttack(Int32,Int32)",
        "TryQueueTargetedMonsterSpell(CardTarget,CardTarget)", "TryQueueTargetedMonsterSpell(CardTarget,CardTarget,CardTarget)",
        "TryQueueTargetedSpellTrap(CardTarget,CardTarget)", "TryQueueTemporaryStatModifier(CardTarget,CardTarget)",
        "TryQueueTurnDraw()", "TrySubmitCardChoice(PendingCardChoice,Int32,Int32)",
        "TrySubmitCardChoice(PendingCardChoice,Nullable`1)", "TrySubmitQueuedHandSelection(PendingCardSelection,Nullable`1)",
        "TrySubmitSpellTrapChoice(PendingCardChoice,Int32,Int32)",
        "TrySubmitZoneChoice(PendingCardSelection,IReadOnlyList`1,Boolean)",
    ];

    private static string Signature(MethodInfo method) => method.Name + "(" + string.Join(",", method.GetParameters()
        .Where(p => !(p.IsOut && p.ParameterType == typeof(string).MakeByRefType()) && p.ParameterType != typeof(ActionOrigin))
        .Select(p => p.ParameterType.Name)) + ")";

    private static Func<ushort, Card> Resolver(IEnumerable<Card> cards)
    {
        var byId = cards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        return id => byId[id];
    }

    private sealed record Row(long Sequence, string Command, int Side, CommandOutcome Outcome);

    private static IReadOnlyList<Row> Rows(ActionQueue queue) =>
        [.. MatchSession.ExecutedSince(queue, 0).Select(e => new Row(e.Sequence, e.Command, e.Side, e.Outcome))];

    public static void Run(Action<bool, string> check)
    {
        // Coverage: one intent per public producer overload, nothing else reachable.
        var producers = typeof(Duel).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(m => m.ReturnType == typeof(bool) && m.Name != nameof(Duel.Submit) &&
                m.GetParameters().Any(p => p.IsOut && p.ParameterType == typeof(string).MakeByRefType()))
            .Select(Signature).Order(StringComparer.Ordinal).ToArray();
        var missing = producers.Except(Covered).ToArray();
        var stale = Covered.Except(producers).ToArray();
        check(missing.Length == 0 && stale.Length == 0,
            $"O02 every public producer has an intent (missing: {string.Join(" ", missing)}; stale: {string.Join(" ", stale)})");
        var intentTypes = typeof(DuelIntent).GetCustomAttributes<JsonDerivedTypeAttribute>().Select(a => a.DerivedType).ToArray();
        var declared = typeof(DuelIntent).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(DuelIntent))).ToArray();
        check(declared.All(intentTypes.Contains) && intentTypes.Length == declared.Length &&
            !intentTypes.Any(t => t.Name.Contains("Lab", StringComparison.Ordinal)),
            "O02 every intent is in the JSON list and none is a laboratory edit");

        var deck = OnlineSnapshotChecks.SyntheticDeck();
        var resolve = Resolver(deck);

        // JSON round trip of intents with nested values.
        var target = new CardTarget(new CardOccurrenceId(12), 1, DuelZone.Graveyard);
        DuelIntent[] samples =
        [
            new FusionSummonIntent(2, [new(FusionMaterialZone.Hand, 1), new(FusionMaterialZone.Field, 3)], true),
            new RitualSummonIntent(target, target, 2, [target], false),
            new DecisionIntent(9, EffectDecisionAnswer.Accept, target),
            new NormalPlacementIntent(3, 1, true, [0, 4]),
            new HandSelectionIntent(null),
            new EndTurnIntent(),
        ];
        check(samples.All(intent => OnlineProtocol.Canonical(((SubmitIntentMessage)OnlineProtocol.RoundTrip(
                new SubmitIntentMessage(1, intent))).Intent) == OnlineProtocol.Canonical(intent)),
            "O02 intents round-trip through JSON");

        // Sender validation.
        var session = new MatchSession("checks", new("A", deck, []), new("B", deck, []), 7);
        session.Start();
        string start = DuelStateHash.Compute(session.Duel);
        check(session.Receive(1, new SubmitIntentMessage(1, new TurnDrawIntent())) is [{ To: 1, Message: RejectedMessage }] &&
            DuelStateHash.Compute(session.Duel) == start, "O02 a move out of turn is rejected only to its sender");
        check(session.Receive(0, new SubmitIntentMessage(2, new AttackIntent(0, -1))) is [{ To: 0, Message: RejectedMessage }] &&
            DuelStateHash.Compute(session.Duel) == start, "O02 a move the rules refuse is rejected and changes nothing");
        check(session.Receive(0, new SettledMessage(0, "", null, [])) is [{ Message: RejectedMessage }],
            "O02 a server-only message from a client is rejected");
        var accepted = session.Receive(0, new SubmitIntentMessage(3, new TurnDrawIntent()));
        check(accepted is [{ To: null, Message: AppliedMessage { Seq: 1, Side: 0 } }, { To: null, Message: SettledMessage { Seq: 1 } settled }] &&
            settled.StateHash == DuelStateHash.Compute(session.Duel) && !session.Queue.IsBusy,
            "O02 an accepted move is applied, settled and reported to both sides");
        var direct = Duel.FromDecks(deck, deck, 7);
        check(direct.Submit(new TurnDrawIntent(), out _) && direct.Actions.IsBusy && direct.ExpectedActor is null,
            "O02 nobody may act while the queue runs");

        // A client must not move between an applied message and its settled check (it would queue behind it).
        var paced = new MatchSession("paced", new("A", deck, []), new("B", deck, []), 7);
        var pacedStart = (MatchStartedMessage)paced.Start().Single(o => o.To == 0).Message;
        var mover = new MatchClient(OnlineProtocol.RoundTrip(pacedStart), resolve);
        check(mover.CanAct && mover.Mirror.Submit(new TurnDrawIntent(), out _) && !mover.CanAct && mover.AwaitingConfirmation,
            "O02 a local move holds the mirror until the server answers");
        var answer = paced.Receive(0, OnlineProtocol.RoundTrip(mover.TakeOutgoing().Single()));
        mover.Receive(OnlineProtocol.RoundTrip(answer[0].Message));
        mover.Pump();
        bool heldForCheck = !mover.CanAct && !mover.AwaitingConfirmation && !mover.Queue.IsBusy;
        mover.Receive(OnlineProtocol.RoundTrip(answer[1].Message));
        mover.Pump();
        check(heldForCheck && mover.CanAct && mover.State == MatchClientState.Playing,
            "O02 a client acts again only after the settled check of its last move");

        // Readable match log: card names without spaces, draws, attacks, the end of the match; logging changes nothing.
        check(MatchLog.CardName("Pot of Greed") == "PotOfGreed" && MatchLog.CardName("7 Colored Fish") == "7ColoredFish" &&
            MatchLog.CardName("Harpie's Brother") == "HarpiesBrother" && MatchLog.CardName("Blue-Eyes White Dragon") == "BlueEyesWhiteDragon",
            "O02 the match log writes card names without spaces");
        var lines = new List<string>();
        var logged = LocalMatch.RunCpu(new("Joey", deck, []), new("Mai", deck, []), 1, resolve, log: lines.Add);
        var silent = LocalMatch.RunCpu(new("Joey", deck, []), new("Mai", deck, []), 1, resolve);
        check(lines[0] == "Match local-1: P0 Joey vs P1 Mai, seed 1" && lines[1].StartsWith("Opening hand [P0 Joey]: Fixture", StringComparison.Ordinal) &&
            lines.Any(l => l.StartsWith("T1 [P0 Joey] drew Fixture", StringComparison.Ordinal)) &&
            lines.Any(l => l.Contains("] ended the turn", StringComparison.Ordinal)) &&
            lines.Any(l => l.Contains(" attacks ", StringComparison.Ordinal)) &&
            lines[^1].StartsWith("Match over: P", StringComparison.Ordinal) &&
            DuelStateHash.Compute(logged.Session.Duel) == DuelStateHash.Compute(silent.Session.Duel),
            $"O02 the match log follows the queue and changes nothing ({lines.Count} lines)");

        // In-process matches equal the direct CPU duel.
        foreach (int seed in new[] { 1, 2, 3, 1979 })
        {
            var outcome = LocalMatch.RunCpu(new("A", deck, []), new("B", deck, []), seed, resolve);
            var reference = Duel.FromDecks(deck, deck, seed);
            CpuDuelController[] sides = [new(0), new(1)];
            for (int i = 0; i < 5000 && !reference.GameOver; i++)
                if (!OnlineSnapshotChecks.CpuStep(reference, sides)) break;
            var server = outcome.Session;
            string hash = DuelStateHash.Compute(server.Duel);
            check(outcome.Failure is null && server.Duel.GameOver && reference.GameOver &&
                Rows(server.Queue).SequenceEqual(Rows(reference.Actions)) &&
                hash == DuelStateHash.Compute(reference) &&
                outcome.Clients.All(c => DuelStateHash.Compute(c.Mirror) == hash && c.Result?.Winner == reference.Winner),
                $"O02 seed {seed}: the online match equals the direct duel, origin ignored " +
                $"({outcome.Moves} moves, {outcome.Messages} messages{(outcome.Failure is { } f ? ", " + f : "")})");
        }
    }
}
