using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace FPSMonitor;

/// <summary>
/// The animation's one clock. Normally its time is the real time; while the app is still loading it slows down just before
/// the graph reaches 92 % and creeps on from there, at most until <see cref="MaxWait"/>. Skipping plays the way out at once.
/// </summary>
/// <param name="still">Windows' animation effects are off: the logo fades in and out, 0.6 s together.</param>
public sealed class SplashClock(bool still = false)
{
    public const double ExitStart = 4.0, End = 4.6, SkipTime = .25, StillFade = .3, MaxWait = 10;
    /// <summary>The settings window fades in over the last part of the way out.</summary>
    public const double Overlap = .2;
    const double Brake = .3, Creep = .02; // seconds over which it slows down and speeds up again; speed while waiting
    static readonly double hold = 1.55 + (3.7 - 1.55) * Math.Acos(1 - 2 * .92) / Math.PI; // SplashScene.Fill(hold) = 0.92

    double speed = 1, leaving;

    /// <summary>Time of the animation.</summary>
    public double T { get; private set; }
    /// <summary>Real time since the first frame.</summary>
    public double Real { get; private set; }
    /// <summary>The way out, 0-1.</summary>
    public double Exit => Math.Max(leaving, Math.Clamp((T - ExitStart) / (End - ExitStart), 0, 1));
    public bool Done => Exit >= 1;
    /// <summary>At most <see cref="Overlap"/> seconds left.</summary>
    public bool Ending => T >= End - Overlap || leaving >= 1 - Overlap / (still ? StillFade : SkipTime);
    /// <summary>Of the whole still logo.</summary>
    public double Opacity => still ? Math.Min(1, Real / StillFade) * (1 - leaving) : 1;

    public void Advance(double seconds, bool loaded, bool skip)
    {
        for (; seconds > 1e-9; seconds -= .01) Step(Math.Min(seconds, .01), loaded, skip); // the same path at any frame rate
    }

    void Step(double dt, bool loaded, bool skip)
    {
        Real += dt;
        loaded |= Real >= MaxWait;
        if (still)
        {
            if (skip || loaded && Real >= StillFade) leaving = Math.Min(1, leaving + dt / StillFade);
            return;
        }
        if (skip) leaving = Math.Min(1, leaving + dt / SkipTime);
        speed = loaded ? Math.Min(1, speed + dt / Brake) : Math.Min(speed, Math.Clamp((hold - T) / Brake, Creep, 1));
        T += dt * speed;
    }
}

/// <summary>
/// The opening animation's window: no frame, rounded, centred on the screen the settings window opens on. It runs on its own
/// thread, so building that window and starting the sensors and PresentMon never hold up a frame.
/// </summary>
public sealed class Splash
{
    public const string Title = "PeekFPS Splash"; // tools\release-check.ps1 finds the window by it

    static readonly string[] silent = ["--tray", "--selftest", "--fpsprobe", "--quit", "--migrate", "--autostart"];

    /// <summary>Only a normal start that becomes the running app shows it.</summary>
    /// <param name="first">No other PeekFPS is running.</param>
    public static bool Wanted(string[] args, bool first) => first && !args.Any(silent.Contains);

    /// <summary>Its size on screen, of the scene's 640 x 400: clearly smaller than the settings window that follows.</summary>
    public const double Zoom = .75;

    // Up to ~150 frames a second: a 240 Hz screen gets every second one, for half the work and the same look.
    static readonly TimeSpan MinFrame = TimeSpan.FromMilliseconds(6.5);

    readonly Action done;
    readonly IntPtr monitor = Native.CursorMonitor();
    readonly Dispatcher dispatcher;
    volatile bool loaded, skip;
    bool finished;

    /// <param name="done">Called once, on the splash's thread, when it is about to end. The window stays until <see cref="Close"/>,
    /// so the settings window can open over it.</param>
    public Splash(Action done)
    {
        this.done = done;
        Dispatcher? d = null;
        using var ready = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            d = Dispatcher.CurrentDispatcher;
            ready.Set();
            Run(d);
        }) { IsBackground = true, Name = "splash" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        ready.Wait();
        dispatcher = d!;
    }

    /// <summary>Work area of its screen, physical pixels.</summary>
    public Native.RECT WorkArea => Native.MonitorRect(monitor, workArea: true);

    /// <summary>The app is ready: the animation may finish.</summary>
    public void Loaded() => loaded = true;

    /// <summary>Plays the short way out now.</summary>
    public void Skip() => skip = true;

    public void Close() => dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);

    void Finish()
    {
        if (finished) return;
        finished = true;
        done();
    }

    void Run(Dispatcher d)
    {
        d.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            Log.Error(e.Exception, "splash");
            Finish();
        };
        try
        {
            bool still = !SystemParameters.ClientAreaAnimation;
            double scale = Native.MonitorScale(monitor) * Zoom;
            var work = WorkArea;
            int w = (int)Math.Round(SplashScene.Width * scale), h = (int)Math.Round(SplashScene.Height * scale);
            var clock = new SplashClock(still);
            var scene = new SplashScene(scale) { Opacity = clock.Opacity, Transform = new ScaleTransform(Zoom, Zoom) };
            using var window = new HwndSource(new HwndSourceParameters(Title, w, h)
            {
                PositionX = (work.Left + work.Right - w) / 2,
                PositionY = (work.Top + work.Bottom - h) / 2,
                WindowStyle = Native.WS_POPUP,
                ExtendedWindowStyle = Native.WS_EX_TOOLWINDOW,
                UsesPerPixelTransparency = true,
            }) { RootVisual = scene };
            window.AddHook(OnMessage);

            TimeSpan? last = null;
            void Frame(object? sender, EventArgs e)
            {
                var now = ((RenderingEventArgs)e).RenderingTime;
                if (now - last < MinFrame) return; // also: WPF can raise it twice for one frame
                clock.Advance((now - (last ?? now)).TotalSeconds, loaded, skip);
                last = now;
                scene.Opacity = clock.Opacity;
                scene.Update(still ? 3.7 : clock.T, clock.Real, still ? 0 : clock.Exit, logoOnly: still);
                if (clock.Ending) Finish();
                if (clock.Done) CompositionTarget.Rendering -= Frame;
            }
            CompositionTarget.Rendering += Frame;
            Native.ShowInFront(window.Handle);
            Dispatcher.Run();
            CompositionTarget.Rendering -= Frame;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "splash");
            Finish(); // the settings window opens all the same
        }
    }

    IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_CLOSE = 0x10, WM_KEYDOWN = 0x100, WM_LBUTTONDOWN = 0x201, VK_ESCAPE = 0x1B;
        if (msg is WM_LBUTTONDOWN or WM_CLOSE || msg == WM_KEYDOWN && wParam == VK_ESCAPE) skip = handled = true;
        return IntPtr.Zero;
    }
}
