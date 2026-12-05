using System.Net.WebSockets;
using System.Text;

namespace Joey.Online;

/// <summary>One protocol message per WebSocket text message, for the server and the .NET client.</summary>
public static class OnlineSocket
{
    /// <summary>A message larger than this closes the connection (a whole snapshot is a few KB).</summary>
    public const int MaxMessageBytes = 1 << 20;

    public static Task SendAsync(WebSocket socket, OnlineMessage message, CancellationToken cancellation) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(OnlineProtocol.Serialize(message)), WebSocketMessageType.Text,
            endOfMessage: true, cancellation);

    /// <summary>The next message, or null when the peer closed the connection.</summary>
    public static async Task<OnlineMessage?> ReceiveAsync(WebSocket socket, CancellationToken cancellation)
    {
        var buffer = new byte[16 * 1024];
        using var text = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellation);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            if (result.MessageType != WebSocketMessageType.Text) throw new InvalidDataException("Binary messages are not part of the protocol.");
            text.Write(buffer, 0, result.Count);
            if (text.Length > MaxMessageBytes) throw new InvalidDataException("Message too large.");
            if (result.EndOfMessage) return OnlineProtocol.Deserialize(Encoding.UTF8.GetString(text.GetBuffer(), 0, (int)text.Length));
        }
    }
}
