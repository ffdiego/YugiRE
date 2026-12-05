using Joey.Core;

namespace Joey.Online;

/// <summary>Wraps the host's presentation gate and keeps the queue from running while a local move is unconfirmed.</summary>
public sealed class HoldingGate(IPresentationGate inner) : ICommandPresentationGate
{
    public bool Hold { get; set; }
    public bool CanAdvance => !Hold && inner.CanAdvance;
    public bool CanComplete(QueuedDuelCommand command, CommandResult result) => inner.CanComplete(command, result);
    public void OnStarting(QueuedDuelCommand command) => (inner as ICommandPresentationGate)?.OnStarting(command);
}

public enum MatchClientState { Playing, Ended, Desynced }

/// <summary>
/// One side's copy of the match (O02, phase 1 of docs/architecture/online-mode.md). The mirror duel is built from
/// the same decks and seed as the server's. A local participant (UI or CPU) plays on <see cref="Mirror"/> through
/// <see cref="Duel.Submit"/>: the admitted intent goes to the server and the queue stays held until the server's
/// <see cref="AppliedMessage"/> confirms it, so nothing executes before the server accepts it. The opponent's
/// intents are applied in order once the mirror has settled, and every <see cref="SettledMessage"/> is checked
/// against the mirror's own hash and executed commands.
/// </summary>
public sealed class MatchClient
{
    private readonly Queue<OnlineMessage> inbox = new();
    private readonly List<OnlineMessage> outbox = [];
    private readonly HoldingGate gate;
    private DuelIntent? unconfirmed;
    private long clientSeq;
    private long lastComparedCommand;
    private bool applyingRemote;
    private bool settled = true;
    // An applied move whose settled check has not arrived yet: acting now would queue a move behind that check.
    private bool awaitingCheck;

    public MatchClient(MatchStartedMessage start, Func<ushort, Card> resolve, IPresentationGate? presentation = null)
    {
        Start = start;
        Side = start.YourSide;
        Seat Build(int side)
        {
            var deck = start.Seats.Single(s => s.Side == side).Deck;
            return new([.. deck.Main.Select(resolve)], [.. deck.Fusion.Select(resolve)]);
        }
        var first = Build(0);
        var second = Build(1);
        Mirror = Duel.FromDecks(first.Main, second.Main, start.Seed, first.Fusion, second.Fusion);
        gate = new(presentation ?? ImmediatePresentationGate.Instance);
        Queue = Mirror.ConfigureActionQueue(gate);
        Mirror.IntentAdmitted += OnAdmitted;
        if (DuelStateHash.Compute(Mirror) != start.StateHash)
            Desync("The starting duel differs from the server's (decks, catalogue or build).");
    }

    private sealed record Seat(IReadOnlyList<Card> Main, IReadOnlyList<Card> Fusion);

    public MatchStartedMessage Start { get; }
    public int Side { get; }
    public Duel Mirror { get; }
    public ActionQueue Queue { get; }
    public MatchClientState State { get; private set; } = MatchClientState.Playing;
    public string? DesyncReason { get; private set; }
    public MatchEndedMessage? Result { get; private set; }
    public long LastSeq { get; private set; }
    public bool AwaitingConfirmation => unconfirmed is not null;

    /// <summary>A spectator's copy (O08): it follows both sides and never moves.</summary>
    public bool IsSpectator => Side == OnlineProtocol.SpectatorSide;

    /// <summary>The local participant may move: nothing pending from the server and the mirror waits on this side.</summary>
    public bool CanAct => State == MatchClientState.Playing && unconfirmed is null && settled && !awaitingCheck &&
        inbox.Count == 0 && Mirror.ExpectedActor == Side;

    public void Receive(OnlineMessage message) => inbox.Enqueue(message);

    public IReadOnlyList<OnlineMessage> TakeOutgoing()
    {
        var messages = outbox.ToArray();
        outbox.Clear();
        return messages;
    }

