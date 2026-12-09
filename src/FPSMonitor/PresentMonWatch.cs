using System.Text.RegularExpressions;

namespace FPSMonitor;

/// <summary>Turns signs of PresentMon losing events into error.log lines, rate-limited. Times are tick milliseconds.
/// Nothing is shown to the user and nothing changes how the app works.</summary>
public sealed partial class PresentMonWatch
{
    const long LostEveryMs = 60_000, StallMs = 10_000, GpuStallMs = 30_000, StallEveryMs = 600_000;
    const float GpuBusy = 30; // %
    /// <summary>No frame row for this long: the caller starts reading the GPU load for <see cref="OnGpuTick"/>.</summary>
    public const long ProbeMs = 5_000;
    long? lostAt, stallAt, gameSince, gpuSince; // stallAt is shared: one "kare vermiyor" line per outage

    // PresentMon 2.6.0 prints this to stderr once, when its session ends (MainThread.cpp).
    [GeneratedRegex(@"^warning: (\d+) ETW events were lost")]
    private static partial Regex LostLine();

    /// <summary>The message to log for a stderr line, or null: other lines, or one within a minute of the last.</summary>
    public string? OnStderr(string line, int frameRows, long now)
    {
        var m = LostLine().Match(line);
        if (!m.Success || now - lostAt < LostEveryMs) return null;
        lostAt = now;
        return $"PresentMon: {m.Groups[1].Value} ETW events were lost (frame rows: {frameRows})";
    }

    /// <summary>The message to log when a game has been in front for 10 s with PresentMon running but no frame row
    /// arriving from any process, or null. At most once in 10 minutes.</summary>
    /// <param name="watching">A game is in front and PresentMon is running.</param>
    public string? OnTick(bool watching, string process, long lastRow, DateTime? header, long now)
    {
        if (!watching) { gameSince = null; return null; }
        gameSince ??= now;
        if (now - Math.Max(lastRow, gameSince.Value) < StallMs || now - stallAt < StallEveryMs) return null;
        stallAt = now;
        return $"PresentMon kare vermiyor: {StallMs / 1000} sn kare satırı yok, öndeki süreç: {process}, son başlık: {Header(header)}";
    }

    /// <summary>The message to log when, game or not, PresentMon is running but no frame row arrived from any process
    /// for 30 s while the GPU load stayed above 30 %, or null. Shares the 10-minute limit with <see cref="OnTick"/>.</summary>
    /// <param name="watching">PresentMon is running and the screen is not locked.</param>
    public string? OnGpuTick(bool watching, float? gpuLoad, string process, long lastRow, DateTime? header, long now)
    {
        if (!watching || gpuLoad is not > GpuBusy) { gpuSince = null; return null; }
        gpuSince ??= now;
        if (now - Math.Max(lastRow, gpuSince.Value) < GpuStallMs || now - stallAt < StallEveryMs) return null;
        stallAt = now;
        return $"PresentMon kare vermiyor (GPU yükte): {GpuStallMs / 1000} sn kare satırı yok, GPU %{gpuLoad:0}, " +
               $"öndeki süreç: {process}, son başlık: {Header(header)}";
    }

    static string Header(DateTime? h) => h is { } t ? t.ToString("HH:mm:ss") : "yok";
}
