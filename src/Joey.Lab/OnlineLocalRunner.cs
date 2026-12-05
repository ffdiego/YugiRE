using Joey.Core;
using Joey.Online;

namespace Joey.Lab;

/// <summary>
/// O02 local validation with the real DAT: for each seed, the starter-deck CPU duel played through the online
/// protocol in one process (<see cref="LocalMatch"/>) must equal the direct duel of Joey.App --duel-headless:
/// same executed commands (origin ignored), same final state hash, same winner.
/// </summary>
internal static class OnlineLocalRunner
{
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        string? dat = null, logs = null;
        int first = 1, last = 60;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--dat" && i + 1 < args.Length) dat = args[++i];
            else if (args[i] == "--logs" && i + 1 < args.Length) logs = args[++i];
            else if (args[i] == "--seeds" && i + 1 < args.Length)
            {
                var range = args[++i].Split('-');
                first = int.Parse(range[0]);
                last = int.Parse(range[^1]);
            }
        }
        if (dat is null)
        {
            error.WriteLine("Usage: online-local --dat data.dat [--seeds FIRST-LAST] [--logs DIR]");
            return 2;
        }
        using var archive = new Archive(dat);
        var catalog = Catalog.Load(archive);
        var playable = CardListResources.ForPacks(catalog, archive.Read(@"bin#\card_pack.bin"));
        var deck = StarterDeck.Create(playable);
        var fusion = StarterDeck.CreateFusionDeck(playable);
        var byId = catalog.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        int failed = 0;
        for (int seed = first; seed <= last; seed++)
        {
            using var logFile = logs is null ? null : new StreamWriter(Path.Combine(Directory.CreateDirectory(logs).FullName, $"local-{seed}.log"));
            var outcome = LocalMatch.RunCpu(new("A", deck, fusion), new("B", deck, fusion), seed, id => byId[id],
                log: logFile is null ? null : logFile.WriteLine);
            var reference = Direct(deck, fusion, seed);
            var server = outcome.Session;
            string hash = DuelStateHash.Compute(server.Duel);
            var online = MatchSession.ExecutedSince(server.Queue, 0);
            var direct = MatchSession.ExecutedSince(reference.Actions, 0);
            string? problem = outcome.Failure ??
                (!online.SequenceEqual(direct) ? $"executed commands differ ({online.Count} online, {direct.Count} direct)" :
                hash != DuelStateHash.Compute(reference) ? "final state hash differs" :
                server.Duel.Winner != reference.Winner ? "winner differs" :
                outcome.Clients.Any(c => DuelStateHash.Compute(c.Mirror) != hash) ? "a client mirror differs" : null);
            if (problem is not null) failed++;
            output.WriteLine($"seed {seed}: {(problem ?? "same")} | {outcome.Moves} moves, {outcome.Messages} messages, " +
                $"{online.Count} commands | winner {server.Duel.Winner?.ToString() ?? "-"} | {hash[..12]}");
        }
        output.WriteLine($"online-local: {last - first + 1 - failed}/{last - first + 1} matches equal the direct duel");
        return failed == 0 ? 0 : 1;
    }

    // The loop of Joey.App --duel-headless.
    private static Duel Direct(IReadOnlyList<Card> deck, IReadOnlyList<Card> fusion, int seed)
    {
        var match = Duel.FromDecks(deck, deck, seed, fusion, fusion);
        var queue = match.Actions;
        CpuDuelController[] sides = [new(0), new(1)];
        for (int i = 0; i < 5000 && !match.GameOver; i++)
        {
            int owner = CpuDuelController.PendingOwner(match) ?? match.ActivePlayer;
            if (sides[owner].Step(match).Status != CpuStepStatus.Acted) break;
            for (int tick = 0; queue.IsBusy && tick < 1000; tick++)
            {
                if (queue.PendingDecision is { } decision)
                {
                    var (answer, choice) = CpuDuelController.DecideActivation(match, decision);
                    queue.SubmitDecision(decision.Id, answer, choice);
                }
                queue.Tick();
            }
        }
        return match;
    }
}
