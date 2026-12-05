using Joey.Core;

namespace Joey.Online;

/// <summary>
/// A whole online match in one process, without sockets (O02): a <see cref="MatchSession"/>, a
/// <see cref="MatchClient"/> per side and a CPU on each mirror. Every message goes through JSON and back.
/// Used to check that playing through the protocol gives the same duel as playing directly.
/// </summary>
public static class LocalMatch
{
    public sealed record Outcome(MatchSession Session, IReadOnlyList<MatchClient> Clients, int Moves, int Messages,
        string? Failure);

    public static Outcome RunCpu(MatchPlayer first, MatchPlayer second, int seed, Func<ushort, Card> resolve,
        int maxRounds = 50_000, Action<string>? log = null)
    {
        var session = new MatchSession($"local-{seed}", first, second, seed, log);
        var starts = new MatchStartedMessage?[2];
        var early = new List<Outbound>();
        int messages = 0;
        foreach (var outbound in session.Start())
        {
            messages++;
            if (outbound.Message is MatchStartedMessage start && outbound.To is int side)
                starts[side] = OnlineProtocol.RoundTrip(start);
            else early.Add(outbound);
        }
        MatchClient[] clients = [new(starts[0]!, resolve), new(starts[1]!, resolve)];
        CpuParticipant[] cpus = [new(clients[0]), new(clients[1])];

        void Deliver(IEnumerable<Outbound> outbound)
        {
            foreach (var o in outbound)
            foreach (var client in clients)
                if (o.To is null || o.To == client.Side)
                {
                    messages++;
                    client.Receive(OnlineProtocol.Deserialize(OnlineProtocol.Serialize(o.Message)));
                }
        }

        Outcome Done(int moves, string? failure) => new(session, clients, moves, messages, failure);

        Deliver(early);
        int moves = 0;
        for (int round = 0; round < maxRounds; round++)
        {
            foreach (var client in clients) client.Pump();
            if (clients.FirstOrDefault(c => c.State == MatchClientState.Desynced) is { } broken)
                return Done(moves, $"Side {broken.Side} desynced: {broken.DesyncReason}");
            if (session.Ended)
                return clients.All(c => c.State == MatchClientState.Ended)
                    ? Done(moves, null) : Done(moves, "The match ended but a client did not see it.");

            var actor = cpus.FirstOrDefault(cpu => cpu.Client.CanAct);
            if (actor is null)
                return Done(moves, "Nobody can act and the match has not ended.");
            if (!actor.TryAct(out string message))
                return Done(moves, $"Side {actor.Client.Side} CPU found no move: {message}");
            foreach (var outgoing in actor.Client.TakeOutgoing())
            {
                messages++;
                var received = OnlineProtocol.Deserialize(OnlineProtocol.Serialize(outgoing));
                Deliver(session.Receive(actor.Client.Side, received));
            }
            moves++;
        }
        return Done(moves, "Round limit reached.");
    }
}
