using Joey.Core;
using Joey.Online;
using Raylib_cs;

/// <summary>
/// The App as an online client (O04). <c>--online=ws://host:5180/ws</c> joins the server with
/// <c>--name=</c>, the deck of <c>--deck=</c> (or a random one) and an optional <c>--room=</c>. The duel on screen is
/// the <see cref="MatchClient"/>'s mirror: every local move goes through <see cref="Duel.Submit"/>, waits for the
/// server, and the opponent's moves arrive as intents replayed on the mirror and presented by the usual gate.
/// <c>--online-trace=path</c> writes every protocol message, one JSON per line. <c>--online-cpu</c> lets Joey's CPU play the local seat (scripted checks); <c>--online-exit</c> quits when the
/// match ends, with exit code 0 only for a match that ended without a desync.
/// </summary>
static partial class Game
{
    sealed record OnlineOptions(Uri Server, string Name, string? Room, string? Persona, bool LocalCpu, bool ExitAtEnd,
        string? TracePath);

    sealed class OnlineDuel(OnlineConnection connection, OnlineOptions options)
    {
        public OnlineConnection Connection { get; } = connection;
        public OnlineOptions Options { get; } = options;
        public MatchClient? Client { get; set; }
        public int Side => Client?.Side ?? 0;
        public bool LocalCpu => Options.LocalCpu;
        public string Status { get; set; } = "Connecting...";
        public int Moves { get; set; }
        public TimeSpan EndedFor { get; set; }
        public bool Reported { get; set; }
        // The server closes the socket right after matchEnded, usually before this App has shown the last moves.
        public bool EndReceived { get; set; }
    }

    static OnlineDuel? online;
    static IReadOnlyList<Card> onlineCatalog = [];
    static OnlineOptions? onlineOptions;
    static int? onlineExitCode;

    /// <summary>Online, the local seat may act only when the server has confirmed everything and waits on it.</summary>
    static bool OnlineInputOpen => online is null || online.Client?.CanAct == true;

    static OnlineOptions? ParseOnlineOptions(string[] args)
    {
        if (Option(args, "--online=") is not string url) return null;
        string? persona = Option(args, "--persona=");
        bool localCpu = args.Contains("--online-cpu");
        return new(new Uri(url), Option(args, "--name=") ?? Environment.UserName,
            Option(args, "--room="), persona is null or "none" ? (localCpu ? "joey" : null) : persona,
            localCpu, args.Contains("--online-exit"), Option(args, "--online-trace="));
    }

    static OnlineDeck OnlineDeckToPlay()
    {
        if (useImportedDeck && deckGroups.Length > 0)
            return new([.. deckGroups[0].Select(c => c.Id)],
                [.. deckGroups[DeckFile.FusionGroup].Where(FusionRules.IsFusionMonster).Select(c => c.Id)]);
        var (deck, fusion) = RandomDeck.Create(playableCards, Random.Shared);
        return new([.. deck.Select(c => c.Id)], [.. fusion.Select(c => c.Id)]);
    }

    static void StartOnline(OnlineOptions options)
    {
        LeaveOnline();
        screen = "online";
        try
        {
            var join = new JoinMessage(options.Name, OnlineDeckToPlay(), options.Room, options.Persona);
            var connection = OnlineConnection.OpenAsync(options.Server, onlineCatalog, join,
                options.TracePath is { } tracePath ? new StreamWriter(tracePath) : null).WaitAsync(TimeSpan.FromSeconds(10))
                .GetAwaiter().GetResult();
            online = new(connection, options) { Status = "Joining..." };
        }
        catch (Exception ex) when (ex is System.Net.WebSockets.WebSocketException or TimeoutException or
            HttpRequestException or InvalidOperationException or IOException)
        {
            online = null;
            duelStartError = $"Could not reach {options.Server}: {ex.Message}";
            Console.Error.WriteLine("online: " + duelStartError);
            if (options.ExitAtEnd) onlineExitCode = 1;
        }
    }

    static void LeaveOnline()
    {
        if (online is null) return;
        online.Connection.Dispose();
        online = null;
        cpuOpponent = null;
        fixedViewPlayer = null;
    }

    /// <summary>The lobby: waiting for the server to pair this seat. The match starts on <see cref="MatchStartedMessage"/>.</summary>
    static void DrawOnlineLobby()
    {
        Raylib.DrawTexture(graphics.Texture(@"j\list\list_bg.bmp"), 0, 0, Color.White);
        Label("ONLINE DUEL", 225, 20, 26, Gold);
        if (online is not { } match)
        {
            Wrap(duelStartError.Length > 0 ? duelStartError : "Not connected.", 225, 80, 540, 20);
            if (Button("< Menu", 8, 8, 100, 30)) screen = "menu";
            return;
        }
        Label($"Server: {match.Options.Server}", 225, 80, 16, Color.Black);
        Label($"Name: {match.Options.Name}" + (match.Options.Room is { } room ? $"   Room: {room}" : ""), 225, 104, 16, Color.Black);
        Wrap(match.Status, 225, 140, 540, 20);
        if (Button("< Menu", 8, 8, 100, 30))
        {
            LeaveOnline();
            screen = "menu";
            return;
        }
        while (online is not null && online.Client is null && match.Connection.TryTake(out var received))
        {
            switch (received)
            {
                case WaitingMessage waiting:
                    match.Status = waiting.Room is { } waitingRoom ? $"Waiting for an opponent in room {waitingRoom}..." : "Waiting for an opponent...";
                    break;
                case ErrorMessage error:
                    match.Status = "Server error: " + error.Reason;
                    FinishOnline(failure: match.Status);
                    return;
                case MatchStartedMessage start:
                    BeginOnlineMatch(match, start);
                    return;
            }
        }
        if (match.Connection.Failure is { } failure) { match.Status = failure; FinishOnline(failure); }
        else if (match.Connection.Closed) { match.Status = "The server closed the connection."; FinishOnline(match.Status); }
    }

