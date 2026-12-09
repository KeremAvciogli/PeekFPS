using System.Windows.Input;
using System.IO;
using FPSMonitor;
using LibreHardwareMonitor.Hardware;

namespace FPSMonitor.Tests;

public class SettingsTests
{
    [Theory]
    [InlineData(ShowMode.Game)]
    [InlineData(ShowMode.Always)]
    public void Hotkey_turns_the_choice_to_never_and_back(ShowMode choice)
    {
        var s = new Settings { Show = choice };
        s.ToggleShow();
        Assert.Equal(ShowMode.Never, s.Show);
        s.ToggleShow();
        Assert.Equal(choice, s.Show);
    }

    [Fact]
    public void Hotkey_from_never_goes_to_while_gaming_when_nothing_was_remembered()
    {
        var s = new Settings { Show = ShowMode.Never };
        s.ToggleShow();
        Assert.Equal(ShowMode.Game, s.Show);
    }

    [Fact]
    public void A_choice_made_in_the_window_after_the_hotkey_counts_at_once()
    {
        var s = new Settings { Show = ShowMode.Game };
        s.ToggleShow();               // hotkey: Never
        s.Show = ShowMode.Always;     // the window: Always, nothing hidden left over
        Assert.Equal(ShowMode.Always, s.Show);
        s.ToggleShow();               // hotkey: Never again, remembering Always
        s.ToggleShow();
        Assert.Equal(ShowMode.Always, s.Show);
    }

    [Fact]
    public void Choice_and_remembered_choice_survive_a_restart()
    {
        var path = Path.Combine(Path.GetTempPath(), $"peekfps-{Guid.NewGuid():N}.json");
        try
        {
            var s = new Settings { Show = ShowMode.Always };
            s.ToggleShow();
            s.Save(path);
            var loaded = Settings.Load(path);
            Assert.Equal(ShowMode.Never, loaded.Show);
            loaded.ToggleShow();
            Assert.Equal(ShowMode.Always, loaded.Show);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Presets_sit_flush_against_the_edge_of_any_monitor()
    {
        // Second monitor left of the primary and a 4K one at 150 %: Place works in physical pixels of the area it is given.
        foreach (var area in new[] { new Native.RECT { Left = 1920, Top = 0, Right = 3840, Bottom = 1080 },
                                     new Native.RECT { Left = -3840, Top = -200, Right = 0, Bottom = 1960 } })
        {
            int w = 300, h = 150, cx = area.Left + (area.Right - area.Left - w) / 2;
            Assert.Equal((area.Left, area.Top), Settings.Place(0, 0, area, w, h, free: false));
            Assert.Equal((cx, area.Top), Settings.Place(0.5, 0, area, w, h, free: false));
            Assert.Equal((area.Right - w, area.Top), Settings.Place(1, 0, area, w, h, free: false));
            Assert.Equal((area.Left, area.Bottom - h), Settings.Place(0, 1, area, w, h, free: false));
            Assert.Equal((area.Right - w, area.Bottom - h), Settings.Place(1, 1, area, w, h, free: false));
        }
    }

    [Fact]
    public void Dragged_position_keeps_its_gap()
    {
        var area = new Native.RECT { Left = 1920, Top = 0, Right = 3840, Bottom = 1080 };
        Assert.Equal((1920 + 11, 11), Settings.Place(0, 0, area, 200, 100, free: true)); // 1% of the height off the edge
        Assert.Equal((3840 - 200 - 11, 1080 - 100 - 11), Settings.Place(1, 1, area, 200, 100, free: true));
        Assert.Equal((2780, 11), Settings.Place(0.5, 0, area, 200, 100, free: true));
        Assert.Equal(22, Settings.Gap(2160));
    }

    [Fact]
    public void Files_from_older_versions_keep_a_dragged_position_and_snap_a_preset()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, """{ "X": 0.37, "Y": 0.8 }""");
        Assert.True(Settings.Load(path).Free); // dragged in 1.7.0: stays where it was
        File.WriteAllText(path, """{ "X": 1, "Y": 0 }""");
        Assert.False(Settings.Load(path).Free); // top-right preset: now flush
        File.WriteAllText(path, """{ "X": 0.5, "Y": 0, "Free": true }""");
        Assert.True(Settings.Load(path).Free); // saved flag wins
        File.Delete(path);
    }

    [Fact]
    public void Frac_is_inverse_of_Place_and_clamped()
    {
        var area = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1080 };
        double fx = Settings.Frac(860, 1920 - 200), fy = Settings.Frac(490, 1080 - 100);
        Assert.Equal(0.5, fx, 3);
        Assert.Equal(0.5, fy, 3);
        Assert.Equal((860, 490), Settings.Place(fx, fy, area, 200, 100, free: false));
        Assert.Equal(1.0, Settings.Frac(5000, 1720));
        Assert.Equal(0.0, Settings.Frac(-50, 980));
        Assert.Equal(0.0, Settings.Frac(10, 0)); // overlay as big as the screen
    }

    [Fact]
    public void Broken_json_falls_back_to_defaults()
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, "{ not json");
        var s = Settings.Load(path);
        Assert.True(s.Fps);
        Assert.False(s.Advanced);
        Assert.Equal(ShowMode.Game, s.Show); // default: only while a game runs
        Assert.Equal("{ not json", File.ReadAllText(path + ".bak")); // user's file kept before defaults overwrite it
        File.Delete(path);
        File.Delete(path + ".bak");
    }

    [Fact]
    public void Missing_file_gives_defaults_without_backup()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        Assert.Equal(15, Settings.Load(path).FontSize);
        Assert.False(File.Exists(path + ".bak"));
    }

    [Fact]
    public void Out_of_range_and_unknown_values_are_fixed_on_load()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, """
            { "FontSize": 99, "BackgroundOpacity": -5, "X": 3.5, "Y": -1, "TextColor": "pink",
              "Language": "xx", "Show": 7, "AdvancedSensors": null, "Hotkey": "garbage", "Ram": false,
              "EdgeGap": false }
            """);
        var s = Settings.Load(path);
        Assert.Equal(32, s.FontSize);
        Assert.Equal(0, s.BackgroundOpacity);
        Assert.Equal((1.0, 0.0), (s.X, s.Y));
        Assert.Equal("colorful", s.TextColor);
        Assert.Null(s.Language);
        Assert.Equal(ShowMode.Game, s.Show);
        Assert.Empty(s.AdvancedSensors);
        Assert.Equal(Shortcut.Default.ToString(), s.Hotkey);
        Assert.False(s.Ram); // valid values are kept; EdgeGap from 1.6 and older is ignored (the gap is always on)
        Assert.False(File.Exists(path + ".bak")); // readable file: nothing to back up

        File.WriteAllText(path, """{ "FontSize": 2, "BackgroundOpacity": 250, "TextColor": "cyan", "Language": "tr", "Show": 1, "Advanced": true }""");
        s = Settings.Load(path);
        Assert.Equal((10.0, 100), (s.FontSize, s.BackgroundOpacity));
        Assert.Equal(("cyan", "tr", ShowMode.Always), (s.TextColor, s.Language, s.Show));
        Assert.True(s.Advanced); // an Advanced user of an older version opens in Advanced
        File.Delete(path);
    }

    [Fact]
    public void Save_then_Load_roundtrips()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        new Settings { Ram = false, X = 0.3, Show = ShowMode.Never, AdvancedSensors = ["/gpu-nvidia/0/fan/1"] }.Save(path);
        var s = Settings.Load(path);
        Assert.False(s.Ram);
        Assert.Equal(0.3, s.X);
        Assert.Equal(ShowMode.Never, s.Show);
        Assert.Equal(new[] { "/gpu-nvidia/0/fan/1" }, s.AdvancedSensors);
        File.Delete(path);
    }
}

public class ShortcutTests
{
    [Fact]
    public void Formats_as_text_in_a_fixed_modifier_order()
    {
        Assert.Equal("Ctrl+Shift+O", Shortcut.Default.ToString());
        Assert.Equal("Ctrl+Alt+Shift+Win+F1", new Shortcut(ModifierKeys.Windows | ModifierKeys.Shift | ModifierKeys.Alt | ModifierKeys.Control, Key.F1).ToString());
        Assert.Equal("Alt+5", new Shortcut(ModifierKeys.Alt, Key.D5).ToString()); // not "D5"
        Assert.Equal((0x2u | 0x4u, 0x4Fu), (Shortcut.Default.Win32Mods, Shortcut.Default.Vk)); // what RegisterHotKey gets
    }

