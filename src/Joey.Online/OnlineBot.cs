using System.Net.WebSockets;
using Joey.Core;

namespace Joey.Online;

/// <summary>
/// A headless CPU client over WebSocket (O03): hello, join, then the CPU plays its side on a
/// <see cref="MatchClient"/> mirror until the match ends. Used by tests and by <c>Joey.Lab online-bot</c>.
/// </summary>
public static class OnlineBot
{
    public sealed record Outcome(MatchClient? Client, int Moves, string? Failure, ErrorMessage? ServerError);

    /// <param name="persona">The character this CPU seat reacts as (O06); the AI is the same for every persona.</param>
    /// <param name="moveDelay">A pause before each own move, so that people can follow the match.</param>
    public static async Task<Outcome> RunAsync(Uri server, string name, OnlineDeck deck, IEnumerable<Card> catalog,
        string? room = null, CancellationToken cancellation = default, Action<string>? log = null,
        string? persona = "joey", TimeSpan? moveDelay = null)
    {
        var cards = catalog.ToArray();
        var byId = cards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(server, cancellation);
        await OnlineSocket.SendAsync(socket, OnlineIdentity.Hello(cards), cancellation);
        await OnlineSocket.SendAsync(socket, new JoinMessage(name, deck, room, persona), cancellation);

        MatchClient? client = null;
        CpuParticipant? cpu = null;
        int moves = 0;
        async Task<Outcome> Finish(string? failure, ErrorMessage? error = null)
        {
            if (socket.State == WebSocketState.Open)
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); }
                catch (WebSocketException) { }
            return new(client, moves, failure, error);
        }

        while (true)
        {
            OnlineMessage? message;
            try { message = await OnlineSocket.ReceiveAsync(socket, cancellation); }
            catch (WebSocketException ex) { return await Finish("Connection lost: " + ex.Message); }
            switch (message)
            {
                case null:
                    return await Finish(client?.State == MatchClientState.Ended ? null : "The server closed the connection.");
                case ErrorMessage error:
                    return await Finish("Server error: " + error.Reason, error);
                case WaitingMessage:
                    log?.Invoke($"{name}: waiting for an opponent");
                    continue;
                case MatchStartedMessage start:
                    client = new MatchClient(start, id => byId[id]);
                    cpu = new CpuParticipant(client);
                    log?.Invoke($"{name}: match {start.MatchId}, side {start.YourSide}, seed {start.Seed}");
                    break;
                default:
                    if (client is null) return await Finish($"Unexpected {message.GetType().Name} before the match.");
                    client.Receive(message);
                    break;
            }

            client!.Pump();
            if (client.State == MatchClientState.Desynced) return await Finish("Desynced: " + client.DesyncReason);
            if (client.State == MatchClientState.Ended) return await Finish(null);
            if (client.CanAct)
            {
                if (moveDelay is { } delay) await Task.Delay(delay, cancellation);
                if (!cpu!.TryAct(out string reason)) return await Finish("The CPU found no move: " + reason);
                foreach (var outgoing in client.TakeOutgoing())
                    await OnlineSocket.SendAsync(socket, outgoing, cancellation);
                moves++;
            }
        }
    }

    /// <summary>
    /// A headless spectator (O08): hello, watch, then follow the match on a spectator <see cref="MatchClient"/>
    /// from its start (the server replays everything so far) to its end, checking every settled hash.
    /// </summary>
    public static async Task<Outcome> WatchAsync(Uri server, IEnumerable<Card> catalog, string? matchId = null,
        string? room = null, CancellationToken cancellation = default, Action<string>? log = null)
    {
        var cards = catalog.ToArray();
        var byId = cards.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(server, cancellation);
        await OnlineSocket.SendAsync(socket, OnlineIdentity.Hello(cards), cancellation);
        await OnlineSocket.SendAsync(socket, new WatchMessage(matchId, room), cancellation);
        MatchClient? client = null;
        async Task<Outcome> Finish(string? failure, ErrorMessage? error = null)
        {
            if (socket.State == WebSocketState.Open)
                try { await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None); }
                catch (WebSocketException) { }
            return new(client, 0, failure, error);
        }
        while (true)
        {
            OnlineMessage? message;
            try { message = await OnlineSocket.ReceiveAsync(socket, cancellation); }
            catch (WebSocketException ex) { return await Finish("Connection lost: " + ex.Message); }
            switch (message)
            {
                case null:
                    return await Finish(client?.State == MatchClientState.Ended ? null : "The server closed the connection.");
                case ErrorMessage error:
                    return await Finish("Server error: " + error.Reason, error);
                case MatchStartedMessage start:
                    client = new MatchClient(start, id => byId[id]);
                    log?.Invoke($"watching {start.MatchId}: {string.Join(" vs ", start.Seats.Select(s => s.Name))}");
                    break;
                default:
                    if (client is null) return await Finish($"Unexpected {message.GetType().Name} before the match.");
                    client.Receive(message);
                    break;
            }
            client!.Pump();
            if (client.State == MatchClientState.Desynced) return await Finish("Desynced: " + client.DesyncReason);
            if (client.State == MatchClientState.Ended) return await Finish(null);
        }
    }
}
