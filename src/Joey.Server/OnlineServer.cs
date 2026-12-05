using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Threading.Channels;
using Joey.Core;
using Joey.Online;

namespace Joey.Server;

/// <summary>
/// The online duel server (O03): WebSocket connections, handshake, lobby and one serial loop per match.
/// The rules run only in <see cref="MatchSession"/>; this class moves messages. See docs/architecture/online-mode.md.
/// </summary>
public sealed class OnlineServer
{
    private readonly Dictionary<ushort, Card> catalog;
    private readonly string catalogHash;
    private readonly Action<string> log;
    private readonly object lobbyLock = new();
    private readonly Dictionary<string, (Connection Connection, MatchPlayer Player)> waiting = [];
    private int matchCount;

    /// <summary>The server's default move time limit (appsettings <c>Online:MoveTimeoutSeconds</c>).</summary>
    public static readonly TimeSpan DefaultMoveTimeout = TimeSpan.FromMinutes(5);

    /// <param name="matchLogDirectory">Where each match writes its readable log (<see cref="MatchLog"/>) as
    /// <c>&lt;matchId&gt;.log</c>; null writes none.</param>
    public OnlineServer(IEnumerable<Card> cards, Action<string>? log = null, TimeSpan? moveTimeout = null,
        string? matchLogDirectory = null)
    {
        MoveTimeout = moveTimeout ?? DefaultMoveTimeout;
        MatchLogDirectory = string.IsNullOrWhiteSpace(matchLogDirectory) ? null : Path.GetFullPath(matchLogDirectory);
        var list = cards.ToArray();
        catalog = list.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        catalogHash = OnlineIdentity.CatalogHash(list);
        this.log = log ?? (_ => { });
    }

    public int MatchesStarted => matchCount;

    /// <summary>How long the side that must move (<see cref="Duel.ExpectedActor"/>) has after the server settles; it loses
    /// the match when the time runs out. The clock restarts with every accepted move.</summary>
    public TimeSpan MoveTimeout { get; }

    /// <summary>The folder of the per-match readable logs, or null.</summary>
    public string? MatchLogDirectory { get; }

    /// <summary>Map the WebSocket endpoint <c>/ws</c> and a status page <c>/</c>.</summary>
    public void Map(WebApplication app)
    {
        app.UseWebSockets(new() { KeepAliveInterval = TimeSpan.FromSeconds(30) });
        app.MapGet("/", () => Results.Json(new
        {
            service = "YugiRE online duel server",
            protocol = OnlineProtocol.Version,
            build = OnlineIdentity.Build,
            catalogHash,
            matches = matchCount,
            moveTimeoutSeconds = MoveTimeout.TotalSeconds,
        }));
        app.Map("/ws", async context =>
        {
            if (!context.WebSockets.IsWebSocketRequest) { context.Response.StatusCode = 400; return; }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await HandleAsync(socket, context.RequestAborted);
        });
    }