    [Fact]
    public void Parses_text_and_rejects_hotkeys_without_a_modifier()
    {
        Assert.Equal(Shortcut.Default, Shortcut.Parse("ctrl + shift + o"));
        Assert.Equal(new Shortcut(ModifierKeys.Alt, Key.D5), Shortcut.Parse("Alt+5"));
        var k = new Shortcut(ModifierKeys.Control | ModifierKeys.Windows, Key.F12);
        Assert.Equal(k, Shortcut.Parse(k.ToString()));
        foreach (var bad in new[] { null, "", "O", "F1", "Ctrl", "Ctrl+Shift", "Ctrl+LeftShift", "Hyper+O", "Ctrl+Nope", "Ctrl+79" })
            Assert.Null(Shortcut.Parse(bad));
        Assert.False(new Shortcut(ModifierKeys.None, Key.O).IsValid);
        Assert.False(new Shortcut(ModifierKeys.Control, Key.LeftCtrl).IsValid); // only Ctrl held down so far
    }

    [Fact]
    public void Settings_hotkey_defaults_for_old_files_and_roundtrips()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, """{ "Fps": false }"""); // written by a version without the hotkey setting
        Assert.Equal(Shortcut.Default, Settings.Load(path).GetHotkey());

        new Settings { Hotkey = "Ctrl+Alt+F9" }.Save(path);
        Assert.Equal(new Shortcut(ModifierKeys.Control | ModifierKeys.Alt, Key.F9), Settings.Load(path).GetHotkey());

        File.WriteAllText(path, """{ "Hotkey": "garbage" }""");
        Assert.Equal(Shortcut.Default, Settings.Load(path).GetHotkey());
        File.Delete(path);
    }
}

public class FpsSourceTests
{
    // PresentMon 2.6 stdout header, cut after the last column FpsSource reads
    const string Header = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,"
        + "TimeInMs,MsBetweenSimulationStart,MsBetweenPresents,MsBetweenDisplayChange,MsInPresentAPI,MsRenderPresentLatency,MsUntilDisplayed,CPUStartTimeInMs";

    // ms = MsBetweenPresents, t = CPUStartTimeInMs (PresentMon's clock: ms since its capture started)
    static string Row(int pid, object ms, object t, string chain = "0x1") =>
        FormattableString.Invariant($"game.exe,{pid},{chain},DXGI,0,0,1,Hardware: Independent Flip,0,NA,{ms},{ms},0.04,0.5,0.5,{t}");

    // Steady frames of process 42's swapchains from `from` to `to` ms, in frame-clock order, each row arriving at its frame time.
    static void Feed(FpsSource f, double from, double to, params (string Chain, double Fps)[] chains)
    {
        var rows = chains.SelectMany(c => Enumerable.Range(0, (int)((to - from) * c.Fps / 1000))
            .Select(k => (T: from + k * 1000 / c.Fps, c.Chain, Ms: 1000 / c.Fps)));
        foreach (var r in rows.OrderBy(r => r.T)) f.OnLine(Row(42, r.Ms, r.T, r.Chain), (long)r.T);
    }

    [Fact]
    public void Fps_comes_from_the_swapchain_with_the_most_frames()
    {
        // e.g. a game drawing at 300 FPS next to a 30 FPS launcher or overlay window in the same process
        var f = new FpsSource();
        f.OnLine(Header, 0);
        Feed(f, 0, 3000, ("0x1", 30), ("0x2", 300));
        var r = f.Get(42, 3000)!.Value;
        Assert.Equal(300, r.Fps, 1);
        Assert.Equal(1000.0 / 300, r.Ms, 3);
    }

    [Fact]
    public void A_new_main_swapchain_takes_over_only_after_leading_for_a_second()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        Feed(f, 0, 1000, ("0xA", 10));
        Feed(f, 1000, 1990, ("0xA", 10), ("0xB", 300)); // 0xB leads from its first frames on, but not for a second yet
        Assert.Equal(10, f.Get(42, 1990)!.Value.Fps, 1);
        Feed(f, 1990, 2100, ("0xA", 10), ("0xB", 300));
        Assert.Equal(300, f.Get(42, 2100)!.Value.Fps, 1);
    }

    [Theory]
    [InlineData("Other", "0x1", "0x2")]      // PresentMon without a SwapChainAddress column
    [InlineData("SwapChainAddress", "", "")] // column there, values blank
    public void Without_swapchain_addresses_all_frames_of_the_process_count(string column, string a, string b)
    {
        var f = new FpsSource();
        f.OnLine(Header.Replace("SwapChainAddress", column), 0);
        Feed(f, 0, 3000, (a, 30), (b, 300));
        // ~166 frames in the newest half second, 30 and 300 FPS together, as before swapchains were told apart
        Assert.InRange(f.Get(42, 3000)!.Value.Fps, 160, 170);
        Assert.Equal(1, f.TrackedSwapChains);
    }

    [Fact]
    public void A_swapchain_without_frames_for_two_seconds_is_forgotten()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        Feed(f, 0, 1000, ("0x1", 60), ("0x2", 60));
        Assert.Equal(2, f.TrackedSwapChains);
        Feed(f, 1000, 2900, ("0x2", 60)); // 0x1's last frame is not 2 s old yet
        Assert.Equal(2, f.TrackedSwapChains);
        Feed(f, 2900, 3100, ("0x2", 60));
        Assert.Equal(1, f.TrackedSwapChains);
        Assert.Equal(60, f.Get(42, 3100)!.Value.Fps, 1);
    }

    [Fact]
    public void Averages_frames_per_process()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        f.OnLine(Row(42, 10.0, 100.0), 100);
        f.OnLine(Row(42, 20.0, 120.0), 200);
        f.OnLine(Row(7, 5.0, 120.0), 200);
        var r = f.Get(42, 300);
        Assert.NotNull(r);
        Assert.Equal(15.0, r.Value.Ms, 3);
        Assert.Equal(1000.0 / 15, r.Value.Fps, 3);
        Assert.Null(f.Get(99, 300));
    }

    [Fact]
    public void Window_is_the_last_half_second_of_PresentMon_time_not_of_arrival()
    {
        // One burst carries a second at 30 FPS, then a second at 60 FPS: only the newest half second counts.
        var f = new FpsSource();
        f.OnLine(Header, 0);
        for (int k = 0; k < 30; k++) f.OnLine(Row(42, 1000.0 / 30, k * 1000.0 / 30), 2000);
        for (int k = 0; k < 60; k++) f.OnLine(Row(42, 1000.0 / 60, 1000 + k * 1000.0 / 60), 2000);
        Assert.Equal(60, f.Get(42, 2000)!.Value.Fps, 1);
    }

    [Theory]
    [InlineData("CPUStartTimeInMs", 1)]
    [InlineData("CPUStartTime", 1000)]
    [InlineData("CPUStartTimeInSeconds", 1000)]
    [InlineData(" cpu Start Time in SECONDS ", 1000)] // case and spaces do not matter
    public void Every_frame_clock_column_gives_the_right_fps(string column, double unitMs)
    {
        // Same frames as the window test: seconds must become ms, or all 90 frames fall in the window (45 FPS).
        var f = new FpsSource();
        f.OnLine(Header.Replace("CPUStartTimeInMs", column).Replace("ProcessID", "Process ID"), 0);
        for (int k = 0; k < 30; k++) f.OnLine(Row(42, 1000.0 / 30, k * 1000.0 / 30 / unitMs), 2000);
        for (int k = 0; k < 60; k++) f.OnLine(Row(42, 1000.0 / 60, (1000 + k * 1000.0 / 60) / unitMs), 2000);
        Assert.Null(f.MissingColumns);
        Assert.Equal(60, f.Get(42, 2000)!.Value.Fps, 1);
    }

    [Theory]
    [InlineData(450)]
    [InlineData(60)]
    public void Fps_never_goes_blank_when_rows_arrive_in_one_second_bursts(int fps)
    {
        const long Burst = 1006; // measured: the pipe hands over rows about once a second, longest gap 1006 ms
        double frameMs = 1000.0 / fps;
        var f = new FpsSource();
        f.OnLine(Header, 0);
        int k = 0;
        long sent = 0;
        for (long now = 0; now <= 10_000; now += 250) // the app reads FPS every 250 ms
        {
            for (; sent + Burst <= now; sent += Burst) // deliver every burst that is due
                for (; k * frameMs < sent + Burst; k++) f.OnLine(Row(42, frameMs, k * frameMs), sent + Burst);
            var r = f.Get(42, now);
            if (now < Burst) { Assert.Null(r); continue; }
            Assert.True(r.HasValue, $"blank at {now} ms");
            Assert.Equal(fps, r.Value.Fps, 1);
        }
    }

    [Fact]
    public void Fps_is_blank_only_after_two_seconds_without_rows()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        f.OnLine(Row(42, 2.0, 100.0), 1000);
        Assert.NotNull(f.Get(42, 2999)); // the last value stays until the next burst
        Assert.Null(f.Get(42, 3000));
        Assert.Equal(0, f.TrackedProcesses); // a process that stopped drawing is forgotten
    }

    [Fact]
    public void Ignores_rows_before_header_and_bad_values()
    {
        var f = new FpsSource();
        f.OnLine(Row(42, 10.0, 0.0), 0);        // no header yet
        f.OnLine(Header.ToLowerInvariant(), 0); // header match is case-insensitive
        f.OnLine(Row(42, "NA", 10.0), 10);
        f.OnLine(Row(42, 9.0, "NA"), 15);
        f.OnLine(Row(42, 8.0, 20.0), 20);
        Assert.Equal(8.0, f.Get(42, 30)!.Value.Ms, 3);
    }

    // Start launches the real PresentMon; without admin it exits at once, only the session calls matter here.
    [Fact]
    public void Start_stops_both_leftover_sessions_and_Dispose_stops_its_own()
    {
        var stopped = new List<string>();
        var f = new FpsSource(stopped.Add);
        f.Start();
        Assert.Equal(["PeekFPS", "PeekFPSSelfTest"], stopped);
        stopped.Clear();
        f.Dispose();
        Assert.Equal(["PeekFPS"], stopped);
    }

    [Fact]
    public void Self_test_leaves_a_running_apps_session_alone()
    {
        var stopped = new List<string>();
        var f = new FpsSource(stopped.Add);
        f.Start("PeekFPSSelfTest", keepAppSession: true);
        Assert.Equal(["PeekFPSSelfTest"], stopped);
        stopped.Clear();
        f.Dispose();
        Assert.Equal(["PeekFPSSelfTest"], stopped);
    }

    [Fact]
    public void Dispose_without_Start_stops_no_session()
    {
        var stopped = new List<string>();
        new FpsSource(stopped.Add).Dispose();
        Assert.Empty(stopped);
    }

    // `count` frames of `ms` for process 42 from frame clock `t`, which advances by `step` (default: the frame time). Returns the next t.
    static double Frames(FpsSource f, double t, int count, double ms, double step = 0)
    {
        for (int k = 0; k < count; k++, t += step > 0 ? step : ms) f.OnLine(Row(42, ms, t), (long)t);
        return t;
    }

    [Fact]
    public void One_percent_low_is_the_mean_of_the_slowest_1_percent_of_frames()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        double t = Frames(f, 0, 490, 2);
        t = Frames(f, t, 5, 20);
        t = Frames(f, t, 490, 2);
        t = Frames(f, t, 5, 10);
        Frames(f, t, 10, 5);
        // 1000 frames: the slowest 10 are 5 × 20 ms and 5 × 10 ms, mean 15 ms (the 99th percentile alone would give 10 ms).
        var r = f.OnePercentLow(42)!.Value;
        Assert.Equal(1000 / 15.0, r.Low, 6);
        // The warning colour compares it with the average FPS of the same 30 s, not the instant FPS: 1000 frames in 2160 ms.
        Assert.Equal(1000 / 2.16, r.Avg, 6);
    }

    [Fact]
    public void One_percent_low_drops_frames_older_than_30_s_of_frame_clock()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        double t = Frames(f, 0, 200, 50); // 10 s of 20 FPS stutter, then smooth 100 FPS
        Assert.Equal(20, f.OnePercentLow(42)!.Value.Low, 6);
        t = Frames(f, t, 2900, 10);       // 29 s later the newest stutter frames still count
        Assert.True(f.OnePercentLow(42)?.Low < 50);
        Frames(f, t, 101, 10);            // 30 s after the last one they are gone
        Assert.Equal(100, f.OnePercentLow(42)!.Value.Low, 6);
    }

    [Fact]
    public void One_percent_low_is_hidden_under_100_frames()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        double t = Frames(f, 0, 99, 5);
        Assert.Null(f.OnePercentLow(42));
        Frames(f, t, 1, 5);
        Assert.Equal(200, f.OnePercentLow(42)!.Value.Low, 6);
        Assert.Null(f.OnePercentLow(7));
    }

    [Fact]
    public void One_percent_low_keeps_at_most_60000_frames()
    {
        var f = new FpsSource();
        f.OnLine(Header, 0);
        // 61,000 frames in 6.1 s of frame clock: the 1,000 slow ones are pushed out by the cap, not by age.
        double t = Frames(f, 0, 1000, 10, step: 0.1);
        Frames(f, t, FpsSource.LowMaxFrames, 1, step: 0.1);
        Assert.Equal(1000, f.OnePercentLow(42)!.Value.Low, 6);
    }
}

