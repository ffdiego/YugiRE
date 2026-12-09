using Raylib_cs;
using System.Text.Json;
using Joey.Core;
using Joey.Lab;

// Presentation timing of an original replay (.ydr) through the App's real action gate and real frame loop.
// Joey.Lab's YdrReplayRunner feeds the decisions on a worker thread; the window's main loop renders one frame
// (update + draw, fixed 1/60 s) each time the worker needs the queue to advance, strictly ping-pong, so the two
// threads never run at once. The headless pump (update half only) stalled on draw-driven state (flights, poses).
// Output: per mapped command, the frame at which its presentation started and completed; 60 FPS frames, the
// profile (Classic by default) converts them to 30 Hz updates. The original's side is RE/scripts/native_replay_timing.py.

/// <summary>Hands control back and forth between the replay worker and the render loop.</summary>
sealed class ReplayDriver
{
    private readonly SemaphoreSlim toMain = new(0), toWorker = new(0);
    private Action? mainJob;
    private volatile bool finished;
    public int ExitCode { get; set; }

    public void Start(Action body) => new Thread(() =>
    {
        try { body(); }
        finally { finished = true; toMain.Release(); }
    }) { IsBackground = true }.Start();

    /// <summary>Worker: run <paramref name="job"/> on the render thread (GL and App state live there).</summary>
    public void OnMain(Action job) { mainJob = job; toMain.Release(); toWorker.Wait(); }

    /// <summary>Worker: block until the render thread has drawn one frame.</summary>
    public void WaitFrame() { toMain.Release(); toWorker.Wait(); }

    /// <summary>Render thread, top of every loop: false once the worker has finished.</summary>
    public bool BeginFrame()
    {
        while (true)
        {
            toMain.Wait();
            if (mainJob is { } job) { mainJob = null; job(); toWorker.Release(); continue; }
            return !finished;
        }
    }

    /// <summary>Render thread, after the frame was presented.</summary>
    public void EndFrame() => toWorker.Release();
}

static partial class Game
{
    static TimeSpan? replayFrameElapsed;

    // Debug only, off unless YUGIRE_TIMING_SHOT="Kind:u1,u2" (e.g. "ShuffleDeck:4,20"): save the canvas when the current
    // card effect of that kind reaches those updates, to compare a replay frame with the original by eye.
    static readonly string? timingShot = Environment.GetEnvironmentVariable("YUGIRE_TIMING_SHOT");
    static readonly HashSet<string> timingShotsTaken = [];

    static void CaptureReplayTimingShot(RenderTexture2D canvas)
    {
        // "TurnNotice:u1,u2": the turn flip / next player notice at those updates (first two turn changes).
        if (timingShot?.Split(':') is ["TurnNotice", var flips])
        {
            if (TurnFlipping && flips.Split(',').Contains(turnFlipElapsed.ToString()) &&
                timingShotsTaken.Add($"turn{displayedTurn}:{turnFlipElapsed}") && timingShotsTaken.Count <= 12)
                Console.Error.WriteLine("[timing] shot " + SaveVisualReviewImage(canvas, $"timing-turn{displayedTurn}-{turnFlipElapsed}"));
            return;
        }
        if (timingShot?.Split(':') is not [var kind, var list] || cardEffects.Current is not { } effect ||
            effect.Kind.GetType().Name != kind || !list.Split(',').Contains(cardEffects.ElapsedUpdates.ToString()) ||
            !timingShotsTaken.Add($"{effect.GetHashCode()}:{cardEffects.ElapsedUpdates}") || timingShotsTaken.Count > 12) return;
        Console.Error.WriteLine("[timing] shot " + SaveVisualReviewImage(canvas, $"timing-{kind}-{cardEffects.ElapsedUpdates}"));
    }

