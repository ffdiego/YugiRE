using System.Text.Json;

namespace Joey.Lab;

public static class Program
{
    public static int Main(string[] args) => Run(args, Console.Out, Console.Error);

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length == 0 || args is ["--help"])
        {
            output.WriteLine("Joey.Lab — offline JSONL analysis (.NET 10)");
            output.WriteLine("Usage: dotnet run --project src/Joey.Lab -- summarize capture.jsonl [--json] [--expected-sha256 HASH]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- effect-pilot recipe.json");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- duel-console (--fixture | --dat data.dat) [script.txt] [--trace-output=path] [--checkpoint-output=path]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- ydr-replay replay.ydr --dat data.dat [--json report.json] [--max-records N]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- action-trace-pilot | action-trace-battle-pilot [--archived-window]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- pool-candidates --dat data.dat --output scratch/candidates.json --count 100");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- duel-sim --fixture --duels 2 --seed 42 --output scratch/sandbox.jsonl");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- duel-sim --dat data.dat --manifest pool.json --duels 2 --seed 42 --output scratch/sandbox.jsonl");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- compare LEFT RIGHT [--strict-raw] [--strict-unverified]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- combat-contexts capture.jsonl [--expected-sha256 HASH]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- online-local --dat data.dat [--seeds 1-60] [--logs DIR]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- online-bot --dat data.dat [--url ws://127.0.0.1:5180/ws] [--name NAME] [--room ROOM] [--matches N] [--persona joey|kaiba|yugi|none] [--delay MS]");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- online-watch --dat data.dat [--url ...] (--room ROOM | --match ID)");
            output.WriteLine("       dotnet run --project src/Joey.Lab -- experiment --exe PATH --duels N [--workers N] [--python PATH] [--trace-ai]");
            output.WriteLine("Reads ring-buffer and live_duels JSONL. Analysis does not evaluate missing game context; experiment delegates execution to yugilab.");
            return 0;
        }
        if (args[0] == "online-bot") return OnlineBotRunner.Run(args[1..], output, error);
        if (args[0] == "online-watch") return OnlineBotRunner.Watch(args[1..], output, error);
        if (args[0] == "online-local") return OnlineLocalRunner.Run(args[1..], output, error);
        if (args[0] == "action-trace-battle-pilot") return ActionTraceExport.RunBattlePilot(args[1..], output, error);
        if (args[0] == "action-trace-pilot") return ActionTraceExport.RunPilot(args[1..], output, error);
        if (args[0] == "duel-console")
            return DuelConsoleRunner.Run(args[1..], Console.In, output, error);
        if (args[0] == "ydr-replay")
            return YdrReplayRunner.Run(args[1..], output, error);
        if (args[0] == "pool-candidates")
            return SandboxPoolCandidates.Run(args[1..], output, error);
        if (args[0] == "duel-sim")
            return SandboxDuelRunner.Run(args[1..], output, error);
        if (args[0] == "effect-pilot")
        {
            if (args.Length != 2) { error.WriteLine("Expected effect-pilot recipe.json"); return 2; }
            try
            {
                var report = EffectPilotComparison.Compare(args[1]);
                output.WriteLine(EffectPilotComparison.Serialize(report));
                return report.Cases.Any(c => c.Status == "Mismatch") ? 1 : report.Cases.Any(c => c.Status == "Inconclusive") ? 3 : 0;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException or ArgumentException or FormatException or OverflowException)
            { error.WriteLine("Invalid effect pilot: " + ex.Message); return 2; }
        }
        if (args[0] == "experiment")
        {
            using var cancellation = new CancellationTokenSource();
            ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancellation.Cancel(); };
            Console.CancelKeyPress += handler;
            try { return Experiment.Run(args[1..], output, error, cancellation.Token); }
            finally { Console.CancelKeyPress -= handler; }
        }
        if (args[0] == "compare") return RunCompare(args, output, error);
        if (args[0] == "combat-contexts") return RunCombatContexts(args, output, error);
        if (args.Length < 2 || args[0] != "summarize") { error.WriteLine("Expected summarize capture.jsonl; use --help"); return 2; }
        bool json = false; string? hash = null;
        for (int i = 2; i < args.Length; i++)
        {
            if (args[i] == "--json" && !json) json = true;
            else if (args[i] == "--expected-sha256" && hash is null && i + 1 < args.Length) hash = args[++i];
            else { error.WriteLine($"Unknown/repeated/incomplete option: {args[i]}"); return 2; }
        }
        if (hash is not null && (hash.Length != 64 || hash.Any(c => !Uri.IsHexDigit(c))))
        { error.WriteLine("Expected a 64-digit SHA256"); return 2; }
        try
        {
            var report = CaptureAnalyzer.Analyze(CaptureReader.Read(args[1], hash));
            if (json) output.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            else
            {
                output.WriteLine($"Capture: {report.Source}\nSHA256: {report.Sha256}");
                output.WriteLine($"Events: {report.EventCount}; kinds: {string.Join(", ", report.CountsByKind.Select(k => $"{k.Key}={k.Value}"))}");
                output.WriteLine($"AI: {report.Selectors.Count(s => s.Function == "select_normal" && s.Paired)} normal selectors ({report.Selectors.Count(s => s.Function == "select_normal" && s.SelectedHandIndex < 0)} negative), {report.Selectors.Count(s => s.Function == "select_priority" && s.Paired)} priority selectors");
                output.WriteLine($"Stats: {report.ComputedStatsCount}; combat outputs: {report.CombatAssessments.Count}; paired stats: {report.PairedCombatStats}");
                output.WriteLine($"Terminal commands: {report.TerminalCommandCount} (not known winners); live completion: {report.LiveCaptureComplete?.ToString() ?? "unknown"}");
                foreach (var c in report.CombatAssessments)
                    output.WriteLine($"  seq={c.Sequence} call={c.CallId} side={c.Side} slots={c.AttackerSlotArgument}/{c.TargetSlotArgument} output={c.OutputHex} score={c.Output.Score} own={c.AttackerStats?.CardIndex.ToString() ?? "?"} rival={c.DefenderStats?.CardIndex.ToString() ?? "?"} {c.Pairing}");
                foreach (var issue in report.Issues) output.WriteLine($"{issue.Severity}: line={issue.Line?.ToString() ?? "-"} {issue.Message}");
                output.WriteLine(report.Scope);
            }
            return report.HasIntegrityErrors ? 2 : 0;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException or OverflowException or ArgumentException)
        { error.WriteLine("Invalid/unsupported capture: " + ex.Message); return 2; }
    }

    private static int RunCombatContexts(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length != 2 && !(args.Length == 4 && args[2] == "--expected-sha256" && args[3].Length == 64 && args[3].All(Uri.IsHexDigit)))
        { error.WriteLine("Expected combat-contexts capture.jsonl [--expected-sha256 HASH]"); return 2; }
        try
        {
            var report = CombatContextReader.Read(CaptureReader.Read(args[1], args.Length == 4 ? args[3] : null));
            output.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
            return report.Issues.Count == 0 ? 0 : 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or InvalidOperationException or OverflowException or FormatException)
        { error.WriteLine("Invalid/unsupported capture: " + ex.Message); return 2; }
    }

    private static int RunCompare(string[] args, TextWriter output, TextWriter error)
    {
        if (args.Length < 3 || args.Skip(3).Any(x => x != "--strict-raw" && x != "--strict-unverified"))
        { error.WriteLine("Expected compare LEFT RIGHT [--strict-raw] [--strict-unverified]"); return 2; }
        try
        {
            var report = RunComparison.Compare(args[1], args[2]);
            output.WriteLine(JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            return !report.ObservedMatch || (args.Contains("--strict-raw") && !report.RawCommandArgsMatch) ||
                (args.Contains("--strict-unverified") && report.UnverifiedRawDifferences > 0) ? 1 : 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or InvalidOperationException or OverflowException or FormatException)
        { error.WriteLine("Invalid/unsupported capture: " + ex.Message); return 2; }
    }
}
