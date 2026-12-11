using System.Collections.Concurrent;
using System.Net.WebSockets;
using Joey.Core;

namespace Joey.Online;

/// <summary>
/// A client connection for a frame-driven host such as the App (O04). A background task receives messages into a
/// thread-safe inbox; the host drains it on its own thread with <see cref="TryTake"/>, so that <see cref="MatchClient"/>
/// is only touched by one thread. Sends are serialized, as <see cref="ClientWebSocket"/> allows one send at a time.
/// </summary>
public sealed class OnlineConnection : IDisposable
{
    private readonly ClientWebSocket socket = new();
    private readonly ConcurrentQueue<OnlineMessage> inbox = new();
    private readonly CancellationTokenSource stop = new();
    private Task sending = Task.CompletedTask;
    private readonly object sendLock = new();
    private volatile string? failure;
    private volatile bool closed;

    private readonly TextWriter? trace;

    private OnlineConnection(TextWriter? trace) => this.trace = trace;

    private void Trace(string direction, OnlineMessage message)
    {
        if (trace is null) return;
        lock (trace)
        {
            trace.WriteLine(direction + " " + OnlineProtocol.Serialize(message));
            trace.Flush();
        }
    }

    /// <summary>The reason the connection failed, or null while it works.</summary>
    public string? Failure => failure;

    /// <summary>The server closed the connection (normally after <see cref="MatchEndedMessage"/>).</summary>
    public bool Closed => closed;

    /// <summary>Connect, say hello and send the first request (a join or a watch); messages then arrive in the inbox.</summary>
    /// <param name="trace">Receives one line per message: "&gt; " and the JSON for a sent one, "&lt; " for a received one.</param>
    public static async Task<OnlineConnection> OpenAsync(Uri server, IEnumerable<Card> catalog, OnlineMessage request,
        TextWriter? trace = null, CancellationToken cancellation = default)
    {
        var connection = new OnlineConnection(trace);
        try
        {
            await connection.socket.ConnectAsync(server, cancellation);
            await OnlineSocket.SendAsync(connection.socket, OnlineIdentity.Hello(catalog), cancellation);
            connection.Trace(">", request);
            await OnlineSocket.SendAsync(connection.socket, request, cancellation);
        }
        catch
        {
            connection.Dispose();
            throw;
        }
        _ = Task.Run(connection.ReceiveLoop);
        return connection;
    }

    private async Task ReceiveLoop()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var message = await OnlineSocket.ReceiveAsync(socket, stop.Token);
                if (message is null) { closed = true; return; }
                Trace("<", message);
                inbox.Enqueue(message);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) when (ex is WebSocketException or InvalidDataException or System.Text.Json.JsonException)
        {
            failure ??= "Connection lost: " + ex.Message;
        }
    }

    public bool TryTake(out OnlineMessage message) => inbox.TryDequeue(out message!);

    public void Send(OnlineMessage message)
    {
        Trace(">", message);
        lock (sendLock)
            sending = sending.ContinueWith(async _ =>
            {
                try { await OnlineSocket.SendAsync(socket, message, stop.Token); }
                catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
                {
                    failure ??= "Connection lost: " + ex.Message;
                }
            }, TaskScheduler.Default).Unwrap();
    }

    public void Dispose()
    {
        if (socket.State == WebSocketState.Open)
            try
            {
                lock (sendLock) sending.Wait(TimeSpan.FromSeconds(2));
                socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).Wait(TimeSpan.FromSeconds(2));
            }
            catch (Exception ex) when (ex is AggregateException or WebSocketException or ObjectDisposedException) { }
        stop.Cancel();
        socket.Dispose();
        stop.Dispose();
        trace?.Dispose();
    }
}
