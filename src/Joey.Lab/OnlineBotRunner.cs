using Joey.Core;
using Joey.Online;

namespace Joey.Lab;

/// <summary>O03: a headless CPU client against a running Joey.Server, with the starter deck of the local DAT.</summary>
internal static class OnlineBotRunner
{
    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        string? dat = null, room = null, name = "Bot";
        string url = "ws://127.0.0.1:5180/ws";
        int matches = 1;
        for (int i = 0; i + 1 < args.Length; i++)
        {
            switch (args[i])
            {
                case "--dat": dat = args[++i]; break;
                case "--url": url = args[++i]; break;
                case "--name": name = args[++i]; break;
                case "--room": room = args[++i]; break;
                case "--matches": matches = int.Parse(args[++i]); break;
            }
        }
        if (dat is null)
        {
            error.WriteLine("Usage: online-bot --dat data.dat [--url ws://127.0.0.1:5180/ws] [--name NAME] [--room ROOM] [--matches N]");
            return 2;
        }
        using var archive = new Archive(dat);
        var catalog = Catalog.Load(archive);
        var playable = CardListResources.ForPacks(catalog, archive.Read(@"bin#\card_pack.bin"));
        var deck = new OnlineDeck([.. StarterDeck.Create(playable).Select(c => c.Id)],
            [.. StarterDeck.CreateFusionDeck(playable).Select(c => c.Id)]);
        int failed = 0;
        for (int match = 1; match <= matches; match++)
        {
            var outcome = OnlineBot.RunAsync(new Uri(url), name, deck, catalog, room, log: output.WriteLine).GetAwaiter().GetResult();
            var client = outcome.Client;
            if (outcome.Failure is not null) failed++;
            output.WriteLine($"{name} match {match}: {outcome.Failure ?? "finished"} | side {client?.Side.ToString() ?? "-"} | " +
                $"{outcome.Moves} own moves | result {client?.Result?.Reason.ToString() ?? "-"}, winner {client?.Result?.Winner?.ToString() ?? "-"} | " +
                $"hash {(client is null ? "-" : DuelStateHash.Compute(client.Mirror)[..12])}");
        }
        return failed == 0 ? 0 : 1;
    }
}