    /// <summary>Advance the mirror's queue (as far as the presentation gate lets it) and handle the messages it is ready for.
    /// Call once per frame, or in a loop for an immediate gate.</summary>
    public void Pump(int maxTicks = 100_000)
    {
        for (int round = 0; round < 10_000 && State != MatchClientState.Desynced; round++)
        {
            Advance(maxTicks);
            if (inbox.Count == 0 || !ReadyFor(inbox.Peek())) return;
            Handle(inbox.Dequeue());
        }
    }

    private void Advance(int maxTicks)
    {
        if (unconfirmed is not null) return;
        for (int i = 0; i < maxTicks; i++)
        {
            if (!Queue.IsBusy) { settled = true; return; }
            switch (Queue.Tick())
            {
                case ActionTickResult.Idle:
                case ActionTickResult.WaitingForDecision:
                    settled = true;
                    return;
                case ActionTickResult.Blocked:
                    return; // the presentation is still showing a command
            }
        }
    }

    private bool ReadyFor(OnlineMessage message) => message switch
    {
        AppliedMessage applied when applied.Side == Side && unconfirmed is not null => true,
        RejectedMessage or MatchEndedMessage => true,
        _ => settled && unconfirmed is null,
    };

    private void Handle(OnlineMessage message)
    {
        switch (message)
        {
            case AppliedMessage applied:
                if (applied.Seq != LastSeq + 1) { Desync($"Expected match message {LastSeq + 1}, got {applied.Seq}."); return; }
                LastSeq = applied.Seq;
                if (unconfirmed is not null)
                {
                    if (applied.Side != Side || OnlineProtocol.Canonical(applied.Intent) != OnlineProtocol.Canonical(unconfirmed))
                    {
                        Desync("The server applied a different move than the one this side sent.");
                        return;
                    }
                    unconfirmed = null;
                    gate.Hold = false;
                }
                else if (applied.Side == Side)
                {
                    Desync("The server applied a move this side did not send.");
                    return;
                }
                else
                {
                    applyingRemote = true;
                    bool admitted;
                    string reason;
                    try { admitted = Mirror.Submit(applied.Intent, out reason, ActionOrigin.Player); }
                    finally { applyingRemote = false; }
                    if (!admitted) { Desync("The opponent's move is not legal on this copy: " + reason); return; }
                }
                settled = false;
                awaitingCheck = true;
                break;
            case SettledMessage check:
                awaitingCheck = false;
                if (check.Seq != LastSeq) { Desync($"Settled {check.Seq} does not follow move {LastSeq}."); return; }
                var executed = MatchSession.ExecutedSince(Queue, lastComparedCommand);
                if (!executed.SequenceEqual(check.Executed))
                {
                    Desync($"Executed commands differ after move {check.Seq}.");
                    return;
                }
                if (executed.Count > 0) lastComparedCommand = executed[^1].Sequence;
                string hash = DuelStateHash.Compute(Mirror);
                if (hash != check.StateHash) { Desync($"State hash differs after move {check.Seq}."); return; }
                if (Mirror.ExpectedActor != check.ExpectedActor) Desync($"Next actor differs after move {check.Seq}.");
                break;
            case RejectedMessage rejected:
                // The mirror already admitted the move, so it can no longer follow the server (resync is O05).
                if (unconfirmed is not null) Desync($"The server rejected move {rejected.ClientSeq}: {rejected.Reason}");
                break;
            case MatchEndedMessage ended:
                Result = ended;
                if (State == MatchClientState.Playing) State = MatchClientState.Ended;
                break;
        }
    }

    private void OnAdmitted(AdmittedIntent admitted)
    {
        if (applyingRemote) return;
        if (State != MatchClientState.Playing) return;
        if (IsSpectator) { Desync("A spectator cannot move."); return; }
        if (unconfirmed is not null) { Desync("A second local move was admitted before the first was confirmed."); return; }
        unconfirmed = admitted.Intent;
        gate.Hold = true;
        settled = false;
        outbox.Add(new SubmitIntentMessage(++clientSeq, admitted.Intent));
    }

    private void Desync(string reason)
    {
        State = MatchClientState.Desynced;
        DesyncReason ??= reason;
    }
}
