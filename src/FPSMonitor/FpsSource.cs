using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace FPSMonitor;

/// <summary>Runs PresentMon (ETW, no injection) and keeps each process's recent frame times per swapchain.
/// FPS comes from the process's main swapchain: the game's, not a launcher or overlay window drawing beside it.</summary>
public sealed class FpsSource : IDisposable
{
    // PresentMon's pipe delivers rows in bursts about a second apart, so the windows are measured on PresentMon's own
    // frame clock (CPUStartTimeInMs) and the value holds between bursts; only a longer silence means no frames.
    const double WindowMs = 500; // short window: FPS reacts within half a second
    const long SilenceMs = 2000; // wall clock without a row for the process before FPS shows "--"
    const double RankMs = 2000;  // main swapchain = most frames in this much frame-clock time; older frames are dropped
    const double SwitchMs = 1000, Lead = 1.25; // another swapchain becomes main after leading by 25% for a second
    // 1% low: the main swapchain's frames in the last 30 s of frame clock, at most 60,000 kept; under 100 frames there is no value.
    public const double LowSpanMs = 30_000;
    public const int LowMaxFrames = 60_000, LowMinFrames = 100;

    sealed class ProcessFrames
    {
        // Key "" holds every frame when PresentMon gives no swapchain address: FPS then counts all of the process's frames.
        public readonly Dictionary<string, Queue<(double T, double Ms)>> Chains = [];
        public string? Main, Rival;
        public double Newest = double.MinValue, RivalSince;
        public long Arrived;
        // Frame times of the main swapchain only, cleared when another becomes main. Queue is a ring buffer; the cap bounds it.
        public readonly Queue<(double T, double Ms)> Low = new();

        public void Add(string chain, double t, double ms)
        {
            string? main0 = Main;
            AddRanked(chain, t, ms);
            if (Main != main0) Low.Clear();
            if (chain != Main) return;
            if (Low.Count == LowMaxFrames) Low.Dequeue();
            Low.Enqueue((t, ms));
            while (t - Low.Peek().T > LowSpanMs) Low.Dequeue();
        }

        void AddRanked(string chain, double t, double ms)
        {
            if (!Chains.TryGetValue(chain, out var q)) Chains[chain] = q = new();
            q.Enqueue((t, ms)); // a swapchain's rows come in frame order
            Newest = Math.Max(Newest, t);

            string? leader = null;
            int most = 0;
            foreach (var (key, rows) in Chains)
            {
                while (rows.Count > 0 && Newest - rows.Peek().T > RankMs) rows.Dequeue();
                if (rows.Count == 0) Chains.Remove(key); // stopped drawing 2 s ago (removing while enumerating is allowed)
                else if (rows.Count > most) (leader, most) = (key, rows.Count);
            }
            if (Main == null || !Chains.TryGetValue(Main, out var main)) (Main, Rival) = (leader, null);
            else if (leader == Main || most <= main.Count * Lead) Rival = null;
            else if (leader != Rival) (Rival, RivalSince) = (leader, Newest);
            else if (Newest - RivalSince >= SwitchMs) (Main, Rival) = (leader, null);
        }
    }

    readonly Dictionary<int, ProcessFrames> frames = [];
    int pidCol = -1, msCol = -1, timeCol = -1, chainCol = -1;
    double timeToMs = 1;
    // PresentMon versions name the frame clock differently; the ones without "InMs" count seconds.
    static readonly (string Name, double ToMs)[] TimeColumns = [("CPUStartTimeInMs", 1), ("CPUStartTime", 1000), ("CPUStartTimeInSeconds", 1000)];
    Process? proc;
    JobObject? job; // created on the first start, open for this source's life (the app's life)
    readonly Action<string> stopSession;
    string? session; // ETW session of the PresentMon this source started

    public const string AppSession = "PeekFPS", SelfTestSession = "PeekFPSSelfTest";

    /// <param name="stopSession">Stops an ETW session by name; tests pass a fake.</param>
    public FpsSource(Action<string>? stopSession = null) => this.stopSession = stopSession ?? EtwSession.Stop;

    /// <summary>Starts PresentMon if it never started or died (e.g. its ETW session was stopped by another tool).</summary>
    public void EnsureRunning()
    {
        if (proc is { HasExited: false }) return;
        if (proc != null) Log.Error($"PresentMon exited (code {proc.ExitCode}), restarting", "PresentMon");
        proc?.Dispose();
        proc = null;
        Start();
    }

    /// <summary>For diagnostics: PresentMon printed its CSV header / how many frame rows were parsed.</summary>
    public bool HeaderSeen { get; private set; }
    public int FrameRows => frameRows;

    /// <summary>Required columns the header lacks (e.g. "MsBetweenPresents"), or null. Rows are then ignored: FPS stays "--".</summary>
    public string? MissingColumns { get; private set; }
    int frameRows;
    long lastRow;          // tick of the newest frame row, or of the start
    DateTime? headerAt;    // when this PresentMon printed its CSV header
    readonly PresentMonWatch watch = new();