public class JobObjectTests
{
    [Fact]
    public void Closing_the_job_ends_its_processes()
    {
        using var p = System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo("ping.exe", "-n 30 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true })!;
        try
        {
            var job = new JobObject();
            Assert.False(job.Contains(p));
            job.Assign(p);
            Assert.True(job.Contains(p));
            job.Dispose(); // like PeekFPS dying: the last handle closes
            Assert.True(p.WaitForExit(5000));
        }
        finally { if (!p.HasExited) p.Kill(); }
    }
}

public class HardwareTests
{
    static HardwareSource.Reading R(string hw, HardwareType t, SensorType k, string name, float? v) => new(hw, t, k, name, v);

    [Fact]
    public void Picks_standard_values_and_busiest_discrete_gpu()
    {
        var list = new[]
        {
            R("/intelcpu/0", HardwareType.Cpu, SensorType.Load, "CPU Total", 34),
            R("/intelcpu/0", HardwareType.Cpu, SensorType.Temperature, "Core Average", 55),
            R("/intelcpu/0", HardwareType.Cpu, SensorType.Temperature, "CPU Package", 62),
            R("/ram", HardwareType.Memory, SensorType.Data, "Memory Used", 14),
            R("/ram", HardwareType.Memory, SensorType.Data, "Memory Available", 50),
            R("/vram", HardwareType.Memory, SensorType.Data, "Memory Used", 99),
            R("/gpu-intel-integrated/x", HardwareType.GpuIntel, SensorType.Load, "D3D 3D", 100),
            R("/gpu-nvidia/0", HardwareType.GpuNvidia, SensorType.Load, "GPU Core", 10),
            R("/gpu-nvidia/1", HardwareType.GpuNvidia, SensorType.Load, "GPU Core", 97),
            R("/gpu-nvidia/1", HardwareType.GpuNvidia, SensorType.Temperature, "GPU Core", 71),
            R("/gpu-nvidia/1", HardwareType.GpuNvidia, SensorType.SmallData, "GPU Memory Used", 18432),
            R("/gpu-nvidia/1", HardwareType.GpuNvidia, SensorType.SmallData, "GPU Memory Total", 24576),
        };
        var s = HardwareSource.Pick(list);
        Assert.Equal(34, s.CpuLoad);
        Assert.Equal(62, s.CpuTemp);
        Assert.Equal(97, s.GpuLoad);
        Assert.Equal(71, s.GpuTemp);
        Assert.Equal(18, s.VramUsedGb);
        Assert.Equal(24, s.VramTotalGb);
        Assert.Equal(14, s.RamUsedGb);
        Assert.Equal(64, s.RamTotalGb);
    }

    [Fact]
    public void Amd_ryzen_and_radeon_names_are_found()
    {
        var list = new[]
        {
            R("/amdcpu/0", HardwareType.Cpu, SensorType.Temperature, "Core (Tctl)", 68),
            R("/gpu-amd/0", HardwareType.GpuAmd, SensorType.Load, "GPU Core", 88),
            R("/gpu-amd/0", HardwareType.GpuAmd, SensorType.Temperature, "GPU Hot Spot", 80),
            R("/gpu-amd/0", HardwareType.GpuAmd, SensorType.SmallData, "D3D Dedicated Memory Used", 6144),
            R("/gpu-amd/0", HardwareType.GpuAmd, SensorType.SmallData, "D3D Dedicated Memory Total", 16384),
        };
        var s = HardwareSource.Pick(list);
        Assert.Equal(68, s.CpuTemp);
        Assert.Equal(88, s.GpuLoad);
        Assert.Equal(80, s.GpuTemp);
        Assert.Equal(6, s.VramUsedGb);
        Assert.Equal(16, s.VramTotalGb);
    }

    [Fact]
    public void Cpu_percent_from_system_time_deltas()
    {
        Assert.Equal(25f, HardwareSource.CpuPercent(idle: 750, kernel: 800, user: 200)); // 250 busy of 1000
        Assert.Equal(0f, HardwareSource.CpuPercent(idle: 1000, kernel: 1000, user: 0));
        Assert.Null(HardwareSource.CpuPercent(0, 0, 0));                                  // no time passed
    }

    [Fact]
    public void Windows_memory_and_cpu_counters_work_here()
    {
        var (used, total) = Native.Memory();
        Assert.True(total > 1 && used > 0 && used < total);
        Assert.True(Native.GetSystemTimes(out _, out long kernel, out _) && kernel > 0);
    }

