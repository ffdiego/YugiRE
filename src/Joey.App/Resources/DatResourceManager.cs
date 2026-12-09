using Raylib_cs;

/// <summary>
/// Owns every GPU texture that <see cref="DatGraphics"/> creates, decides how long it lives, and runs the
/// preload queue (textures and sounds) that is spread over frames so a duel never reads the DAT mid-play.
/// Three groups with distinct lifetimes:
/// <list type="bullet">
/// <item><b>Fixed</b>: duel UI and effect sprites, loaded once and kept until the app closes.</item>
/// <item><b>Duel</b>: card artwork of the current duel, loaded before it starts and released after.
/// Card artwork requested while a duel is active but not in the preloaded set (a token, a card an
/// effect brings in) joins the set instead of the evictable cache.</item>
/// <item><b>Transient</b>: everything else (menus, review screens), FIFO-evicted above a limit.</item>
/// </list>
/// Only the transient group is ever evicted, so a duel never reloads a resource from the DAT.
/// </summary>
sealed class DatResourceManager : IDisposable
{
    public enum Group { Transient, Fixed, Duel }

    const int TransientLimit = 64;

    readonly Dictionary<string, Texture2D> transient = new(StringComparer.OrdinalIgnoreCase);
    readonly Queue<string> transientOrder = new();
    readonly Dictionary<string, Texture2D> fixedSet = new(StringComparer.OrdinalIgnoreCase);
    Dictionary<string, Texture2D> duelSet = new(StringComparer.OrdinalIgnoreCase);
    // Released at the next frame boundary: the previous Raylib batch may still draw them.
    readonly List<Dictionary<string, Texture2D>> retired = [];
    readonly HashSet<string> reportedLateLoads = new(StringComparer.OrdinalIgnoreCase);

    Group? loading;

    readonly record struct Job(Group Group, Action Load);
    Queue<Job> jobs = new();
    readonly System.Diagnostics.Stopwatch batchWatch = new();
    int batchJobs;
    double batchMaxMs;
    string batchLabel = "";

    /// <summary>Preload jobs still waiting.</summary>
    public int Pending => jobs.Count;

    /// <summary>Queues a load. It runs on the thread that calls <see cref="Pump"/> (the GL/audio thread);
    /// textures it creates go to <paramref name="group"/>.</summary>
    public void Enqueue(Group group, Action load, string label = "preload")
    {
        if (jobs.Count == 0) { batchJobs = 0; batchMaxMs = 0; batchWatch.Reset(); batchLabel = label; }
        jobs.Enqueue(new Job(group, load));
    }

    /// <summary>Runs queued loads until the time budget is spent (always at least one). Returns true when the
    /// queue is empty. Spread over frames, each load is small enough not to be felt.</summary>
    public bool Pump(TimeSpan budget)
    {
        var spent = System.Diagnostics.Stopwatch.StartNew();
        batchWatch.Start();
        while (jobs.Count > 0)
        {
            var job = jobs.Dequeue();
            var one = System.Diagnostics.Stopwatch.StartNew();
            using (Loading(job.Group)) job.Load();
            batchJobs++;
            batchMaxMs = Math.Max(batchMaxMs, one.Elapsed.TotalMilliseconds);
            if (spent.Elapsed >= budget) break;
        }
        batchWatch.Stop();
        if (jobs.Count > 0) return false;
        if (batchJobs > 0)
            Console.WriteLine($"[resources] {batchLabel}: {batchJobs} loads, {batchWatch.ElapsedMilliseconds} ms of load time, " +
                $"slowest {batchMaxMs:F1} ms");
        batchJobs = 0;
        return true;
    }

    /// <summary>Finishes every queued load now (a stall, for when nothing hides the wait).</summary>
    public void Complete() => Pump(TimeSpan.MaxValue);

    public bool DuelActive { get; private set; }
    public int FixedCount => fixedSet.Count;
    public int DuelCount => duelSet.Count;
    public int TransientCount => transient.Count;
    /// <summary>Card textures loaded after the duel started (not covered by the preload).</summary>
    public int LateDuelLoads { get; private set; }

    public bool TryGet(string key, out Texture2D texture) =>
        fixedSet.TryGetValue(key, out texture) ||
        duelSet.TryGetValue(key, out texture) ||
        transient.TryGetValue(key, out texture);

    /// <summary>Registers a freshly created texture in the group that fits it.</summary>
    public void Add(string key, Texture2D texture)
    {
        if (loading is Group group) { Store(group, key, texture); return; }
        if (DuelActive && IsCardArtwork(key))
        {
            LateDuelLoads++;
            if (reportedLateLoads.Add(key))
                Console.Error.WriteLine("[graphics] card artwork loaded during the duel (not preloaded): " + key);
            Store(Group.Duel, key, texture);
            return;
        }
        Store(Group.Transient, key, texture);
    }

    void Store(Group group, string key, Texture2D texture)
    {
        switch (group)
        {
            case Group.Fixed: fixedSet.Add(key, texture); break;
            case Group.Duel: duelSet.Add(key, texture); break;
            default: transient.Add(key, texture); transientOrder.Enqueue(key); break;
        }
    }

    /// <summary>Textures created while the returned scope is open go to <paramref name="group"/>.</summary>
    public IDisposable Loading(Group group)
    {
        loading = group;
        return new Scope(this);
    }

    sealed class Scope(DatResourceManager owner) : IDisposable
    {
        public void Dispose() => owner.loading = null;
    }

    /// <summary>Starts a duel: the previous duel's cards are released; new ones load into the duel group.</summary>
    public void BeginDuel()
    {
        EndDuel();
        // Cards of a duel that never finished loading are stale; UI and sound jobs stay queued.
        jobs = new Queue<Job>(jobs.Where(job => job.Group != Group.Duel));
        DuelActive = true;
    }

    public void EndDuel()
    {
        DuelActive = false;
        LateDuelLoads = 0;
        reportedLateLoads.Clear();
        if (duelSet.Count > 0) retired.Add(duelSet);
        duelSet = new(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Call between frames, after the previous Raylib batch has been submitted.</summary>
    public void BeginFrame()
    {
        foreach (var set in retired) Unload(set);
        retired.Clear();
        while (transient.Count > TransientLimit)
        {
            string name = transientOrder.Dequeue();
            Raylib.UnloadTexture(transient[name]);
            transient.Remove(name);
        }
    }

    static bool IsCardArtwork(string key) =>
        key.StartsWith(@"card\", StringComparison.OrdinalIgnoreCase) ||
        key.StartsWith(@"mini\", StringComparison.OrdinalIgnoreCase);

    static void Unload(Dictionary<string, Texture2D> set)
    {
        foreach (var texture in set.Values) Raylib.UnloadTexture(texture);
        set.Clear();
    }

    public void Dispose()
    {
        Unload(transient);
        transientOrder.Clear();
        Unload(fixedSet);
        Unload(duelSet);
        foreach (var set in retired) Unload(set);
        retired.Clear();
    }
}