    /// <summary>For diagnostics: called for every frame row with its process, frame clock (ms) and arrival tick.</summary>
    public Action<int, double, long>? RowRead { get; set; }

    /// <param name="session">ETW session name; the self-test uses its own so it never stops a running app's session.</param>
    /// <param name="keepAppSession">The self-test sets this while PeekFPS is open, so the app's live session stays.</param>
    public void Start(string session = AppSession, bool keepAppSession = false)
    {
        // A session left open after PresentMon was killed (crash) keeps a new PresentMon from getting any events.
        if (!keepAppSession) stopSession(AppSession);
        stopSession(SelfTestSession);
        this.session = session;
        var exe = Path.Combine(AppContext.BaseDirectory, "Assets", "PresentMon.exe");
        var p = new Process
        {
            StartInfo = new ProcessStartInfo(exe,
                $"--output_stdout --stop_existing_session --session_name {session} --no_console_stats --no_track_input --no_track_gpu")
            { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true },
        };
        p.OutputDataReceived += (_, e) => { if (e.Data != null) OnLine(e.Data, Environment.TickCount64); };
        p.ErrorDataReceived += (_, e) =>
        {
            if (e.Data != null && watch.OnStderr(e.Data, frameRows, Environment.TickCount64) is { } m) Log.Error(m, "PresentMon");
        };
        pidCol = msCol = timeCol = chainCol = -1; // a new process prints its header again
        HeaderSeen = false;
        headerAt = null;
        Interlocked.Exchange(ref lastRow, Environment.TickCount64); // silence counts from the start
        MissingColumns = null;
        lock (frames) frames.Clear();  // and starts its frame clock at zero
        p.Start();           // throws if the exe is missing or blocked; proc stays null so EnsureRunning retries
        proc = p;
        try { (job ??= new JobObject()).Assign(p); }
        catch (Exception ex) { Log.Error(ex, "PresentMon Job Object"); } // PresentMon still works, it just may outlive a crash
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();
    }

    /// <summary>Call every tick: logs (rate-limited) when PresentMon gives no frame rows for 10 s with a game in front,
    /// or for 30 s with the GPU above 30 %.</summary>
    /// <returns>No frame row for 5 s while unlocked: the caller should keep the GPU load fresh.</returns>
    public bool WatchStall(bool game, string process, bool locked, float? gpuLoad)
    {
        long now = Environment.TickCount64, last = Interlocked.Read(ref lastRow);
        bool on = Running && !locked;
        if (watch.OnTick(game && on, process, last, headerAt, now) is { } m) Log.Error(m, "PresentMon");
        if (watch.OnGpuTick(on, gpuLoad, process, last, headerAt, now) is { } g) Log.Error(g, "PresentMon");
        return on && now - last >= PresentMonWatch.ProbeMs;
    }

    /// <summary>For diagnostics: the running PresentMon is in the job, so it ends when PeekFPS ends.</summary>
    public bool InJob => job != null && proc != null && job.Contains(proc);

    /// <summary>For diagnostics: PresentMon was started and has not exited.</summary>
    public bool Running => proc is { HasExited: false };

    public void OnLine(string line, long now)
    {
        var cols = line.Split(',');
        if (!HeaderSeen)
        {
            // A row before the header has numbers in it and is skipped; the first line of only names is the header.
            if (!cols.Any(c => double.TryParse(c, NumberStyles.Float, CultureInfo.InvariantCulture, out _))) ReadHeader(line, cols);
            return;
        }
        if (MissingColumns != null
            || cols.Length <= Math.Max(timeCol, Math.Max(pidCol, msCol))
            || !int.TryParse(cols[pidCol], out int pid)
            || !double.TryParse(cols[msCol], NumberStyles.Float, CultureInfo.InvariantCulture, out double ms)
            || ms <= 0
            || !double.TryParse(cols[timeCol], NumberStyles.Float, CultureInfo.InvariantCulture, out double t)) return;
        t *= timeToMs;
        string chain = chainCol >= 0 && chainCol < cols.Length ? cols[chainCol].Trim() : "";

        lock (frames)
        {
            if (!frames.TryGetValue(pid, out var p)) frames[pid] = p = new();
            p.Add(chain, t, ms);
            p.Arrived = now;
            frameRows++;
            Interlocked.Exchange(ref lastRow, now);
        }
        RowRead?.Invoke(pid, t, now);
    }