    [Fact]
    public void Missing_cpu_temp_is_null_and_igpu_only_works()
    {
        var list = new[]
        {
            R("/amdcpu/0", HardwareType.Cpu, SensorType.Temperature, "Core (Tctl/Tdie)", null),
            R("/gpu-intel-integrated/x", HardwareType.GpuIntel, SensorType.Load, "D3D 3D", 40),
            R("/gpu-intel-integrated/x", HardwareType.GpuIntel, SensorType.SmallData, "D3D Shared Memory Used", 1024),
            R("/gpu-intel-integrated/x", HardwareType.GpuIntel, SensorType.SmallData, "D3D Shared Memory Total", 8192),
        };
        var s = HardwareSource.Pick(list);
        Assert.Null(s.CpuTemp);
        Assert.Equal(40, s.GpuLoad);
        Assert.Equal(1, s.VramUsedGb);
        Assert.Equal(8, s.VramTotalGb);
    }

    // One GPU with the given sensors (names as LibreHardwareMonitor 0.9.6 creates them).
    static float? GpuPower(HardwareType t, params (SensorType Kind, string Name, float? Value)[] sensors) =>
        HardwareSource.Pick(sensors.Select(x => R("/gpu/0", t, x.Kind, x.Name, x.Value))
            .Prepend(R("/gpu/0", t, SensorType.Load, "GPU Core", 50))).GpuPower;

    [Fact]
    public void Gpu_power_is_the_card_total_else_the_chip_for_each_vendor()
    {
        // NVIDIA: "GPU Power" and "GPU Board Power" are loads (% of the limit); "GPU Package" is the board power in watts.
        Assert.Equal(220, GpuPower(HardwareType.GpuNvidia, (SensorType.Load, "GPU Power", 19), (SensorType.Load, "GPU Board Power", 23),
            (SensorType.Power, "12VHPWR Connector", 230), (SensorType.Power, "GPU Package", 220)));
        // AMD: "GPU Package" is the total, "GPU Core" the chip; SoC and PPT are never shown.
        Assert.Equal(300, GpuPower(HardwareType.GpuAmd, (SensorType.Power, "GPU Core", 250), (SensorType.Power, "GPU SoC", 20),
            (SensorType.Power, "GPU PPT", 280), (SensorType.Power, "GPU Package", 300)));
        Assert.Equal(250, GpuPower(HardwareType.GpuAmd, (SensorType.Power, "GPU SoC", 20), (SensorType.Power, "GPU PPT", 280),
            (SensorType.Power, "GPU Core", 250)));
        // The self-test names the sensor it came from.
        Assert.Equal("GPU Core", HardwareSource.Pick([R("/gpu/0", HardwareType.GpuAmd, SensorType.Power, "GPU SoC", 20),
            R("/gpu/0", HardwareType.GpuAmd, SensorType.Power, "GPU Core", 250)]).GpuPowerName);
        // Intel Arc: "GPU Total" is the card, "GPU Package" the chip; an Intel iGPU only has "GPU Power".
        Assert.Equal(190, GpuPower(HardwareType.GpuIntel, (SensorType.Power, "GPU Package", 150), (SensorType.Power, "GPU Total", 190)));
        Assert.Equal(150, GpuPower(HardwareType.GpuIntel, (SensorType.Power, "GPU Package", 150)));
        Assert.Equal(12, GpuPower(HardwareType.GpuIntel, (SensorType.Power, "GPU Power", 12)));
    }

    [Fact]
    public void Gpu_power_is_null_without_a_power_sensor_of_the_shown_gpu()
    {
        Assert.Null(GpuPower(HardwareType.GpuNvidia, (SensorType.Load, "GPU Power", 19), (SensorType.Load, "GPU Board Power", 23)));
        Assert.Null(GpuPower(HardwareType.GpuNvidia, (SensorType.Power, "GPU Package", null)));
        Assert.Null(GpuPower(HardwareType.GpuAmd, (SensorType.Power, "GPU SoC", 20), (SensorType.Power, "GPU PPT", 280)));
        Assert.Null(GpuPower(HardwareType.GpuIntel));
        // The iGPU's watts must not show up on the discrete card's line.
        var s = HardwareSource.Pick([
            R("/gpu-nvidia/0", HardwareType.GpuNvidia, SensorType.Load, "GPU Core", 97),
            R("/gpu-intel-integrated/x", HardwareType.GpuIntel, SensorType.Power, "GPU Power", 12)]);
        Assert.Equal("/gpu-nvidia/0", s.GpuId);
        Assert.Null(s.GpuPower);
    }
}

public class OverlayTests
{
    [Fact]
    public void Lines_skip_disabled_metrics_and_show_dash_for_missing()
    {
        var s = new Settings { GpuTemp = false, Vram = false, Ram = false, FrameTime = false };
        var hw = new HardwareSource.Snapshot(34, null, 97, 71, 18, 24, 14, 64);
        var lines = OverlayWindow.Lines(s, hw, (144.4, 6.9), []);
        Assert.Equal(new[] { ("GPU", "97%"), ("CPU", "34%  —"), ("FPS", "144") }, lines);
    }

    [Fact]
    public void All_off_group_is_dropped_and_extras_appended()
    {
        var s = new Settings { CpuLoad = false, CpuTemp = false, Advanced = true };
        var hw = new HardwareSource.Snapshot(null, null, null, null, null, null, 14.1f, 64);
        var lines = OverlayWindow.Lines(s, hw, null, [("GPU Fan 1", "1040 RPM")]);
        Assert.DoesNotContain(lines, l => l.Label == "CPU");
        Assert.Contains(("RAM", "14.1 / 64.0 GB"), lines);
        Assert.Contains(("FPS", "—  — ms"), lines);
        Assert.Equal(("GPU Fan 1", "1040 RPM"), lines[^1]);
    }

    [Fact]
    public void Picked_sensors_show_only_in_Advanced()
    {
        // Same lines for the overlay and the settings preview; readings from before a switch to Standard still carry extras.
        var hw = new HardwareSource.Snapshot(null, null, null, null, null, null, 14.1f, 64);
        var s = new Settings { AdvancedSensors = ["/intelcpu/0/temperature/1"] };
        Assert.DoesNotContain(("CPU Core #1", "65°C"), OverlayWindow.Lines(s, hw, null, [("CPU Core #1", "65°C")]));
        s.Advanced = true;
        Assert.Contains(("CPU Core #1", "65°C"), OverlayWindow.Lines(s, hw, null, [("CPU Core #1", "65°C")]));
    }

    static Native.RECT R(int l, int t, int r, int b) => new() { Left = l, Top = t, Right = r, Bottom = b };

    [Fact]
    public void Mode_switch_keeps_the_window_centre_and_stays_inside_the_work_area()
    {
        var work = R(0, 0, 1920, 1032);
        // Standard 800 -> Advanced 1240 in the middle of the screen: grows equally to both sides, centre unchanged.
        Assert.Equal((340, 200), MainWindow.Recenter(R(560, 200, 1360, 900), 1240, 700, work));
        // ... and back: shrinks around the same centre.
        Assert.Equal((560, 200), MainWindow.Recenter(R(340, 200, 1580, 900), 800, 700, work));
        // Against the right edge: the wider window would stick out, so it is pulled back to the edge.
        Assert.Equal((680, 100), MainWindow.Recenter(R(1120, 100, 1920, 800), 1240, 700, work));
        // Against the left edge.
        Assert.Equal((0, 100), MainWindow.Recenter(R(0, 100, 800, 800), 1240, 700, work));
        // Taller than before near the bottom (taskbar excluded): pulled up into the work area.
        Assert.Equal((340, 232), MainWindow.Recenter(R(560, 400, 1360, 1032), 1240, 800, work));
        // Wider than the screen: its left edge stays on the screen.
        Assert.Equal((0, 0), MainWindow.Recenter(R(100, 0, 900, 700), 1240, 700, R(0, 0, 1024, 728)));
    }

    [Fact]
    public void Mode_switch_works_on_a_second_monitor_left_of_the_first_at_another_dpi()
    {
        // Physical pixels: a 150 % 2560x1440 monitor at x -2560 (work area above a 72 px taskbar).
        var work = R(-2560, 0, 0, 1368);
        Assert.Equal((-2210, 300), MainWindow.Recenter(R(-1880, 300, -680, 1350), 1860, 1050, work)); // centre kept
        Assert.Equal((-1860, 300), MainWindow.Recenter(R(-1200, 300, 0, 1350), 1860, 1050, work));    // right edge of that monitor
        Assert.Equal((-2560, 300), MainWindow.Recenter(R(-2560, 300, -1360, 1350), 1860, 1050, work)); // its left edge
    }