    static void BeginOnlineMatch(OnlineDuel match, MatchStartedMessage start)
    {
        var byId = onlineCatalog.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        var client = new MatchClient(start, id => byId[id], new AppActionPresentationGate());
        match.Client = client;
        duel = client.Mirror;
        cpuOpponent = match.LocalCpu ? new(client.Side) : null;
        cpuBlocked = false;
        cpuDelay = TimeSpan.Zero;
        fixedViewPlayer = client.Side;
        duelStartError = "";
        StartDuelPresentation(client.Queue);
        QueueDuelOpening();
        QueueOpeningDeal();
        QueueInitialExodiaOpening();
        BeginLiveOpeningBust();
        var opponent = start.Seats.First(s => s.Side != client.Side);
        message = $"Online duel against {opponent.Name}. " + (duel.ActivePlayer == client.Side ? "Your turn." : "Opponent's turn.");
        Console.WriteLine($"online: match {start.MatchId}, side {client.Side}, seed {start.Seed}, against {opponent.Name}");
        if (client.State == MatchClientState.Desynced) FinishOnline(client.DesyncReason);
    }

    /// <summary>One frame of the online duel: the server's messages in, one scheduler passage, the local moves out.</summary>
    static void AdvanceOnlineDuel()
    {
        if (online is not { Client: { } client } match) return;
        var connection = match.Connection;
        if (client.State == MatchClientState.Playing)
        {
            while (connection.TryTake(out var received))
            {
                if (received is AppliedMessage applied && applied.Side != client.Side)
                    message = $"{OpponentName(client)}: {DescribeIntent(applied.Intent)}";
                if (received is MatchEndedMessage) match.EndReceived = true;
                client.Receive(received);
            }
            if (AnswerOnlineDecision(client)) Flush();
            try { client.Pump(maxTicks: 1); }
            catch (InvalidOperationException ex)
            {
                cpuBlocked = true;
                message = "Queued action fault: " + ex.Message;
            }
            if (!client.Queue.IsBusy) QueuedDuelSettled();
            Flush();
        }
        if (client.State == MatchClientState.Desynced) FinishOnline(client.DesyncReason);
        else if (client.State == MatchClientState.Ended) FinishOnline(null);
        else if (match.EndReceived) { }
        else if (connection.Failure is { } failure) FinishOnline(failure);
        else if (connection.Closed) FinishOnline("The server closed the connection.");

        void Flush()
        {
            foreach (var outgoing in client.TakeOutgoing())
            {
                connection.Send(outgoing);
                match.Moves++;
            }
        }
    }

    static bool AnswerOnlineDecision(MatchClient client)
    {
        if (client.Queue.PendingDecision is null) return false;
        AnswerQueuedDecision(client.Queue);
        return true;
    }

    static string OpponentName(MatchClient client) =>
        client.Start.Seats.FirstOrDefault(s => s.Side != client.Side)?.Name ?? "Opponent";

    static string DescribeIntent(DuelIntent intent)
    {
        string kind = intent.GetType().Name;
        return kind.EndsWith("Intent", StringComparison.Ordinal) ? kind[..^"Intent".Length] : kind;
    }

    /// <summary>Report the end once; with --online-exit, quit a few seconds later (after the result shows).</summary>
    static void FinishOnline(string? failure)
    {
        if (online is not { } match || match.Reported) return;
        match.Reported = true;
        var client = match.Client;
        var result = client?.Result;
        string outcome = failure ?? (result is null ? "finished" :
            result.IsDraw ? "draw" : result.Winner == client!.Side ? $"won ({result.Reason})" : $"lost ({result.Reason})");
        if (client is not null && result is not null && !duel.GameOver)
            message = result.Winner == client.Side ? $"Your opponent left the duel: you win ({result.Reason})."
                : $"The duel ended: {result.Reason}.";
        if (failure is not null) message = "Online duel stopped: " + failure;
        match.Status = message;
        Console.WriteLine($"online: {outcome} | side {client?.Side.ToString() ?? "-"} | {client?.LastSeq ?? 0} moves | " +
            $"{match.Moves} sent | hash {(client is null ? "-" : DuelStateHash.Compute(client.Mirror)[..12])}");
        if (match.Options.ExitAtEnd)
            onlineExitCode = failure is null && client?.State == MatchClientState.Ended ? 0 : 1;
    }

    /// <summary>A banner over the duel while the match is stopped (desync, lost connection, opponent left).</summary>
    static void DrawOnlineNotice()
    {
        if (online is not { Client: { } client } match || client.State == MatchClientState.Playing && match.Connection.Failure is null)
            return;
        if (duel.GameOver && client.State == MatchClientState.Ended) return;
        Raylib.DrawRectangle(150, 270, 500, 60, new Color(0, 0, 0, 200));
        Wrap(match.Status, 162, 282, 476, 18);
    }
}