    void ReadHeader(string line, string[] cols)
    {
        // Case and whitespace do not matter: " Process ID" finds ProcessID.
        var names = cols.Select(c => string.Concat(c.Where(ch => !char.IsWhiteSpace(ch)))).ToArray();
        int Find(string name) => Array.FindIndex(names, c => c.Equals(name, StringComparison.OrdinalIgnoreCase));
        pidCol = Find("ProcessID");
        msCol = Find("MsBetweenPresents");
        chainCol = Find("SwapChainAddress"); // optional: without it all of a process's frames count
        timeCol = -1;
        foreach (var (name, toMs) in TimeColumns)
            if ((timeCol = Find(name)) >= 0) { timeToMs = toMs; break; }

        string[] missing = [.. new[] { (pidCol, "ProcessID"), (msCol, "MsBetweenPresents"), (timeCol, "CPUStartTime[InMs|InSeconds]") }
            .Where(c => c.Item1 < 0).Select(c => c.Item2)];
        if (missing.Length > 0)
        {
            MissingColumns = string.Join(", ", missing);
            Log.Error($"PresentMon column not found: {MissingColumns}. Header: {line[..Math.Min(200, line.Length)]}", "PresentMon");
        }
        headerAt = DateTime.Now;
        HeaderSeen = true;
    }

    /// <summary>Average FPS and frame time over the newest half second of the process's main swapchain, or null if no row came for 2 s.</summary>
    public (double Fps, double Ms)? Get(int pid, long now)
    {
        lock (frames)
        {
            // Drop processes that stopped drawing so the map does not grow over days of uptime.
            foreach (var (key, p) in frames.ToList())
                if (now - p.Arrived >= SilenceMs) frames.Remove(key);
            if (!frames.TryGetValue(pid, out var known) || known.Main is not { } main) return null;
            var q = known.Chains[main];
            double newest = q.Max(f => f.T);
            double avg = q.Where(f => newest - f.T <= WindowMs).Average(f => f.Ms);
            return (1000 / avg, avg);
        }
    }

    double[] lowSort = [];

    /// <summary>1% low FPS (CapFrameX/FrameView method): 1000 / mean of the slowest 1% of the main swapchain's frame times
    /// over the last 30 s, with the average FPS of the same frames (1000 / mean frame time) for the warning colour,
    /// or null under 100 frames. Call after Get, which drops a process that went silent.</summary>
    public (double Low, double Avg)? OnePercentLow(int pid)
    {
        lock (frames)
        {
            if (!frames.TryGetValue(pid, out var p) || p.Low.Count < LowMinFrames) return null;
            if (lowSort.Length < p.Low.Count) lowSort = new double[LowMaxFrames]; // allocated once, reused
            int n = 0;
            double all = 0;
            foreach (var f in p.Low) { lowSort[n++] = f.Ms; all += f.Ms; }
            Array.Sort(lowSort, 0, n);
            int k = n / 100;
            double sum = 0;
            for (int i = n - k; i < n; i++) sum += lowSort[i];
            return (1000 / (sum / k), 1000 / (all / n));
        }
    }

    public int TrackedProcesses { get { lock (frames) return frames.Count; } }
    public int TrackedSwapChains { get { lock (frames) return frames.Values.Sum(p => p.Chains.Count); } }

    public (double Fps, double Ms)? Get(int pid) => Get(pid, Environment.TickCount64);

    // PresentMon is in a KILL_ON_JOB_CLOSE job, so Windows ends it even if PeekFPS crashes or is killed.
    // If the assignment failed (logged), a crash still leaves it running until the next start's --stop_existing_session.
    // Killing PresentMon leaves its ETW session open, so Dispose stops it; after a crash the next Start does.
    public void Dispose()
    {
        try { if (proc is { HasExited: false }) proc.Kill(); } catch { }
        proc?.Dispose();
        job?.Dispose();
        if (session != null) stopSession(session);
    }
}

static class EtwSession
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")]
    static extern int ControlTrace(ulong handle, string name, byte[] properties, uint code);

    const uint EVENT_TRACE_CONTROL_STOP = 1;
    const int PropertiesSize = 120; // sizeof(EVENT_TRACE_PROPERTIES), x64
    const int NameBytes = 1024 * 2; // room for each name Windows copies back
    const int ERROR_ACCESS_DENIED = 5, ERROR_WMI_INSTANCE_NOT_FOUND = 4201;

    /// <summary>Stops the ETW session by name. No such session, or no admin rights (tests), is not an error.</summary>
    public static void Stop(string name)
    {
        var p = new byte[PropertiesSize + 2 * NameBytes];
        BinaryPrimitives.WriteInt32LittleEndian(p, p.Length);                                   // Wnode.BufferSize
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(112), PropertiesSize + NameBytes); // LogFileNameOffset
        BinaryPrimitives.WriteInt32LittleEndian(p.AsSpan(116), PropertiesSize);             // LoggerNameOffset
        int r = ControlTrace(0, name, p, EVENT_TRACE_CONTROL_STOP);
        if (r is not (0 or ERROR_WMI_INSTANCE_NOT_FOUND or ERROR_ACCESS_DENIED))
            Log.Error($"ETW session {name} could not be stopped (error {r})", "ETW");
    }
}