    [Fact]
    public void Gpu_power_is_off_by_default_and_hidden_without_a_sensor()
    {
        var hw = new HardwareSource.Snapshot(34, 62, 97, 71, 18, 24, 14, 64, GpuPower: 220.4f);
        Assert.False(new Settings().GpuPower);
        Assert.Contains(("GPU", "97%  71°C"), OverlayWindow.Lines(new Settings(), hw, null, []));
        var on = new Settings { GpuPower = true };
        Assert.Contains(("GPU", "97%  71°C  220W"), OverlayWindow.Lines(on, hw, null, []));
        Assert.Contains(("GPU", "97%  71°C"), OverlayWindow.Lines(on, hw with { GpuPower = null }, null, []));
    }

    [Fact]
    public void One_percent_low_is_off_by_default_and_ends_the_fps_line()
    {
        var hw = new HardwareSource.Snapshot(34, 62, 97, 71, 18, 24, 14, 64);
        Assert.False(new Settings().OnePercentLow);
        Assert.Contains(("FPS", "497  2.0 ms"), OverlayWindow.Lines(new Settings(), hw, (497, 2.0), [], 310));
        var on = new Settings { OnePercentLow = true };
        Assert.Contains(("FPS", "497  2.0 ms  1% 310"), OverlayWindow.Lines(on, hw, (497, 2.0), [], 310.4));
        Assert.Contains(("FPS", "497  2.0 ms  1% —"), OverlayWindow.Lines(on, hw, (497, 2.0), [], null));
    }
}

[Collection("UI")] // Fill builds WPF runs on the shared UI thread
public class WarningColorTests
{
    static readonly Settings On = new() { WarningColors = true, OnePercentLow = true, GpuPower = true };
    static HardwareSource.Snapshot Temps(float? cpu, float? gpu) => new(34, cpu, 97, gpu, 18, 24, 14, 64, GpuPower: 220);

    static Alerts After(params (float? Cpu, float? Gpu, double Avg, double? Low)[] ticks)
    {
        var a = new Alerts();
        foreach (var t in ticks) a.Update(On, Temps(t.Cpu, t.Gpu), t.Avg, t.Low);
        return a;
    }

    [Fact]
    public void Thresholds_are_gpu_85_cpu_90_and_low_under_half_the_30_s_average_fps()
    {
        Assert.False(new Settings().WarningColors);
        var below = After((89.9f, 84.9f, 100, 50));
        Assert.Equal((false, false, false), (below.Cpu, below.Gpu, below.Low));
        var a = After((90, 85, 100, 49.9));
        Assert.Equal((true, true, true), (a.Cpu, a.Gpu, a.Low));
        var none = After((null, null, 100, null));
        Assert.Equal((false, false, false), (none.Cpu, none.Gpu, none.Low));
    }

    [Fact]
    public void A_warning_holds_until_2_degrees_or_5_points_back()
    {
        var held = After((90, 85, 100, 40), (88.1f, 83.1f, 100, 54.9));
        Assert.Equal((true, true, true), (held.Cpu, held.Gpu, held.Low));
        var back = After((90, 85, 100, 40), (88, 83, 100, 55));
        Assert.Equal((false, false, false), (back.Cpu, back.Gpu, back.Low));
        // Once off, it needs the full threshold again.
        var rearm = After((90, 85, 100, 40), (88, 83, 100, 55), (89, 84, 100, 52));
        Assert.Equal((false, false, false), (rearm.Cpu, rearm.Gpu, rearm.Low));
    }

    [Fact]
    public void Only_the_warned_value_is_marked_and_nothing_when_the_box_is_off()
    {
        var hw = Temps(91, 87);
        var a = new Alerts();
        a.Update(On, hw, 144, 60);
        var lines = OverlayWindow.Lines(On, hw, (144, 6.9), [], 60, a);
        Assert.Contains(("GPU", $"97%  {OverlayWindow.Hot}87°C  220W"), lines);
        Assert.Contains(("CPU", $"34%  {OverlayWindow.Hot}91°C"), lines);
        Assert.Contains(("FPS", $"144  6.9 ms  {OverlayWindow.Low}1% 60"), lines);

        var off = new Settings { OnePercentLow = true, GpuPower = true };
        a.Update(off, hw, 144, 60);
        Assert.Equal((false, false, false), (a.Cpu, a.Gpu, a.Low));
        Assert.DoesNotContain(OverlayWindow.Lines(off, hw, (144, 6.9), [], 60, a), l => l.Value.IndexOfAny([OverlayWindow.Hot, OverlayWindow.Low]) >= 0);
    }

    const string Red = "#FFFF6B6B", Yellow = "#FFFFD54F";

    [Theory]
    [InlineData("white", Red, Yellow)]
    [InlineData("colorful", Red, Red)] // the 1% low beside the yellow FPS label turns red
    [InlineData("red", Yellow, Yellow)]
    [InlineData("yellow", Red, Red)]
    public void Warned_value_takes_the_other_warning_color_when_its_line_has_its_color(string color, string hot, string low)
    {
        var runs = Ui.Run(() =>
        {
            var tb = new System.Windows.Controls.TextBlock();
            OverlayWindow.Fill(tb, [("GPU", $"97%  {OverlayWindow.Hot}87°C  220W"), ("FPS", $"144  {OverlayWindow.Low}1% 60")], color);
            return tb.Inlines.OfType<System.Windows.Documents.Run>()
                .Select(r => (r.Text, Color: ((System.Windows.Media.SolidColorBrush)r.Foreground).Color.ToString(), Bold: r.FontWeight == System.Windows.FontWeights.Bold))
                .ToList();
        });
        Assert.Equal("97%  87°C  220W", string.Concat(runs.Skip(1).Take(3).Select(r => r.Text)));
        Assert.Equal(("87°C", hot, false), runs.Single(r => r.Text == "87°C"));
        Assert.Equal(("1% 60", low, false), runs.Single(r => r.Text == "1% 60"));
        // The rest of the line keeps the chosen text color and weight.
        Assert.All(runs.Where(r => r.Text is "97%  " or "  220W" or "144  "), r => Assert.False(r.Bold));
        Assert.Equal(runs.Single(r => r.Text == "97%  ").Color, runs.Single(r => r.Text == "  220W").Color);
    }

    [Fact]
    public void In_every_text_color_and_line_a_warning_never_has_a_color_of_its_line()
    {
        string[] labels = ["GPU", "VRAM", "CPU", "RAM", "FPS", "Core #1"]; // the last one: an Advanced-mode sensor
        var wrong = Ui.Run(() =>
        {
            var found = new List<string>();
            foreach (var (mode, _) in OverlayWindow.TextColors)
                foreach (var label in labels)
                    foreach (var mark in new[] { OverlayWindow.Hot, OverlayWindow.Low })
                    {
                        var tb = new System.Windows.Controls.TextBlock();
                        OverlayWindow.Fill(tb, [(label, $"1  {mark}2  3")], mode);
                        var runs = tb.Inlines.OfType<System.Windows.Documents.Run>().ToList();
                        static string C(System.Windows.Documents.Run r) => ((System.Windows.Media.SolidColorBrush)r.Foreground).Color.ToString();
                        var warn = runs.Single(r => r.Text == "2");
                        // The line's own colors: its label and the rest of its text. No line has both red and yellow.
                        var line = runs.Where(r => r != warn).Select(C).ToHashSet();
                        var (first, second) = mark == OverlayWindow.Hot ? (Red, Yellow) : (Yellow, Red);
                        var expected = line.Contains(first) ? second : first;
                        bool bold = warn.FontWeight == System.Windows.FontWeights.Bold;
                        if (C(warn) != expected || line.Contains(C(warn)) || bold)
                            found.Add($"{mode}/{label}/{(mark == OverlayWindow.Hot ? "hot" : "low")}: {C(warn)} bold {bold}, line {string.Join(" ", line)}");
                    }
            return found;
        });
        Assert.Empty(wrong);
    }

    [Fact]
    public void A_line_with_both_warning_colors_shows_the_warning_white_and_bold()
    {
        var (red, yellow) = Ui.Run(() =>
        {
            System.Windows.Media.Brush B(string hex) => (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFromString(hex)!;
            return (OverlayWindow.WarnLook(OverlayWindow.Hot, B(Red), B(Yellow)), OverlayWindow.WarnLook(OverlayWindow.Low, B(Yellow), B(Red)));
        });
        Assert.Equal((System.Windows.Media.Colors.White, true), (((System.Windows.Media.SolidColorBrush)red.Color).Color, red.Bold));
        Assert.Equal((System.Windows.Media.Colors.White, true), (((System.Windows.Media.SolidColorBrush)yellow.Color).Color, yellow.Bold));
    }
}

[Collection("UI")]
public class LangTests
{
    [Fact]
    public void Every_text_exists_in_every_language_with_the_same_placeholders()
    {
        foreach (var (key, row) in Lang.Text)
        {
            Assert.True(row.Length == Lang.Languages.Length, $"{key}: {row.Length} translations");
            var placeholders = System.Text.RegularExpressions.Regex.Matches(row[0], @"\{\d\}").Select(m => m.Value).Order().ToList();
            for (int i = 0; i < row.Length; i++)
            {
                Assert.False(string.IsNullOrWhiteSpace(row[i]), $"{key} is empty in {Lang.Languages[i].Code}");
                var other = System.Text.RegularExpressions.Regex.Matches(row[i], @"\{\d\}").Select(m => m.Value).Order().ToList();
                Assert.True(placeholders.SequenceEqual(other), $"{key} placeholders differ in {Lang.Languages[i].Code}");
            }
        }
    }

