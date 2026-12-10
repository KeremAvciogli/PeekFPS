using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace FPSMonitor;

public partial class App : Application
{
    const int HotkeyId = 1;
    const uint MOD_NOREPEAT = 0x4000;
    // Still the old name: the installer (AppMutex) and versions named FPSMonitor find a running app by it.
    const string InstanceName = "FPSMonitor.SingleInstance";

    Mutex? mutex;
    Settings s = new();
    HardwareSource? hw;
    readonly FpsSource fps = new();
    OverlayWindow? overlay;
    MainWindow? main;
    Splash? splash;  // the opening animation, until the settings window takes its place
    Task? loading;   // sensors and PresentMon starting in the background
    WinForms.NotifyIcon? tray;
    string? fpsError;   // exception text; shown translated through Warn_FpsFailed
    string? busyHotkey; // a hotkey that could not be registered, shown in the warning
    PawnIoState pawnIo; // read at startup and after an install or update, not every tick
    Action? menuTexts;
    WinForms.ToolStripMenuItem? toggleItem; // ticked while the choice is not Never
    readonly ErrorNotifier errors = new();
    readonly Alerts alerts = new(); // keeps warning state between ticks
    int gamePid, namePid = -1;
    string name = "";

    // Sensors are read on a background thread (one LHM update takes ~100 ms) so the UI never stalls.
    record Readings(HardwareSource.Snapshot Snap, List<(string, string)> Extras);
    static readonly Readings NoReadings = new(new(null, null, null, null, null, null, null, null), []);
    readonly object hwLock = new();
    volatile Readings? latest;
    volatile bool sensorsWanted = true;
    volatile bool stallProbe;  // PresentMon silent: read sensors every 5 s for the "no frames under GPU load" log
    volatile bool locked;      // screen locked: nothing can be measured

    public bool Quitting { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        // Diagnostics only: no window, no tray icon, no single-instance lock; exit code = failed checks.
        if (e.Args.Contains("--selftest")) { Shutdown(SelfTest.Run()); return; }
        if (e.Args.Contains("--migrate")) { Migration.Run(); Shutdown(); return; } // run by the installer
        int auto = Array.IndexOf(e.Args, "--autostart"); // --autostart on|off, run by the installer
        if (auto >= 0) { Shutdown(Autostart.Run(auto + 1 < e.Args.Length ? e.Args[auto + 1] : null)); return; }
        int probe = Array.IndexOf(e.Args, "--fpsprobe"); // --fpsprobe <seconds>, default 60
        if (probe >= 0)
        {
            int seconds = probe + 1 < e.Args.Length && int.TryParse(e.Args[probe + 1], out int n) && n > 0 ? n : 60;
            Shutdown(FpsProbe.Run(seconds));
            return;
        }

        mutex = new Mutex(true, InstanceName, out bool first);
        var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Show");
        var quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Quit");
        // --quit: close a running PeekFPS the same way as the tray's Exit (for scripts); never starts one.
        if (e.Args.Contains("--quit")) { if (!first) quitSignal.Set(); Shutdown(); return; }
        if (!first) { showSignal.Set(); Shutdown(); return; } // already running: bring its window up instead

        DispatcherUnhandledException += (_, ex) =>
        {
            ex.Handled = true; // keep running; one bad tick should not kill the overlay
            Log.Error(ex.Exception, "UI");
            // No modal dialog: it would steal focus from the game and reappear every tick.
            if (tray == null || !errors.IsNew(ex.Exception)) return;
            var msg = ex.Exception.Message;
            if (msg.Length > 120) msg = msg[..120] + "…"; // balloon text is limited to 255 characters
            tray.ShowBalloonTip(10000, Lang.Current["Err_Title"], $"{msg}\n{Lang.Current["Err_Saved"]} {Log.Path}",
                WinForms.ToolTipIcon.Warning);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log.Error((Exception)ex.ExceptionObject, "crash");
        TaskScheduler.UnobservedTaskException += (_, ex) => { Log.Error(ex.Exception, "task"); ex.SetObserved(); };
        if (Splash.Wanted(e.Args, first)) splash = new Splash(() => Dispatcher.BeginInvoke(SplashDone));
        Migration.Run(); // before the settings are read and the startup task is checked
        s = Settings.Load();
        Lang.Current.Set(s.Language ?? Lang.Detect());
        pawnIo = PawnIo.Current().State;
        loading = Task.WhenAll(Task.Run(() => SetHardware(OpenHardware())), Task.Run(() =>
        {
            try { fps.Start(); }
            catch (Exception ex) { fpsError = ex.Message; Log.Error(ex, "PresentMon"); }
        }));
        new Thread(SensorLoop) { IsBackground = true, Name = "sensors" }.Start();
        overlay = new OverlayWindow();
        if (Autostart.Stale(Autostart.Command())) try { Autostart.Set(true); } catch { } // the exe was moved: point the task here
        main = new MainWindow(s, this);
        if (splash != null) PlaceMain(splash.WorkArea); // creates it, still hidden, so it opens at once when the splash ends

        var menu = new WinForms.ContextMenuStrip();
        var open = menu.Items.Add("", null, (_, _) => ShowMain());
        var toggle = toggleItem = (WinForms.ToolStripMenuItem)menu.Items.Add("", null, (_, _) => Toggle());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        var exit = menu.Items.Add("", null, (_, _) => Quit());
        void MenuTexts() =>
            (open.Text, toggle.Text, exit.Text) = (Lang.Current["Tray_Open"], Lang.Get("Tray_Toggle", s.Hotkey), Lang.Current["Tray_Exit"]);
        MenuTexts();
        menuTexts = MenuTexts;
        Lang.Current.Changed += MenuTexts;
        tray = new WinForms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico")).Stream,
                WinForms.SystemInformation.SmallIconSize),
            Text = "PeekFPS",
            Visible = true,
            ContextMenuStrip = menu,
        };
        tray.MouseDoubleClick += (_, _) => ShowMain();

        Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;
        HwndSource.FromHwnd(overlay.Hwnd).AddHook(WndProc);
        if (!RegisterHotkey(s.GetHotkey())) busyHotkey = s.Hotkey;

