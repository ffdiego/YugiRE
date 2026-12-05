using Joey.Core;

namespace Joey.Online;

/// <summary>A message for one side (<see cref="To"/>) or for both (null).</summary>
public sealed record Outbound(int? To, OnlineMessage Message);

/// <summary>A duelist entering a match: a name, a deck and an optional persona (O06).</summary>
public sealed record MatchPlayer(string Name, IReadOnlyList<Card> Main, IReadOnlyList<Card> Fusion, string? Persona = null);

/// <summary>
/// The authoritative match (O02): owns the <see cref="Duel"/>, admits only the side that may act
/// (<see cref="Duel.ExpectedActor"/>), runs the queue with immediate presentation until it settles, and reports
/// every admitted intent and the resulting state hash to both sides. No sockets and no threads: the host calls it
/// from one serial loop per match.
/// </summary>
public sealed class MatchSession
{
    private const int SettleTickLimit = 100_000;
    private readonly IReadOnlyList<MatchPlayer> players;
    private long seq;
    private long lastReportedCommand;
    private bool ended;
    private readonly MatchLog? log;

    /// <param name="log">Receives the readable match log (<see cref="MatchLog"/>), one line per call.</param>
    public MatchSession(string matchId, MatchPlayer first, MatchPlayer second, int seed, Action<string>? log = null)
    {
        MatchId = matchId;
        players = [first, second];
        Seed = seed;
        Duel = Duel.FromDecks(first.Main, second.Main, seed, first.Fusion, second.Fusion);
        Queue = Duel.ConfigureActionQueue(ImmediatePresentationGate.Instance);
        if (log is not null) this.log = new(Duel, Queue, [first.Name, second.Name], log);
    }

    public string MatchId { get; }
    public int Seed { get; }
    public Duel Duel { get; }
    public ActionQueue Queue { get; }
    public long Seq => seq;
    public bool Ended => ended;

    /// <summary>The <see cref="MatchStartedMessage"/> of each side.</summary>
    public IReadOnlyList<Outbound> Start()
    {
        var seats = players.Select((p, side) => new OnlineSeat(side, p.Name,
            new([.. p.Main.Select(c => c.Id)], [.. p.Fusion.Select(c => c.Id)]), p.Persona)).ToArray();
        string Seat(int side) => $"P{side} {players[side].Name}" + (players[side].Persona is { } persona ? $" ({persona})" : "");
        log?.Line($"Match {MatchId}: {Seat(0)} vs {Seat(1)}, seed {Seed}");
        for (int side = 0; side < 2; side++)
            log?.Line($"Opening hand [P{side} {players[side].Name}]: " +
                string.Join(", ", Duel.HandFor(side).Select(c => MatchLog.CardName(c.Name))));
        var snapshot = DuelSnapshot.Capture(Duel);
        string hash = DuelStateHash.Compute(Duel);
        var messages = Enumerable.Range(0, 2)
            .Select(side => new Outbound(side, new MatchStartedMessage(MatchId, side, seats, Seed, snapshot.ProjectFor(side), hash)))
            .ToList();
        // A duel can end at the deal (opening Exodia).
        if (Duel.GameOver) messages.Add(End(MatchEndReason.Duel));
        return messages;
    }

    /// <summary>Handle one message from <paramref name="side"/>.</summary>
    public IReadOnlyList<Outbound> Receive(int side, OnlineMessage message)
    {
        if (message is not SubmitIntentMessage submit)
            return [new(side, new RejectedMessage(0, $"Unexpected message {message.GetType().Name}."))];
        if (ended || Duel.GameOver)
            return [new(side, new RejectedMessage(submit.ClientSeq, "The match has ended."))];
        if (Duel.ExpectedActor != side)
            return [new(side, new RejectedMessage(submit.ClientSeq,
                Duel.ExpectedActor is int actor ? $"It is side {actor}'s move." : "Nobody may act now."))];
        log?.Executed(); // anything the queue did since (normally nothing)
        string? answer = log?.Choice(submit.Intent);
        if (!Duel.Submit(submit.Intent, out string reason, ActionOrigin.Player))
            return [new(side, new RejectedMessage(submit.ClientSeq, reason))];
        if (answer is not null) log!.Say(side, answer);

        seq++;
        var outbound = new List<Outbound> { new(null, new AppliedMessage(seq, side, submit.Intent)) };
        Settle();
        outbound.Add(new(null, new SettledMessage(seq, DuelStateHash.Compute(Duel), Duel.ExpectedActor, TakeExecuted())));
        if (Duel.GameOver) outbound.Add(End(MatchEndReason.Duel));
        return outbound;
    }

    /// <summary>End the match outside the rules (forfeit or disconnect of <paramref name="loser"/>).</summary>
    public IReadOnlyList<Outbound> Abandon(int loser, MatchEndReason reason)
    {
        if (ended) return [];
        ended = true;
        log?.Line($"Match over: P{1 - loser} {players[1 - loser].Name} wins ({reason}, P{loser} {players[loser].Name})");
        return [new(null, new MatchEndedMessage(1 - loser, false, reason))];
    }

    private Outbound End(MatchEndReason reason)
    {
        ended = true;
        log?.Line(Duel.IsDraw ? $"Match over: draw ({reason})" : Duel.Winner is int winner
            ? $"Match over: P{winner} {players[winner].Name} wins (LP {Duel.Life[0]} / {Duel.Life[1]})"
            : $"Match over ({reason})");
        return new(null, new MatchEndedMessage(Duel.Winner, Duel.IsDraw, reason));
    }

    /// <summary>Run the queue until it is idle or waits for a decision.</summary>
    private void Settle()
    {
        for (int i = 0; i < SettleTickLimit; i++)
        {
            if (!Queue.IsBusy) return;
            var tick = Queue.Tick();
            log?.Executed();
            if (tick == ActionTickResult.WaitingForDecision) return;
        }
        throw new InvalidOperationException("The action queue did not settle.");
    }

    private IReadOnlyList<ExecutedCommand> TakeExecuted()
    {
        var executed = ExecutedSince(Queue, lastReportedCommand);
        if (executed.Count > 0) lastReportedCommand = executed[^1].Sequence;
        return executed;
    }

    /// <summary>The executed commands of a queue after <paramref name="after"/>, in the protocol's form.</summary>
    public static IReadOnlyList<ExecutedCommand> ExecutedSince(ActionQueue queue, long after) =>
        [.. queue.Trace.Where(e => e.Stage == ActionTraceStage.Executed && e.Entry.Sequence > after)
            .Select(e => new ExecutedCommand(e.Entry.Sequence, e.Entry.Command.GetType().Name, e.Entry.Command.Side,
                e.Result!.Outcome))];
}