    static ReplayDriver StartReplayTiming(string[] args, string replayPath, string outPath)
    {
        var driver = new ReplayDriver();
        var style = SelectPresentationStyle(args);
        var elapsed = TimeSpan.FromTicks(166_667); // 1/60 s
        replayFrameElapsed = elapsed;
        long frame = 0;
        int traceSeen = 0;
        var started = new Dictionary<long, long>();
        var completed = new Dictionary<long, long>();
        var names = new Dictionary<long, string>();
        var mapped = new List<(long Sequence, ushort[] Words)>();

        void Stamp(DuelConsoleSession session)
        {
            var trace = session.Queue.Trace;
            for (; traceSeen < trace.Count; traceSeen++)
            {
                var item = trace[traceSeen];
                names.TryAdd(item.Entry.Sequence, item.Entry.Command.GetType().Name);
                if (item.Stage == ActionTraceStage.Started) started.TryAdd(item.Entry.Sequence, frame);
                else if (item.Stage == ActionTraceStage.Completed) completed.TryAdd(item.Entry.Sequence, frame);
            }
        }

        var host = new YdrReplayRunner.Host
        {
            CreateSession = (replayDuel, catalog) =>
            {
                DuelConsoleSession? created = null;
                driver.OnMain(() =>
                {
                    presentation.SetStyle(style);
                    duel = replayDuel;
                    cpuOpponent = new(1); // as the console lab: fixed near/far view, never stepped while a lab session exists
                    cpuBlocked = false;
                    fixedViewPlayer = 1; // native Replay Mode: near side 1, Joey (far) side 0
                    ResetDuelPresentation();
                    created = new DuelConsoleSession(replayDuel, new AppActionPresentationGate(), catalog);
                    labSession = created;
                    queuedDuel = created.Queue; // phases start from the reset, as a live duel: turn 1 shows its Draw banner
                });
                return created!;
            },
            Step = session =>
            {
                driver.WaitFrame(); // the render thread draws one frame: update half, then draw half
                frame++;
                Stamp(session);
                if (frame % 3000 == 0 && session.Queue.IsBusy)
                    Console.Error.WriteLine($"[timing] frame {frame}: busy, active {session.Queue.Active?.Command}, motion {MotionBusy}, phase {PhaseBusy}, " +
                        $"card effects {CardEffectsBusy}, decision {session.Queue.PendingDecision?.Kind}, choice {session.HasPendingChoice}, " +
                        $"pending {session.Queue.PendingCount}, last {session.Queue.Trace[^1].Stage} {session.Queue.Trace[^1].Entry.Command}");
                if (cpuBlocked) return ActionTickResult.Blocked;
                return session.Queue.PendingDecision is not null ? ActionTickResult.WaitingForDecision
                    : session.Queue.IsBusy || MotionBusy || PhaseBusy || CardEffectsBusy ? ActionTickResult.Continued : ActionTickResult.Idle;
            },
            OnMappedRow = (sequence, words) => mapped.Add((sequence, words)),
            VisualsBusy = () => MotionBusy || PhaseBusy && !replayTurnDrawDue || CardEffectsBusy,
        };

        driver.Start(() =>
        {
            YdrReplayReport report;
            try { report = YdrReplayRunner.Run(YdrFile.Read(replayPath), cards, int.MaxValue, host); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or InvalidOperationException)
            { Console.Error.WriteLine("Replay timing failed: " + ex.Message); driver.ExitCode = 1; return; }
            if (labSession is not null) Stamp(labSession);
            var commands = mapped.Select(row => new
            {
                sequence = row.Sequence,
                words = row.Words,
                startFrame = started.GetValueOrDefault(row.Sequence, -1),
                completedFrame = completed.GetValueOrDefault(row.Sequence, -1),
            }).ToArray();
            var output = new
            {
                schema = "yugire-ydr-timing-v1",
                replaySha256 = report.ReplaySha256,
                status = report.Status.ToString(),
                stopReason = report.StopReason,
                records = report.RecordCount,
                reachedRecord = report.NextRecord,
                profile = style.Name,
                updatesPerSecond = style.UpdatesPerSecond,
                framesPerSecond = 60,
                totalFrames = frame,
                commands,
                // Every command the App ran, mapped or not, so that a gap can be attributed to what filled it.
                allCommands = names.OrderBy(n => n.Key).Select(n => new
                {
                    sequence = n.Key,
                    command = n.Value,
                    startFrame = started.GetValueOrDefault(n.Key, -1),
                    completedFrame = completed.GetValueOrDefault(n.Key, -1),
                }).ToArray(),
            };
            File.WriteAllText(outPath, JsonSerializer.Serialize(output, new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"{report.Status}: {commands.Length} mapped commands timed over {frame} frames ({style.Name}, {style.UpdatesPerSecond:0} updates/s); {outPath}");
            driver.ExitCode = report.Status == YdrReplayStatus.Match ? 0 : 3;
        });
        return driver;
    }
}