        new Thread(() => { while (showSignal.WaitOne()) Dispatcher.BeginInvoke(() => ShowMain()); }) { IsBackground = true }.Start();
        new Thread(() => { if (quitSignal.WaitOne()) Dispatcher.BeginInvoke(Quit); }) { IsBackground = true }.Start();
        new DispatcherTimer(TimeSpan.FromMilliseconds(250), DispatcherPriority.Normal, (_, _) => Tick(), Dispatcher).Start();
        loading.ContinueWith(_ => Dispatcher.BeginInvoke(Loaded));
        // The splash opens the settings window. Without one (--tray: started with Windows) the app stays silent in the tray.
    }

    /// <summary>The sensors are open and PresentMon has started (or failed: it is tried again every 10 s).</summary>
    void Loaded()
    {
        new DispatcherTimer(TimeSpan.FromSeconds(10), DispatcherPriority.Background, (_, _) =>
        {
            try { fps.EnsureRunning(); fpsError = null; }
            catch (Exception ex) { fpsError = ex.Message; }
        }, Dispatcher).Start();
        splash?.Loaded();
        if (main!.IsVisible && s.Advanced) LoadSensors(); // opened before the sensors were: its list is empty
    }

    /// <summary>Centres the settings window on the splash's screen.</summary>
    void PlaceMain(Native.RECT work)
    {
        var hwnd = new WindowInteropHelper(main!).EnsureHandle();
        main!.WindowStartupLocation = WindowStartupLocation.Manual; // CenterScreen would move it to the mouse's screen in Show()
        // Twice: on a screen with another DPI the window changes size.
        for (int i = 0; i < 2; i++)
        {
            var r = Native.WindowRect(hwnd);
            var (x, y) = FPSMonitor.MainWindow.Recenter(work, r.Right - r.Left, r.Bottom - r.Top, work);
            Native.MoveBy(hwnd, x - r.Left, y - r.Top);
        }
    }

    void SplashDone()
    {
        var over = splash;
        splash = null;
        try
        {
            ShowMain(() => over?.Close()); // once the window covers it
            if (over != null) PlaceMain(over.WorkArea); // again: Show() gave it its final height; still invisible here
        }
        catch { over?.Close(); throw; }
    }

    void OnSessionSwitch(object? sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock) locked = true;
        else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock) locked = false;
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        Quitting = true; // let the settings window close instead of hiding, so Windows can log off
        base.OnSessionEnding(e);
    }

    void Tick()
    {
        var fg = Native.Foreground();
        var fgFps = fps.Get(fg.Pid);
        string process = ProcessName(fg.Pid);
        // Once detected, a game stays a game while it is in front, even if a loading screen stops drawing.
        if (GameDetector.IsGame(process, fgFps)) gamePid = fg.Pid;
        bool game = fg.Pid != 0 && fg.Pid == gamePid;
        stallProbe = fps.WatchStall(game, process, locked, latest?.Snap.GpuLoad);
        bool show = s.Show switch { ShowMode.Always => true, ShowMode.Never => false, _ => game };
        if (toggleItem != null) toggleItem.Checked = s.Show != ShowMode.Never;
        bool ui = main!.IsVisible;
        sensorsWanted = show || ui || splash != null; // no sensor polling while nothing is on screen (or about to be)
        if (!show) overlay!.Hide();
        if (!show && !ui) return;

        var r0 = latest ?? NoReadings;
        var low = s.OnePercentLow ? fps.OnePercentLow(fg.Pid) : null;
        alerts.Update(s, r0.Snap, low?.Avg, low?.Low);
        var lines = OverlayWindow.Lines(s, r0.Snap, fgFps, r0.Extras, low?.Low, alerts);
        if (ui) main.Update(lines, Status(game, fg.Pid, fgFps, show), Warning(r0.Snap), PawnIoOffer(r0.Snap));
        if (!show) return;

        overlay!.Render(lines, s);
        overlay.Show();
        var area = game ? Native.ClientRect(fg.Hwnd) : Native.MonitorOf(overlay.Hwnd, workArea: true);
        var r = Native.WindowRect(overlay.Hwnd);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        var (x, y) = Settings.Place(s.X, s.Y, area, w, h, s.Free == true);
        overlay.SetEdges(x, y, w, h, area);
        Native.PlaceTopmost(overlay.Hwnd, x, y);
    }

    void SensorLoop()
    {
        long probed = 0;
        while (true)
        {
            long now = Environment.TickCount64;
            bool probe = stallProbe && now - probed >= 5_000;
            if (sensorsWanted || probe)
            {
                probed = now;
                try
                {
                    lock (hwLock)
                    {
                        if (hw != null) // null while a PawnIO update runs, if reopening failed, and after exit
                        {
                            hw.Update(latest?.Snap.GpuId, s.Advanced ? s.AdvancedSensors : []);
                            latest = new Readings(hw.Read(), Extras());
                        }
                    }
                }
                catch (Exception ex) { Log.Error(ex, "sensors"); }
            }
            Thread.Sleep(sensorsWanted ? 500 : 250);
        }
    }

    /// <summary>Re-renders overlay and preview right away; called after every settings change.</summary>
    public void Refresh() { if (main != null) Tick(); } // ignored before startup has finished

    string Status(bool game, int pid, (double Fps, double Ms)? f, bool shown)
    {
        if (game) return f is { } v ? Lang.Get("Status_InGame", ProcessName(pid), v.Fps.ToString("0")) : Lang.Get("Status_InGameNoFps", ProcessName(pid));
        if (shown) return Lang.Current["Status_Shown"];
        return Lang.Current[s.Show == ShowMode.Never ? "Status_Off" : "Status_Waiting"];
    }

    PawnIoState? PawnIoOffer(HardwareSource.Snapshot snap) =>
        PawnIo.Offer(pawnIo, s.CpuTemp && latest != null && snap.CpuTemp == null);

    string? Warning(HardwareSource.Snapshot snap) =>
        fpsError != null ? Lang.Get("Warn_FpsFailed", fpsError)
        : busyHotkey != null ? Lang.Get("Warn_Hotkey", busyHotkey)
        : PawnIoOffer(snap) switch
        {
            PawnIoState.NotInstalled => Lang.Current["Warn_PawnIo"],
            PawnIoState.Outdated => Lang.Current["Warn_PawnIoOld"],
            _ => null,
        };

    /// <summary>
    /// Installs (or, for a version older than 2.1.0, upgrades) the PawnIO driver with winget,
    /// then reopens the sensors so CPU temperature appears without a restart.
    /// </summary>
    public void InstallPawnIo(bool update, Action<PawnIoResult> done)
    {
        Task.Run(() => update
            ? PawnIo.Update(() => SetHardware(null), () => Winget("upgrade"), () => SetHardware(OpenHardware()))
            : PawnIo.Result(Winget("install"))
        ).ContinueWith(t =>
        {
            pawnIo = PawnIo.Current().State;
            if (!update) SetHardware(OpenHardware());
            if (t.Result == PawnIoResult.Failed) Process.Start(new ProcessStartInfo("https://pawnio.eu") { UseShellExecute = true });
            done(t.Result);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    static int Winget(string verb)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("winget",
                $"{verb} namazso.PawnIO -e --silent --accept-package-agreements --accept-source-agreements")
            { UseShellExecute = false, CreateNoWindow = true })!;
            p.WaitForExit();
            return p.ExitCode;
        }
        catch { return -1; } // winget missing
    }

    /// <summary>Reopens the sensors after winget; null (sensors stay empty, error in error.log) instead of throwing,
    /// so the PawnIO button is always enabled again.</summary>
    static HardwareSource? OpenHardware()
    {
        try { return new HardwareSource(); }
        catch (Exception ex) { Log.Error(ex, "Sensors"); return null; }
    }

    /// <summary>Swaps the sensor source; sensors show empty until the next read (or while it is null).</summary>
    void SetHardware(HardwareSource? next)
    {
        lock (hwLock)
        {
            hw?.Dispose();
            hw = next;
            latest = null;
        }
    }

    string ProcessName(int pid)
    {
        if (pid == namePid) return name; // called every tick; avoid reopening the process
        namePid = pid;
        try { using var p = Process.GetProcessById(pid); return name = p.ProcessName; }
        catch { return name = ""; }
    }

    // Runs on the sensor thread inside hwLock.
    List<(string, string)> Extras() => !s.Advanced ? [] :
        hw!.Sensors.Where(x => s.AdvancedSensors.Contains(x.Identifier.ToString()))
                   .Select(x => (x.Name, SensorsPanel.Format(x))).ToList();

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && wParam == HotkeyId) { Toggle(); handled = true; }
        return IntPtr.Zero;
    }

    bool RegisterHotkey(Shortcut k) => Native.RegisterHotKey(overlay!.Hwnd, HotkeyId, k.Win32Mods | MOD_NOREPEAT, k.Vk);

    /// <summary>Swaps the global hotkey. If the new one is taken, warns with its name and keeps the old one.</summary>
    public void SetHotkey(Shortcut k)
    {
        var old = s.GetHotkey();
        if (k == old && busyHotkey == null) return;
        Native.UnregisterHotKey(overlay!.Hwnd, HotkeyId);
        if (RegisterHotkey(k))
        {
            s.Hotkey = k.ToString();
            s.Save();
            busyHotkey = null;
        }
        else
        {
            busyHotkey = k.ToString();
            RegisterHotkey(old);
        }
        menuTexts?.Invoke();
        Tick();
    }

    /// <summary>Hotkey and tray item: switch the "When to show it?" choice (Settings.ToggleShow), saved and shown at once.</summary>
    public void Toggle()
    {
        s.ToggleShow();
        s.Save();
        main!.ShowChoice();
        Tick();
    }

    public void ShowMain(Action? shown = null)
    {
        if (splash != null) { splash.Skip(); return; } // it opens the window when it ends
        if (s.Advanced) LoadSensors(); // fresh values each time the window opens
        main!.Appear(shown);
        if (main.WindowState == WindowState.Minimized) main.WindowState = WindowState.Normal;
        main.Activate();
        Tick();
    }

    /// <summary>Fills the Advanced mode sensor list; its values are a snapshot of this moment.</summary>
    public void LoadSensors()
    {
        lock (hwLock)
        {
            if (hw == null) return; // closed while PawnIO is being updated
            hw.Update(null, []); // full update: normal polls skip GPUs that are not shown
            main!.Sensors.Load(hw.Sensors, s);
        }
    }

    public void Quit()
    {
        Quitting = true;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (overlay != null) Native.UnregisterHotKey(overlay.Hwnd, HotkeyId);
        splash?.Close();
        tray?.Dispose();
        Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch; // static event: detach
        loading?.Wait(5000); // a PresentMon still starting would leave its ETW session behind
        fps.Dispose();
        lock (hwLock)
        {
            hw?.Dispose();
            hw = null; // the sensor thread stops reading
        }
        mutex?.Dispose();
        base.OnExit(e);
    }
}