    [Fact]
    public void Every_text_color_choice_has_a_translated_name()
    {
        foreach (var (code, _) in OverlayWindow.TextColors)
            Assert.True(Lang.Text.ContainsKey("Color_" + code), code);
    }

    [Fact]
    public void Detects_windows_language_and_falls_back_to_english()
    {
        Assert.Equal("tr", Lang.Detect(new System.Globalization.CultureInfo("tr-TR")));
        Assert.Equal("pt", Lang.Detect(new System.Globalization.CultureInfo("pt-BR")));
        Assert.Equal("en", Lang.Detect(new System.Globalization.CultureInfo("ko-KR")));
    }

    [Fact]
    public void Switching_language_changes_texts_and_unknown_code_means_english()
    {
        Ui.Run(() => { Lang.Current.Set("de"); return 0; }); // windows from visual tests listen on the UI thread
        Assert.Equal("Immer", Lang.Current["Show_Always"]);
        Ui.Run(() => { Lang.Current.Set("xx"); return 0; });
        Assert.Equal("Always", Lang.Current["Show_Always"]);
        Assert.Equal("In game: cs2, 144 FPS", Lang.Get("Status_InGame", "cs2", 144));
    }
}

public class LogTests
{
    [Fact]
    public void Error_appends_exception_with_stack_and_never_throws()
    {
        Log.Path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".log");
        try { throw new InvalidOperationException("boom"); }
        catch (Exception ex)
        {
            Log.Error(ex, "test");
            var text = File.ReadAllText(Log.Path);
            Assert.Contains("boom", text);
            Assert.Contains(nameof(Error_appends_exception_with_stack_and_never_throws), text); // stack trace kept
        }
        File.Delete(Log.Path);
    }

    [Fact] // here, not in PawnIoTests: tests that set Log.Path must not run in parallel
    public void Unknown_pawnio_version_is_written_to_the_log()
    {
        Log.Path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".log");
        Assert.Equal(PawnIoState.Unknown, PawnIo.Current(() => new(true, null, true, () => null)).State);
        Assert.Contains("PawnIO", File.ReadAllText(Log.Path));
        File.Delete(Log.Path);
        PawnIo.Current(() => new(true, "2.2.0", true, () => null));
        Assert.False(File.Exists(Log.Path)); // a readable version logs nothing
    }

    [Theory] // here, not in FpsSourceTests: tests that set Log.Path must not run in parallel
    [InlineData("ProcessID")]
    [InlineData("MsBetweenPresents")]
    [InlineData("CPUStartTimeInMs")]
    public void Missing_presentmon_column_is_logged_once_and_fps_stays_blank(string column)
    {
        Log.Path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".log");
        var header = "Application,ProcessID,SwapChainAddress,PresentRuntime,SyncInterval,PresentFlags,AllowsTearing,PresentMode,"
            + "TimeInMs,MsBetweenSimulationStart,MsBetweenPresents,MsBetweenDisplayChange,MsInPresentAPI,MsRenderPresentLatency,"
            + "MsUntilDisplayed,CPUStartTimeInMs";
        header = header.Replace(column, "Other");
        var f = new FpsSource();
        f.OnLine(header, 0);
        for (int k = 0; k < 10; k++) f.OnLine($"game.exe,42,0x1,DXGI,0,0,1,Hardware: Independent Flip,0,NA,10,10,0.04,0.5,0.5,{k * 10}", 100);

        Assert.True(f.HeaderSeen);
        Assert.Contains(column == "CPUStartTimeInMs" ? "CPUStartTime" : column, f.MissingColumns);
        Assert.Null(f.Get(42, 100)); // FPS shows "--"
        var log = File.ReadAllText(Log.Path);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(log, @" PresentMon \|"));
        Assert.Contains("Header: " + header[..200] + Environment.NewLine, log); // first 200 characters, one line
        File.Delete(Log.Path);
    }

    [Fact]
    public void Same_error_is_reported_once_per_session()
    {
        var n = new ErrorNotifier();
        Assert.True(n.IsNew(new InvalidOperationException("boom")));
        Assert.False(n.IsNew(new InvalidOperationException("boom"))); // repeats every tick: no second balloon
        Assert.True(n.IsNew(new InvalidOperationException("other")));
        Assert.True(n.IsNew(new ArgumentException("boom")));
    }
}

public class AutostartTests
{
    [Fact]
    public void Task_xml_is_valid_escaped_and_never_times_out()
    {
        var xml = Autostart.TaskXml(@"C:\Games & Tools\PeekFPS.exe", @"PC\kavci");
        var doc = System.Xml.Linq.XDocument.Parse(xml); // throws if the path broke the XML
        var ns = doc.Root!.Name.Namespace;
        Assert.Equal(@"C:\Games & Tools\PeekFPS.exe", doc.Descendants(ns + "Command").Single().Value);
        Assert.Equal("--tray", doc.Descendants(ns + "Arguments").Single().Value);
        Assert.Equal("PT0S", doc.Descendants(ns + "ExecutionTimeLimit").Single().Value);
        Assert.Equal("false", doc.Descendants(ns + "DisallowStartIfOnBatteries").Single().Value);
    }

    [Fact]
    public void Task_has_no_trigger_of_its_own_and_runs_on_demand()
    {
        var doc = System.Xml.Linq.XDocument.Parse(Autostart.TaskXml(@"C:\PeekFPS\PeekFPS.exe", @"PC\kavci"));
        var ns = doc.Root!.Name.Namespace;
        Assert.Empty(doc.Descendants(ns + "LogonTrigger")); // the launcher in the Run key starts it, Task Manager can disable that
        Assert.Empty(doc.Descendants(ns + "Triggers"));
        Assert.Equal("true", doc.Descendants(ns + "AllowStartOnDemand").Single().Value);
        Assert.Equal("HighestAvailable", doc.Descendants(ns + "RunLevel").Single().Value);
    }

    [Fact]
    public void Task_manager_disabled_mark_is_an_odd_first_byte()
    {
        Assert.False(Autostart.Disabled(null));
        Assert.False(Autostart.Disabled([]));
        Assert.False(Autostart.Disabled([2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]));
        Assert.True(Autostart.Disabled([3, 0, 0, 0, 0x10, 0x20, 0x30, 0x40, 1, 2, 3, 4]));
        Assert.False(Autostart.Disabled([6, 0, 0, 0]));
        Assert.True(Autostart.Disabled([7, 0, 0, 0]));
    }

    [Fact]
    public void Command_is_read_back_from_the_task_xml()
    {
        Assert.Equal(@"C:\Games & Tools\PeekFPS.exe", Autostart.CommandOf(Autostart.TaskXml(@"C:\Games & Tools\PeekFPS.exe", @"PC\kavci")));
        Assert.Equal("", Autostart.CommandOf("not xml"));
    }

    [Fact]
    public void Only_a_task_whose_exe_is_gone_is_taken_over()
    {
        var exe = Path.GetTempFileName();
        try
        {
            Assert.False(Autostart.Stale(null));  // no task: start with Windows is off
            Assert.False(Autostart.Stale(exe));   // another copy's task, e.g. the installed app while a test build runs
            Assert.True(Autostart.Stale(exe + ".moved"));
            Assert.True(Autostart.Stale(""));     // unreadable command
        }
        finally { File.Delete(exe); }
    }
}

public class MigrationTests
{
    static string TempDir() => Path.Combine(Path.GetTempPath(), "migration-" + Guid.NewGuid());