    public async Task HandleAsync(WebSocket socket, CancellationToken cancellation)
    {
        var connection = new Connection(socket, cancellation);
        try
        {
            if (await connection.ReceiveAsync() is not HelloMessage hello)
            { connection.Fail("The first message must be hello."); return; }
            if (hello.Protocol != OnlineProtocol.Version)
            { connection.Fail($"Protocol {hello.Protocol} is not supported (server: {OnlineProtocol.Version})."); return; }
            if (hello.Build != OnlineIdentity.Build)
            { connection.Fail($"Build {hello.Build} differs from the server's {OnlineIdentity.Build}."); return; }
            if (hello.CatalogHash != catalogHash)
            { connection.Fail("The card catalogue (data.dat) differs from the server's."); return; }

            if (await connection.ReceiveAsync() is not JoinMessage join)
            { connection.Fail("Expected join."); return; }
            if (!OnlineIdentity.TryResolveDeck(join.Deck, catalog, out var main, out var fusion, out string deckError))
            { connection.Fail(deckError); return; }
            Enter(connection, new(OnlineIdentity.CleanName(join.Name), main, fusion), join.Room);

            while (await connection.ReceiveAsync() is { } message)
            {
                if (connection.Match is { } match) match.Post(connection.Side, message);
                else { connection.Fail("Not in a match yet."); return; }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or InvalidDataException or System.Text.Json.JsonException or OperationCanceledException)
        {
            log($"connection: {ex.GetType().Name}: {ex.Message}");
            connection.Fail("Malformed message or broken connection.");
        }
        finally
        {
            Leave(connection);
            connection.Match?.Post(connection.Side, null);
            await connection.Completion;
        }
    }

    private void Enter(Connection connection, MatchPlayer player, string? room)
    {
        string key = (room ?? "").Trim();
        MatchHost? host = null;
        lock (lobbyLock)
        {
            if (waiting.Remove(key, out var opponent))
            {
                int id = Interlocked.Increment(ref matchCount);
                string matchId = $"m{id}-{RandomNumberGenerator.GetHexString(6, lowercase: true)}";
                var file = OpenMatchLog(matchId);
                var session = new MatchSession(matchId, opponent.Player, player, RandomNumberGenerator.GetInt32(1, int.MaxValue),
                    file is null ? null : file.WriteLine);
                host = new MatchHost(session, [opponent.Connection, connection], log, MoveTimeout, file);
            }
            else
            {
                waiting[key] = (connection, player);
            }
        }
        if (host is null) connection.Send(new WaitingMessage(key.Length == 0 ? null : key));
        else host.Start();
    }

    private StreamWriter? OpenMatchLog(string matchId)
    {
        if (MatchLogDirectory is null) return null;
        try
        {
            Directory.CreateDirectory(MatchLogDirectory);
            return new StreamWriter(Path.Combine(MatchLogDirectory, matchId + ".log")) { AutoFlush = true };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            log($"{matchId}: no match log ({ex.Message})");
            return null;
        }
    }

    /// <summary>The readable log file of a match, when <see cref="MatchLogDirectory"/> is set.</summary>
    public string? MatchLogPath(string matchId) =>
        MatchLogDirectory is null ? null : Path.Combine(MatchLogDirectory, matchId + ".log");

    private void Leave(Connection connection)
    {
        lock (lobbyLock)
            foreach (var entry in waiting.Where(e => e.Value.Connection == connection).ToArray())
                waiting.Remove(entry.Key);
    }

    /// <summary>One client socket: a single writer task sends queued messages in order.</summary>
    private sealed class Connection
    {
        private readonly WebSocket socket;
        private readonly CancellationToken cancellation;
        private readonly Channel<OnlineMessage> outgoing = Channel.CreateUnbounded<OnlineMessage>(new() { SingleReader = true });

        public Connection(WebSocket socket, CancellationToken cancellation)
        {
            this.socket = socket;
            this.cancellation = cancellation;
            Completion = Task.Run(WriteAsync);
        }

        public Task Completion { get; }
        public volatile MatchHost? Match;
        public int Side;

        public Task<OnlineMessage?> ReceiveAsync() => OnlineSocket.ReceiveAsync(socket, cancellation);

        public void Send(OnlineMessage message) => outgoing.Writer.TryWrite(message);

        public void Close() => outgoing.Writer.TryComplete();

        public void Fail(string reason)
        {
            Send(new ErrorMessage(reason));
            Close();
        }

        private async Task WriteAsync()
        {
            try
            {
                await foreach (var message in outgoing.Reader.ReadAllAsync(cancellation))
                    await OnlineSocket.SendAsync(socket, message, cancellation);
                if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                    await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", cancellation);
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
        }
    }

    /// <summary>The serial loop of one match: socket readers post here, only this loop touches the duel.</summary>
    private sealed class MatchHost
    {
        private readonly MatchSession session;
        private readonly Connection[] connections;
        private readonly Action<string> log;
        private readonly TimeSpan moveTimeout;
        // A message from a side, a disconnect (null message), or a clock that ran out (Clock = the move it timed).
        private readonly Channel<(int Side, OnlineMessage? Message, long? Clock)> inbox =
            Channel.CreateUnbounded<(int, OnlineMessage?, long?)>(new() { SingleReader = true });
        private long clockSeq = -1;
        private readonly StreamWriter? matchLog;

        public MatchHost(MatchSession session, Connection[] connections, Action<string> log, TimeSpan moveTimeout,
            StreamWriter? matchLog)
        {
            this.matchLog = matchLog;
            this.moveTimeout = moveTimeout;
            this.session = session;
            this.connections = connections;
            this.log = log;
            for (int side = 0; side < 2; side++)
            {
                connections[side].Side = side;
                connections[side].Match = this;
            }
        }

        /// <summary>A message from a side, or null when that side disconnected.</summary>
        public void Post(int side, OnlineMessage? message) => inbox.Writer.TryWrite((side, message, null));

        public void Start()
        {
            log($"{session.MatchId}: started, seed {session.Seed}");
            _ = Task.Run(RunAsync);
        }

        private async Task RunAsync()
        {
            try
            {
                Route(session.Start());
                await foreach (var (side, message, clock) in inbox.Reader.ReadAllAsync())
                {
                    if (session.Ended) break;
                    if (clock is long timed)
                    {
                        // Only the clock of the current position counts: an accepted move since then restarted it.
                        if (timed == session.Seq) Route(session.Abandon(side, MatchEndReason.Timeout));
                        continue;
                    }
                    Route(message is null ? session.Abandon(side, MatchEndReason.Disconnect) : session.Receive(side, message));
                }
            }
            catch (Exception ex)
            {
                // A rules fault: end the match for both instead of leaving it hanging.
                log($"{session.MatchId}: fault: {ex}");
                foreach (var connection in connections) connection.Send(new ErrorMessage("The match stopped on a server error."));
            }
            finally
            {
                log($"{session.MatchId}: ended, winner {session.Duel.Winner?.ToString() ?? "-"}, {session.Seq} moves");
                matchLog?.Dispose();
                foreach (var connection in connections) connection.Close();
            }
        }

        private void Route(IReadOnlyList<Outbound> outbound)
        {
            foreach (var o in outbound)
                for (int side = 0; side < 2; side++)
                    if (o.To is null || o.To == side) connections[side].Send(o.Message);
            if (session.Ended) { inbox.Writer.TryComplete(); return; }
            StartClock();
        }

        /// <summary>Start the move clock of the side that must act, once per accepted move (a rejected one keeps it running).</summary>
        private void StartClock()
        {
            if (clockSeq == session.Seq || session.Duel.ExpectedActor is not int actor) return;
            long seq = clockSeq = session.Seq;
            _ = Task.Delay(moveTimeout).ContinueWith(_ => inbox.Writer.TryWrite((actor, null, seq)), TaskScheduler.Default);
        }
    }
}
