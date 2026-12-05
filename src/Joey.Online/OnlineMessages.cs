using System.Text.Json;
using System.Text.Json.Serialization;
using Joey.Core;

namespace Joey.Online;

/// <summary>
/// Online protocol (O02): JSON messages with a <c>type</c> discriminator, the same for the .NET client and a future
/// web client. The transport (WebSocket, O03) carries one message per frame. See docs/architecture/online-mode.md.
/// </summary>
public static class OnlineProtocol
{
    /// <summary>Bump on any incompatible change of the messages or intents.</summary>
    public const int Version = 1;

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    public static string Serialize(OnlineMessage message) => JsonSerializer.Serialize(message, Json);

    public static OnlineMessage Deserialize(string json) =>
        JsonSerializer.Deserialize<OnlineMessage>(json, Json) ?? throw new InvalidDataException("Empty message");

    /// <summary>Send through JSON and back, as the network would.</summary>
    public static T RoundTrip<T>(T message) where T : OnlineMessage =>
        (T)Deserialize(Serialize(message));

    /// <summary>Canonical text of an intent, to compare an echo with what was sent.</summary>
    public static string Canonical(DuelIntent intent) => JsonSerializer.Serialize(intent, Json);
}

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(JoinMessage), "join")]
[JsonDerivedType(typeof(SubmitIntentMessage), "intent")]
[JsonDerivedType(typeof(WaitingMessage), "waiting")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
[JsonDerivedType(typeof(MatchStartedMessage), "matchStarted")]
[JsonDerivedType(typeof(AppliedMessage), "applied")]
[JsonDerivedType(typeof(SettledMessage), "settled")]
[JsonDerivedType(typeof(RejectedMessage), "rejected")]
[JsonDerivedType(typeof(MatchEndedMessage), "matchEnded")]
public abstract record OnlineMessage;

// Client → server.

/// <summary>First message of a connection. The server refuses another protocol, build or card catalogue:
/// the duel is replayed on both ends, so both need the same rules code and the same local DAT.</summary>
public sealed record HelloMessage(int Protocol, string Build, string CatalogHash) : OnlineMessage;

/// <summary>Enter a match with a name and a deck (resource IDs). Players with the same <paramref name="Room"/>
/// are paired; without a room, the first two waiting players are.</summary>
public sealed record JoinMessage(string Name, OnlineDeck Deck, string? Room = null) : OnlineMessage;

/// <summary>A move. <paramref name="ClientSeq"/> numbers the client's own submissions; a rejection echoes it.</summary>
public sealed record SubmitIntentMessage(long ClientSeq, DuelIntent Intent) : OnlineMessage;

// Server → client.

/// <summary>The join was accepted; waiting for an opponent.</summary>
public sealed record WaitingMessage(string? Room) : OnlineMessage;

/// <summary>Fatal: the server closes the connection after it.</summary>
public sealed record ErrorMessage(string Reason) : OnlineMessage;

/// <summary>A main deck and Fusion Deck as resource IDs, in the order the server gave them to <see cref="Duel.FromDecks"/>.</summary>
public sealed record OnlineDeck(IReadOnlyList<ushort> Main, IReadOnlyList<ushort> Fusion);

public sealed record OnlineSeat(int Side, string Name, OnlineDeck Deck);

/// <summary>Everything a client needs to build the same duel: both seats, the seed and the starting snapshot.</summary>
public sealed record MatchStartedMessage(string MatchId, int YourSide, IReadOnlyList<OnlineSeat> Seats, int Seed,
    DuelSnapshot Snapshot, string StateHash) : OnlineMessage;

/// <summary>The server admitted <paramref name="Intent"/> from <paramref name="Side"/>; <paramref name="Seq"/> numbers the match.</summary>
public sealed record AppliedMessage(long Seq, int Side, DuelIntent Intent) : OnlineMessage;

/// <summary>A command the server's queue executed, for comparison with the client's own queue.</summary>
public sealed record ExecutedCommand(long Sequence, string Command, int Side, CommandOutcome Outcome);

/// <summary>The server's queue settled after <paramref name="Seq"/>: idle, or waiting for a decision.</summary>
public sealed record SettledMessage(long Seq, string StateHash, int? ExpectedActor, IReadOnlyList<ExecutedCommand> Executed)
    : OnlineMessage;

/// <summary>Only to the sender: the move was out of turn or refused by the rules. The duel did not change.</summary>
public sealed record RejectedMessage(long ClientSeq, string Reason) : OnlineMessage;

/// <summary>Timeout: the side that had to move did not move within the server's move time limit.</summary>
public enum MatchEndReason { Duel, Forfeit, Disconnect, Timeout }

public sealed record MatchEndedMessage(int? Winner, bool IsDraw, MatchEndReason Reason) : OnlineMessage;