    [Fact]
    public void Old_app_data_moves_to_the_new_folder_and_the_old_one_is_gone()
    {
        string root = TempDir(), oldDir = Path.Combine(root, "FPSMonitor"), newDir = Path.Combine(root, "PeekFPS");
        Directory.CreateDirectory(oldDir);
        File.WriteAllText(Path.Combine(oldDir, "settings.json"), """{ "FontSize": 20 }""");
        File.WriteAllText(Path.Combine(oldDir, "error.log"), "old error");
        try
        {
            Migration.MoveData(oldDir, newDir);
            Assert.False(Directory.Exists(oldDir));
            Assert.Equal("""{ "FontSize": 20 }""", File.ReadAllText(Path.Combine(newDir, "settings.json")));
            Assert.Equal("old error", File.ReadAllText(Path.Combine(newDir, "error.log")));
            Migration.MoveData(oldDir, newDir); // second start: nothing left to move
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void A_file_already_in_the_new_folder_is_kept()
    {
        string root = TempDir(), oldDir = Path.Combine(root, "FPSMonitor"), newDir = Path.Combine(root, "PeekFPS");
        Directory.CreateDirectory(oldDir);
        Directory.CreateDirectory(newDir);
        File.WriteAllText(Path.Combine(oldDir, "error.log"), "old");
        File.WriteAllText(Path.Combine(oldDir, "settings.json"), "{}");
        File.WriteAllText(Path.Combine(newDir, "error.log"), "new");
        try
        {
            Migration.MoveData(oldDir, newDir);
            Assert.Equal("new", File.ReadAllText(Path.Combine(newDir, "error.log")));
            Assert.True(File.Exists(Path.Combine(newDir, "settings.json")));
            Assert.False(Directory.Exists(oldDir));
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    [Fact]
    public void Old_task_whose_exe_the_update_deleted_is_moved_and_old_sessions_are_stopped()
    {
        int moved = 0;
        var stopped = new List<string>();
        var deletedExe = Path.Combine(TempDir(), "FPSMonitor.exe");
        Migration.Run(TempDir(), TempDir(), () => deletedExe, () => moved++, stopped.Add);
        Assert.Equal(1, moved);
        Assert.Equal(["FPSMonitor", "FPSMonitorSelfTest"], stopped);
    }

    [Fact]
    public void Old_task_of_an_exe_that_still_exists_is_left_alone()
    {
        // e.g. FPSMonitor 1.5.0 still installed while a test build or a portable PeekFPS starts
        var exe = Path.GetTempFileName();
        try
        {
            int moved = 0;
            Migration.Run(TempDir(), TempDir(), () => exe, () => moved++, _ => { });
            Assert.Equal(0, moved);
        }
        finally { File.Delete(exe); }
    }

    [Fact]
    public void Without_an_old_task_nothing_is_created()
    {
        int moved = 0;
        Migration.Run(TempDir(), TempDir(), () => null, () => moved++, _ => { });
        Assert.Equal(0, moved);
    }
}

public class SelfTestTests
{
    [Fact]
    public void Self_test_runs_every_check_and_writes_a_report()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".txt");
        int failed = SelfTest.Run(path, presentMonSeconds: 1); // PresentMon passes only as admin (CI runners are, a local run usually not); the count check below holds either way
        var report = File.ReadAllText(path);
        File.Delete(path);

        foreach (var name in new[] { "Ayar dosyası", "PresentMon", "PresentMon işe atandı", "Kısayol", "Zamanlanmış görev XML", "PawnIO sürücüsü", "RAM" })
            Assert.Contains(name, report);
        Assert.Contains("Sonuç:", report);
        Assert.Equal(System.Text.RegularExpressions.Regex.Matches(report, "^KALDI", System.Text.RegularExpressions.RegexOptions.Multiline).Count, failed);
        Assert.Contains("GEÇTİ   ", report); // RAM and the task XML never need admin
        Assert.Matches("GEÇTİ +PresentMon işe atandı", report); // a Job Object needs no admin
    }

    [Fact]
    public void Report_labels_every_result()
    {
        var text = SelfTest.Format([new("A", SelfTest.Result.Pass, "ok"), new("B", SelfTest.Result.Fail, "x"), new("C", SelfTest.Result.Skip, "y")], admin: false);
        Assert.Contains("GEÇTİ    A", text);
        Assert.Contains("KALDI    B", text);
        Assert.Contains("ATLANDI  C", text);
        Assert.Contains("Sonuç: 1 geçti, 1 kaldı, 1 atlandı", text);
    }
}

public class FpsProbeTests
{
    [Fact]
    public void Report_gives_the_dash_rate_and_the_average_of_shown_values()
    {
        var text = FpsProbe.Format("game", 42, [60, null, 120, 60], @"C:\x\fpsprobe.png", 41.25);
        Assert.Contains("Süreç: game (pid 42)", text);
        Assert.Contains("\"--\" oranı: %25 (1/4 sn), saniyeler: 2", text);
        Assert.Contains("Ortalama FPS: 80.0", text);
        Assert.Contains("1% low (son 30 sn): 41.3", text);
        Assert.Contains("1% low (son 30 sn): —", FpsProbe.Format("game", 42, [60], null));
        Assert.Contains(@"Ekran görüntüsü (3. sn): C:\x\fpsprobe.png", text);
    }

    [Fact]
    public void Arrivals_group_rows_into_bursts_around_a_dash()
    {
        var text = FpsProbe.Arrivals([(1, 100, 1000), (2, 5, 1010), (1, 110, 1020), (1, 2000, 2500), (1, 9, 9000)], pid: 1, second: 7, at: 2000);
        Assert.Contains("7. sn \"--\"", text);
        Assert.Contains("-1000 ms: 3/2, 100.0–110.0", text);
        Assert.Contains("+500 ms: 1/1, 2000.0–2000.0", text);
        Assert.DoesNotContain("+7000", text); // outside the window
    }

    [Fact]
    public void Report_says_when_no_game_came_to_the_front()
    {
        Assert.Contains("oyun bulunamadı", FpsProbe.Format(null, 0, [], null));
    }
}

public class OverlayLookTests
{
    [Fact]
    public void Background_opacity_percent_maps_to_alpha_and_is_clamped()
    {
        byte A(int p) => ((System.Windows.Media.SolidColorBrush)OverlayWindow.BackgroundBrush(p)).Color.A;
        Assert.Equal(0, A(0));
        Assert.Equal(178, A(70));  // default, close to the old fixed #B4 (180) panel
        Assert.Equal(255, A(100));
        Assert.Equal(255, A(150));
        Assert.Equal(0, A(-5));
    }
}

public class GameDetectorTests
{
    [Fact]
    public void Rendering_app_is_a_game_unless_known_desktop_app()
    {
        Assert.True(GameDetector.IsGame("cs2", (240, 4.2)));          // windowed or fullscreen, no matter
        Assert.True(GameDetector.IsGame("javaw", (60, 16.7)));        // Minecraft Java
        Assert.False(GameDetector.IsGame("chrome", (60, 16.7)));      // video in a browser
        Assert.False(GameDetector.IsGame("peekfps", (30, 33)));       // our own settings window, case-insensitive
        Assert.False(GameDetector.IsGame("cs2", (5, 200)));           // barely drawing
        Assert.False(GameDetector.IsGame("cs2", null));               // not drawing at all
    }
}

public class PresentMonWatchTests
{
    [Fact]
    public void Lost_events_line_gives_count_and_frame_rows()
    {
        var w = new PresentMonWatch();
        Assert.Equal("PresentMon: 1234 ETW events were lost (frame rows: 567)", w.OnStderr("warning: 1234 ETW events were lost.", 567, 0));
    }

    [Theory]
    [InlineData("warning: 3 ETW buffers were lost.")]
    [InlineData("warning: a trace session named \"PeekFPS\" is already running and it will be stopped.")]
    [InlineData("")]
    public void Other_stderr_lines_are_ignored(string line) => Assert.Null(new PresentMonWatch().OnStderr(line, 0, 0));

    [Fact]
    public void Lost_events_are_logged_at_most_once_a_minute()
    {
        var w = new PresentMonWatch();
        const string line = "warning: 5 ETW events were lost.";
        Assert.NotNull(w.OnStderr(line, 0, 1_000));
        Assert.Null(w.OnStderr(line, 0, 60_999));
        Assert.NotNull(w.OnStderr(line, 0, 61_000));
    }

    [Fact]
    public void Game_in_front_with_no_rows_for_10_s_is_logged()
    {
        var w = new PresentMonWatch();
        var header = new DateTime(2026, 12, 9, 8, 1, 2);
        Assert.Null(w.OnTick(true, "cs2", lastRow: 0, header, now: 0));
        Assert.Null(w.OnTick(true, "cs2", lastRow: 0, header, now: 9_999));
        Assert.Equal("PresentMon kare vermiyor: 10 sn kare satırı yok, öndeki süreç: cs2, son başlık: 08:01:02",
            w.OnTick(true, "cs2", lastRow: 0, header, now: 10_000));
    }

    [Fact]
    public void Silence_counts_from_when_the_game_came_to_front()
    {
        var w = new PresentMonWatch();
        Assert.Null(w.OnTick(false, "explorer", lastRow: 0, null, now: 50_000)); // desktop idle, nothing drawing
        Assert.Null(w.OnTick(true, "cs2", lastRow: 0, null, now: 51_000));       // alt-tab into the game
        Assert.Null(w.OnTick(true, "cs2", lastRow: 0, null, now: 60_999));
        Assert.Contains("son başlık: yok", w.OnTick(true, "cs2", lastRow: 0, null, now: 61_000));
    }

    [Fact]
    public void Rows_arriving_keep_it_quiet()
    {
        var w = new PresentMonWatch();
        for (long t = 0; t <= 60_000; t += 250) Assert.Null(w.OnTick(true, "cs2", lastRow: t - 900, null, t));
    }

    [Fact]
    public void Stall_is_logged_at_most_once_in_10_minutes()
    {
        var w = new PresentMonWatch();
        Assert.Null(w.OnTick(true, "cs2", 0, null, 0));
        Assert.NotNull(w.OnTick(true, "cs2", 0, null, 10_000));
        Assert.Null(w.OnTick(true, "cs2", 0, null, 10_250));
        Assert.Null(w.OnTick(false, "explorer", 0, null, 20_000));
        Assert.Null(w.OnTick(true, "cs2", 0, null, 30_000));
        Assert.Null(w.OnTick(true, "cs2", 0, null, 609_999)); // a new stall inside the 10 minutes stays quiet
        Assert.NotNull(w.OnTick(true, "cs2", 0, null, 610_000));
    }

    [Fact]
    public void Gpu_busy_with_no_rows_for_30_s_is_logged_without_a_known_game()
    {
        var w = new PresentMonWatch();
        var header = new DateTime(2026, 12, 9, 8, 1, 2);
        for (long t = 0; t < 30_000; t += 250) Assert.Null(w.OnGpuTick(true, 85, "unknown", lastRow: 0, header, t));
        Assert.Equal("PresentMon kare vermiyor (GPU yükte): 30 sn kare satırı yok, GPU %85, öndeki süreç: unknown, son başlık: 08:01:02",
            w.OnGpuTick(true, 85, "unknown", lastRow: 0, header, 30_000));
    }

    [Theory]
    [InlineData(30f)]  // not above 30 %
    [InlineData(null)] // no reading
    public void Gpu_dip_restarts_the_30_s(float? dip)
    {
        var w = new PresentMonWatch();
        Assert.Null(w.OnGpuTick(true, 90, "x", 0, null, 0));
        Assert.Null(w.OnGpuTick(true, dip, "x", 0, null, 20_000));
        Assert.Null(w.OnGpuTick(true, 90, "x", 0, null, 21_000));
        Assert.Null(w.OnGpuTick(true, 90, "x", 0, null, 50_999));
        Assert.NotNull(w.OnGpuTick(true, 90, "x", 0, null, 51_000));
    }

    [Fact]
    public void Gpu_busy_with_rows_arriving_or_locked_screen_stays_quiet()
    {
        var w = new PresentMonWatch();
        for (long t = 0; t <= 60_000; t += 250) Assert.Null(w.OnGpuTick(true, 99, "x", lastRow: t - 900, null, t));
        var locked = new PresentMonWatch(); // watching = false while the screen is locked
        for (long t = 0; t <= 60_000; t += 250) Assert.Null(locked.OnGpuTick(false, 99, "LockApp", lastRow: 0, null, t));
    }

    [Fact]
    public void Gpu_and_game_stall_lines_share_the_10_minute_limit()
    {
        var w = new PresentMonWatch();
        Assert.Null(w.OnTick(true, "cs2", 0, null, 0));
        Assert.Null(w.OnGpuTick(true, 90, "cs2", 0, null, 0));
        Assert.NotNull(w.OnTick(true, "cs2", 0, null, 10_000));
        Assert.Null(w.OnGpuTick(true, 90, "cs2", 0, null, 30_000)); // same outage, already logged
        Assert.NotNull(w.OnGpuTick(true, 90, "cs2", 0, null, 610_000));
    }
}

public class PawnIoTests
{
    static PawnIoProbe Probe(bool key, string? display, bool service, string? file = null, Action? fileRead = null) =>
        new(key, display, service, () => { fileRead?.Invoke(); return file; });

    [Theory]
    [InlineData("2.1.0", true)]
    [InlineData("2.1.0.0", true)]
    [InlineData("2.1", true)]
    [InlineData("2.2.0.0", true)]
    [InlineData("10.0", true)]
    [InlineData("2.0.9", false)]
    [InlineData("2.0.10.3", false)]
    [InlineData("1.9", false)]
    public void Version_is_compared_as_major_minor_build(string version, bool current) =>
        Assert.Equal(current, PawnIo.Parse(version) >= PawnIo.Minimum);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("beta")]
    public void Unreadable_version_parses_to_null(string? version) => Assert.Null(PawnIo.Parse(version));

    [Fact]
    public void Not_installed_when_neither_uninstall_key_nor_service_exists()
    {
        var st = PawnIo.Detect(Probe(false, null, false, "2.2.0"));
        Assert.Equal(PawnIoState.NotInstalled, st.State);
        Assert.Equal(PawnIoState.NotInstalled, PawnIo.Offer(st.State, cpuTempMissing: true));  // install prompt as before
        Assert.Null(PawnIo.Offer(st.State, cpuTempMissing: false));
    }

    [Fact]
    public void Current_version_shows_no_prompt_even_without_cpu_temperature()
    {
        bool fileRead = false;
        var st = PawnIo.Detect(Probe(true, "2.2.0.0", true, "1.0", () => fileRead = true));
        Assert.Equal((PawnIoState.UpToDate, new Version(2, 2, 0), "Uninstall DisplayVersion"), (st.State, st.Version, st.Source));
        Assert.False(fileRead); // DisplayVersion wins; the driver file is not even opened
        Assert.Null(PawnIo.Offer(st.State, cpuTempMissing: true));
    }

    [Fact]
    public void Old_version_offers_an_update()
    {
        var st = PawnIo.Detect(Probe(true, "2.0.1", true));
        Assert.Equal(PawnIoState.Outdated, st.State);
        Assert.Equal(PawnIoState.Outdated, PawnIo.Offer(st.State, cpuTempMissing: false));
        Assert.Equal(PawnIoState.Outdated, PawnIo.Offer(st.State, cpuTempMissing: true));
    }

    [Fact]
    public void Driver_file_version_is_used_when_display_version_is_missing()
    {
        var st = PawnIo.Detect(Probe(false, null, true, "2.0.0"));
        Assert.Equal((PawnIoState.Outdated, "PawnIO.sys"), (st.State, st.Source));
        Assert.Equal(PawnIoState.UpToDate, PawnIo.Detect(Probe(true, "garbage", true, "2.1.0")).State);
    }

    [Fact]
    public void Unknown_version_shows_nothing()
    {
        Assert.Equal(PawnIoState.Unknown, PawnIo.Detect(Probe(true, null, false)).State);   // key without version, no service
        var st = PawnIo.Detect(Probe(false, null, true, null));                               // service, driver file unreadable
        Assert.Equal(PawnIoState.Unknown, st.State);
        Assert.Null(PawnIo.Offer(st.State, cpuTempMissing: true));
    }

    [Fact]
    public void Driver_path_is_resolved_from_the_service_image_path()
    {
        var windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert.Equal(Path.Combine(windir, @"System32\DriverStore\x\PawnIO.sys"), PawnIo.DriverPath(@"\SystemRoot\System32\DriverStore\x\PawnIO.sys"));
        Assert.Equal(Path.Combine(windir, @"System32\drivers\PawnIO.sys"), PawnIo.DriverPath(@"System32\drivers\PawnIO.sys"));
        Assert.Equal(@"C:\PawnIO\PawnIO.sys", PawnIo.DriverPath(@"\??\C:\PawnIO\PawnIO.sys"));
        Assert.Null(PawnIo.DriverPath(null));
    }

    [Theory]
    [InlineData(0, PawnIoResult.Ok)]
    [InlineData(-1978334967, PawnIoResult.RestartNeeded)] // 0x8A150109 INSTALL_REBOOT_REQUIRED_TO_FINISH
    [InlineData(-1978334965, PawnIoResult.RestartNeeded)] // 0x8A15010B INSTALL_REBOOT_INITIATED: the PC restarts to finish
    [InlineData(-1978334966, PawnIoResult.Failed)]        // 0x8A15010A INSTALL_REBOOT_REQUIRED_FOR_INSTALL: nothing installed
    [InlineData(1, PawnIoResult.Failed)]
    [InlineData(-1, PawnIoResult.Failed)]                 // winget missing
    public void Winget_exit_code_is_classified(int code, PawnIoResult expected) => Assert.Equal(expected, PawnIo.Result(code));

    [Theory]
    [InlineData(0, PawnIoResult.Ok)]
    [InlineData(-1978334967, PawnIoResult.RestartNeeded)]
    [InlineData(1, PawnIoResult.Failed)]
    public void Update_closes_sensors_before_winget_and_reopens_them_after(int code, PawnIoResult expected)
    {
        var log = new List<string>();
        var r = PawnIo.Update(() => log.Add("close"), () => { log.Add("winget"); return code; }, () => log.Add("reopen"));
        Assert.Equal(["close", "winget", "reopen"], log);
        Assert.Equal(expected, r);
    }
}
