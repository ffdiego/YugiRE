using System.Net.WebSockets;
using Joey.Core;
using Joey.Online;
using Joey.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

/// <summary>O03: the WebSocket server over loopback — handshake, lobby and two CPU bots playing a whole match.</summary>
internal static class OnlineServerChecks
{
    public static void Run(Action<bool, string> check) => RunAsync(check).GetAwaiter().GetResult();

    private static async Task RunAsync(Action<bool, string> check)
    {
        var deck = OnlineSnapshotChecks.SyntheticDeck();
        var catalog = deck.GroupBy(c => c.Id).Select(g => g.First()).ToArray();
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var app = builder.Build();
        string matchLogs = Path.Combine(Path.GetTempPath(), "yugire-match-logs-" + Guid.NewGuid().ToString("N"));
        var server = new OnlineServer(catalog, matchLogDirectory: matchLogs);
        server.Map(app);
        await app.StartAsync();
        var uri = new Uri(app.Urls.First().Replace("http://", "ws://") + "/ws");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var onlineDeck = new OnlineDeck([.. deck.Select(c => c.Id)], []);

        // Handshake refusals: another catalogue, then a deck the rules do not allow.
        var wrongCatalogue = await OnlineBot.RunAsync(uri, "X", onlineDeck, catalog.Take(3), cancellation: timeout.Token);
        check(wrongCatalogue.ServerError?.Reason.Contains("catalogue", StringComparison.Ordinal) == true && wrongCatalogue.Client is null,
            "O03 the server refuses a client with another card catalogue");
        var shortDeck = await OnlineBot.RunAsync(uri, "X", new([.. deck.Take(10).Select(c => c.Id)], []), catalog, cancellation: timeout.Token);
        check(shortDeck.ServerError?.Reason.Contains("40 to 80", StringComparison.Ordinal) == true,
            "O03 the server refuses a deck outside 40 to 80 cards");
        using (var raw = new ClientWebSocket())
        {
            await raw.ConnectAsync(uri, timeout.Token);
            await OnlineSocket.SendAsync(raw, new JoinMessage("X", onlineDeck), timeout.Token);
            check(await OnlineSocket.ReceiveAsync(raw, timeout.Token) is ErrorMessage { Reason: "The first message must be hello." },
                "O03 the first message must be hello");
        }

        // Two bots in the same room play a whole match.
        var logs = new List<string>();
        var first = OnlineBot.RunAsync(uri, "Joey", onlineDeck, catalog, "room-a", timeout.Token, m => { lock (logs) logs.Add(m); });
        var second = OnlineBot.RunAsync(uri, "Mai\u0007 with a very long name indeed", onlineDeck, catalog, "room-a", timeout.Token);
        var results = await Task.WhenAll(first, second);
        var a = results[0].Client;
        var b = results[1].Client;
        check(results.All(r => r.Failure is null) && a is not null && b is not null,
            $"O03 two bots finish a match over WebSocket ({results[0].Failure ?? results[1].Failure ?? "ok"})");
        check(logs.Any(l => l.Contains("waiting", StringComparison.Ordinal)), "O03 the first player waits in the lobby");
        if (a is null || b is null) return;
        check(a.Side != b.Side && a.Start.Seats.Select(s => s.Name).SequenceEqual(["Joey", "Mai with a very long nam"]),
            "O03 seats keep join order and cleaned names");
        var reference = Duel.FromDecks(deck, deck, a.Start.Seed);
        CpuDuelController[] sides = [new(0), new(1)];
        for (int i = 0; i < 5000 && !reference.GameOver; i++)
            if (!OnlineSnapshotChecks.CpuStep(reference, sides)) break;
        string hash = DuelStateHash.Compute(reference);
        check(DuelStateHash.Compute(a.Mirror) == hash && DuelStateHash.Compute(b.Mirror) == hash &&
            a.Result?.Winner == reference.Winner && b.Result?.Winner == reference.Winner && a.Result?.Reason == MatchEndReason.Duel,
            $"O03 the networked match equals the direct duel of its seed ({results[0].Moves + results[1].Moves} moves)");
        check(server.MatchesStarted == 1, "O03 refused connections start no match");
        var logFile = server.MatchLogPath(a.Start.MatchId);
        var logLines = logFile is not null && File.Exists(logFile) ? File.ReadAllLines(logFile) : [];
        check(logLines.Length > 2 && logLines[0].StartsWith($"Match {a.Start.MatchId}: P0 Joey vs P1 Mai", StringComparison.Ordinal) &&
            logLines[^1].StartsWith("Match over", StringComparison.Ordinal),
            $"O03 the server writes a readable log of each match ({logLines.Length} lines)");

        // A player who drops mid-match loses it (provisional policy until O05).
        using (var leaver = new ClientWebSocket())
        {
            await leaver.ConnectAsync(uri, timeout.Token);
            await OnlineSocket.SendAsync(leaver, OnlineIdentity.Hello(catalog), timeout.Token);
            await OnlineSocket.SendAsync(leaver, new JoinMessage("Leaver", onlineDeck, "room-b"), timeout.Token);
            var stayer = OnlineBot.RunAsync(uri, "Stayer", onlineDeck, catalog, "room-b", timeout.Token);
            while (await OnlineSocket.ReceiveAsync(leaver, timeout.Token) is not MatchStartedMessage) { }
            leaver.Abort();
            var stayed = await stayer;
            check(stayed.Failure is null && stayed.Client?.Result is { Reason: MatchEndReason.Disconnect } result &&
                result.Winner == stayed.Client.Side, "O03 a disconnect ends the match for the opponent, who wins");
        }
        await app.StopAsync();
        try { Directory.Delete(matchLogs, true); } catch (IOException) { }

        // Move time limit: the side that must move and does not loses the match.
        var quick = WebApplication.CreateBuilder();
        quick.Logging.ClearProviders();
        quick.WebHost.UseUrls("http://127.0.0.1:0");
        await using var timed = quick.Build();
        var timedServer = new OnlineServer(catalog, moveTimeout: TimeSpan.FromSeconds(1));
        timedServer.Map(timed);
        check(OnlineServer.DefaultMoveTimeout == TimeSpan.FromMinutes(5) && timedServer.MatchLogDirectory is null,
            "O05 the default move time limit is five minutes; no folder, no match log");
        await timed.StartAsync();
        var timedUri = new Uri(timed.Urls.First().Replace("http://", "ws://") + "/ws");
        using var idle = new ClientWebSocket();
        using var other = new ClientWebSocket();
        foreach (var (socket, name) in new[] { (idle, "Idle"), (other, "Other") })
        {
            await socket.ConnectAsync(timedUri, timeout.Token);
            await OnlineSocket.SendAsync(socket, OnlineIdentity.Hello(catalog), timeout.Token);
            await OnlineSocket.SendAsync(socket, new JoinMessage(name, onlineDeck, "slow"), timeout.Token);
            await Task.Delay(100, timeout.Token); // join order decides the sides
        }
        async Task<MatchEndedMessage?> EndOf(ClientWebSocket socket)
        {
            while (await OnlineSocket.ReceiveAsync(socket, timeout.Token) is { } message)
                if (message is MatchEndedMessage ended) return ended;
            return null;
        }
        var ends = await Task.WhenAll(EndOf(idle), EndOf(other));
        check(ends.All(e => e is { Reason: MatchEndReason.Timeout, Winner: 1 }),
            "O05 the side that does not move within the time limit loses the match");
        await timed.StopAsync();
    }
}
