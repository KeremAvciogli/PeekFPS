using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FPSMonitor;

namespace FPSMonitor.Tests;

/// <summary>Tests that change Lang.Current share this collection so they never run at the same time.</summary>
[CollectionDefinition("UI", DisableParallelization = true)]
public class UiCollection;

/// <summary>
/// WPF raises Startup as soon as the dispatcher runs, even without Run(). The real App.OnStartup would take the
/// single-instance lock, signal a running FPSMonitor and start PresentMon, so tests use an App that skips it.
/// </summary>
class TestApp : App
{
    protected override void OnStartup(StartupEventArgs e) { }
    protected override void OnExit(ExitEventArgs e) { }
}

/// <summary>
/// One STA thread hosting the app's own Application object with the Fluent theme, so windows are built
/// exactly like in the app. Windows are never shown: they are measured, arranged and drawn into a bitmap.
/// </summary>
static class Ui
{
    static readonly Dispatcher dispatcher = Start();
    static Exception? asyncError; // errors from queued work (bindings, layout) would otherwise kill the test host

    static Dispatcher Start()
    {
        Dispatcher? d = null;
        using var ready = new ManualResetEventSlim();
        var t = new Thread(() =>
        {
            d = Dispatcher.CurrentDispatcher;
            d.UnhandledException += (_, e) => { asyncError ??= e.Exception; e.Handled = true; };
            // XAML resources such as /Assets/icon.ico live in the app assembly, not in the test host. The public
            // setter throws once the test host has fixed it, so set the backing field (test-only workaround).
            typeof(Application).GetField("_resourceAssembly", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .SetValue(null, typeof(App).Assembly);
#pragma warning disable WPF0001 // Fluent ThemeMode is marked experimental
            _ = new TestApp { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.Dark };
#pragma warning restore WPF0001
            ready.Set();
            Dispatcher.Run();
        }) { IsBackground = true, Name = "UI tests" };
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        ready.Wait();
        return d!;
    }

    /// <summary>Runs UI work and returns its measurements; asserts belong on the test thread, never in here.</summary>
    public static T Run<T>(Func<T> f)
    {
        var result = dispatcher.Invoke(f);
        dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle); // let queued binding/layout work finish
        var e = Interlocked.Exchange(ref asyncError, null);
        if (e != null) throw new InvalidOperationException("UI thread error: " + e.Message, e);
        return result;
    }
}

[Collection("UI")]
public class VisualTests
{
    // 768p screen at 100 % minus the taskbar (48 px) leaves ~720 px. An unshown Window does not measure itself,
    // so its content is measured and the Windows 11 frame is added: 31 px title bar + 8 px bottom border,
    // and 8 px resize border on each side.
    const double MaxWindowHeight = 720, FrameTop = 31, FrameBottom = 8, FrameSides = 16, MaxAdvancedWidth = 1280;
    static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "screenshots");
    static readonly Lazy<HardwareSource> Hardware = new(() => { var h = new HardwareSource(); h.Update(null, []); return h; });

    public static IEnumerable<object[]> Languages => Lang.Languages.Select(l => new object[] { l.Code });

    static List<(string, string)> SampleLines(Settings s) => OverlayWindow.Lines(s,
        new HardwareSource.Snapshot(34, 62, 97, 71, 18.2f, 24, 14.1f, 63.7f, GpuPower: 220), (144.4, 6.9), [("CPU Core #1", "65°C")], 97.3);

    // Worst case for height: a PawnIO warning (install or update) with its button is visible.
    public static IEnumerable<object[]> PawnIoOffers => Lang.Languages.SelectMany(l => new[] { false, true }.SelectMany(advanced =>
        new[] { new object[] { l.Code, advanced, PawnIoState.NotInstalled }, [l.Code, advanced, PawnIoState.Outdated] }));

    /// <summary>Standard fits a 768p screen (720 px); Advanced, with the sensor list beside it, fits 1280x720.</summary>
    [Theory, MemberData(nameof(PawnIoOffers))]
    public void MainWindow_fits_the_screen_and_no_text_is_cut(string lang, bool advanced, PawnIoState offer)
    {
        var (width, size, problems) = Ui.Run(() =>
        {
            Lang.Current.Set(lang);
            var s = new Settings { Advanced = advanced };
            var w = new MainWindow(s, (App)Application.Current);
            if (advanced) w.Sensors.Load(Hardware.Value.Sensors, s); // App does this when it shows the window
            w.Update(SampleLines(s), Lang.Get("Status_InGame", "cs2", 144), Lang.Current[offer == PawnIoState.Outdated ? "Warn_PawnIoOld" : "Warn_PawnIo"], offer);
            var root = (FrameworkElement)w.Content;
            var size = Layout(root, w.Width - FrameSides, double.PositiveInfinity);
            Save(root, size, $"main_{lang}_{(advanced ? "Advanced" : "Standard")}_{offer}.png");
            // Sensor and hardware names come from the machine.
            return (w.Width, size, CutText(root, size, skip: e => e is FrameworkElement { DataContext: SensorsPanel.Row or SensorsPanel.Device }));
        });
        double total = size.Height + FrameTop + FrameBottom;
        if (total > MaxWindowHeight) problems.Insert(0, $"too tall: {total:0} px with its frame, limit {MaxWindowHeight} px (768p screen)");
        if (width > (advanced ? MaxAdvancedWidth : 800)) problems.Insert(0, $"too wide: {width:0} px");
        Assert.True(problems.Count == 0, Report(lang, problems));
    }

    [Theory, MemberData(nameof(Languages))]
    public void Overlay_renders_for_sizes_and_colors(string lang)
    {
        var results = Ui.Run(() =>
        {
            Lang.Current.Set(lang);
            var list = new List<(double FontSize, Size Size, List<string> Problems)>();
            foreach (var (fontSize, color) in new[] { (10.0, "white"), (15.0, "colorful"), (32.0, "red") })
            {
                var s = new Settings { FontSize = fontSize, TextColor = color, BackgroundOpacity = 70, GpuPower = true, OnePercentLow = true, Advanced = true };
                var w = new OverlayWindow();
                w.Render(SampleLines(s), s);
                var root = (FrameworkElement)w.Content;
                var size = Layout(root, double.PositiveInfinity, double.PositiveInfinity);
                Save(root, size, fontSize == 15 ? $"overlay_{lang}.png" : $"overlay_{lang}_{fontSize:0}_{color}.png");
                list.Add((fontSize, size, CutText(root, size)));
                w.Close();
            }
            return list;
        });
        for (int i = 0; i < results.Count; i++)
        {
            Assert.True(results[i].Problems.Count == 0, Report($"{lang} size {results[i].FontSize}", results[i].Problems));
            if (i > 0) Assert.True(results[i].Size.Width > results[i - 1].Size.Width, $"{lang}: overlay did not grow with font size");
        }
    }

    /// <summary>The preview shows presets flush against the mini screen's edge, a dragged position with the gap.</summary>
    [Fact]
    public void Preview_puts_presets_on_the_edge_and_keeps_a_dragged_gap()
    {
        var results = Ui.Run(() =>
        {
            var s = new Settings();
            var w = new MainWindow(s, (App)Application.Current);
            w.Update(SampleLines(s), "", null, null);
            var root = (FrameworkElement)w.Content;
            Layout(root, w.Width - FrameSides, double.PositiveInfinity);
            var list = new List<(string Name, double Left, double Top, double Right, double Bottom)>();
            foreach (var (x, y, free) in Settings.Presets.Select(p => (p.X, p.Y, false)).Append((0, 0, true)))
            {
                (s.X, s.Y, s.Free) = (x, y, free);
                w.PlacePreview();
                double l = Canvas.GetLeft(w.Preview), t = Canvas.GetTop(w.Preview);
                list.Add((FormattableString.Invariant($"{x},{y}{(free ? " dragged" : "")}"), l, t, w.Screen.Width - l - w.Preview.ActualWidth, w.Screen.Height - t - w.Preview.ActualHeight));
            }
            return list;
        });
        foreach (var r in results.SkipLast(1))
        {
            double[] edges = r.Name switch
            {
                "0,0" => [r.Left, r.Top], "0.5,0" => [r.Top, r.Left - r.Right], "1,0" => [r.Right, r.Top],
                "0,1" => [r.Left, r.Bottom], _ => [r.Right, r.Bottom],
            };
            Assert.True(edges.All(e => Math.Abs(e) < 0.5), $"{r.Name}: {r.Left:0.#},{r.Top:0.#},{r.Right:0.#},{r.Bottom:0.#}");
        }
        var d = results[^1];
        Assert.True(d.Left > 1 && d.Top > 1, $"dragged: {d.Left:0.#},{d.Top:0.#}");
    }

    /// <summary>
    /// Flush against an edge, the overlay's background starts at the screen's first pixel: corners on a touching side are
    /// square (alpha of the background), the others stay rounded (a corner pixel lets the screen show through).
    /// </summary>
    [Fact]
    public void Overlay_corners_are_square_where_it_touches_the_edge()
    {
        var area = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1032 };
        var corners = Ui.Run(() =>
        {
            var s = new Settings { BackgroundOpacity = 70 };
            var w = new OverlayWindow();
            w.Render(SampleLines(s), s);
            var root = (FrameworkElement)w.Content;
            var list = new Dictionary<string, byte[]>();
            foreach (var (name, x, y) in new[] { ("TL", 0, 0), ("TC", 860, 0), ("TR", 1720, 0), ("BL", 0, 932), ("BR", 1720, 932), ("free", 500, 500) })
            {
                w.SetEdges(x, y, name == "TC" ? 200 : 200, 100, area);
                var size = Layout(root, double.PositiveInfinity, double.PositiveInfinity);
                var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
                bmp.Render(root);
                byte Alpha(int px, int py) { var a = new byte[4]; bmp.CopyPixels(new Int32Rect(px, py, 1, 1), a, 4, 0); return a[3]; }
                int r = bmp.PixelWidth - 1, b = bmp.PixelHeight - 1;
                list[name] = [Alpha(0, 0), Alpha(r, 0), Alpha(r, b), Alpha(0, b), Alpha(r / 2, b / 2)]; // TL, TR, BR, BL, middle
            }
            w.Close();
            return list;
        });
        byte full = corners["free"][4];
        Assert.True(full > 150, $"background alpha {full}");
        // Which corners must be square (TL, TR, BR, BL) for each placement.
        var square = new Dictionary<string, bool[]>
        {
            ["TL"] = [true, true, false, true], ["TC"] = [true, true, false, false], ["TR"] = [true, true, true, false],
            ["BL"] = [true, false, true, true], ["BR"] = [false, true, true, true], ["free"] = [false, false, false, false],
        };
        foreach (var (name, want) in square)
            for (int i = 0; i < 4; i++)
                Assert.True(want[i] ? corners[name][i] == full : corners[name][i] < full,
                    $"{name} corner {i}: alpha {corners[name][i]}, background {full}, square expected: {want[i]}");
    }

    /// <summary>The hotkey ticks "Never" in the window and back; a choice clicked in the window after it counts at once.</summary>
    [Fact]
    public void Hotkey_choice_shows_in_the_window_and_the_window_still_decides()
    {
        var (afterHotkey, afterBack, picked) = Ui.Run(() =>
        {
            var s = new Settings { Show = ShowMode.Always };
            var w = new MainWindow(s, (App)Application.Current);
            RadioButton Radio(string name) => (RadioButton)w.FindName(name);
            s.ToggleShow(); w.ShowChoice(); // what App.Toggle does
            bool never = Radio("ShowNeverRadio").IsChecked == true && s.Show == ShowMode.Never;
            s.ToggleShow(); w.ShowChoice();
            bool back = Radio("ShowAlwaysRadio").IsChecked == true && s.Show == ShowMode.Always;
            s.ToggleShow(); w.ShowChoice();
            Radio("ShowGameRadio").IsChecked = true; // the user clicks "While gaming" while the hotkey has it on Never
            return (never, back, s.Show);
        });
        Assert.True(afterHotkey, "hotkey: Never ticked");
        Assert.True(afterBack, "hotkey again: Always ticked");
        Assert.Equal(ShowMode.Game, picked);
    }

    /// <summary>A search typed before the list is (re)loaded still filters it: Load applies the current search.</summary>
    [Fact]
    public void Sensor_search_survives_loading_and_reloading_the_list()
    {
        var (query, first, again, total) = Ui.Run(() =>
        {
            var s = new Settings { Advanced = true };
            var panel = new SensorsPanel();
            var sensors = Hardware.Value.Sensors.ToList();
            var q = sensors.Count > 0 ? sensors[0].Name : "Core";
            panel.Search.Text = q; // typed while the list is still empty
            List<string> Names() => ((IEnumerable<SensorsPanel.Device>)panel.List.ItemsSource)
                .SelectMany(d => d.Groups).SelectMany(g => g.Rows).Select(r => r.Name + "|" + r.Hardware).ToList();
            panel.Load(sensors, s);
            var a = Names();
            panel.Load(sensors, s); // the window opened again: fresh values, same search
            return (q, a, Names(), sensors.Count);
        });
        if (total == 0) return; // no sensors on this machine
        Assert.NotEmpty(first);
        Assert.All(first, n => Assert.Contains(query, n, StringComparison.OrdinalIgnoreCase));
        Assert.True(first.Count < total || total == 1, $"{first.Count} of {total} shown for '{query}'");
        Assert.Equal(first, again);
    }

    static Size Layout(FrameworkElement e, double width, double height)
    {
        e.Measure(new Size(width, height));
        var size = new Size(double.IsInfinity(width) ? e.DesiredSize.Width : width,
                            double.IsInfinity(height) ? e.DesiredSize.Height : height);
        e.Arrange(new Rect(size));
        e.UpdateLayout();
        return size;
    }

    static void Save(Visual v, Size size, string name)
    {
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height), 96, 96, PixelFormats.Pbgra32);
        // Fluent windows are transparent (Mica); paint the dark theme background so the PNG is readable.
        var bg = new DrawingVisual();
        using (var dc = bg.RenderOpen()) dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20)), null, new Rect(size));
        bmp.Render(bg);
        bmp.Render(v);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bmp));
        Directory.CreateDirectory(Dir);
        using var f = File.Create(Path.Combine(Dir, name));
        png.Save(f);
    }

    /// <summary>
    /// Every visible TextBlock must lie inside the window, and a single-line one must be as wide as its text
    /// (otherwise the button or label clips it).
    /// </summary>
    static List<string> CutText(FrameworkElement root, Size size, Func<DependencyObject, bool>? skip = null)
    {
        var problems = new List<string>();
        void Walk(DependencyObject d)
        {
            if (d is UIElement { Visibility: not Visibility.Visible }) return;
            if (skip?.Invoke(d) == true) return;
            if (d is TextBlock tb && tb.ActualWidth > 0 && !string.IsNullOrEmpty(tb.Text))
            {
                var r = tb.TransformToAncestor(root).TransformBounds(new Rect(tb.RenderSize));
                if (r.Left < -0.5 || r.Top < -0.5 || r.Right > size.Width + 0.5 || r.Bottom > size.Height + 0.5)
                    problems.Add($"outside the window: \"{tb.Text}\" at {r}");
                if (tb.TextWrapping == TextWrapping.NoWrap && !tb.Text.Contains('\n'))
                {
                    // Same text mode as the TextBlock; 2 px slack covers layout rounding (checked against the PNGs:
                    // 1-2 px "cuts" are drawn in full, real cuts lose whole letters).
                    var ft = new FormattedText(tb.Text, CultureInfo.CurrentUICulture, tb.FlowDirection,
                        new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black,
                        null, TextOptions.GetTextFormattingMode(tb), VisualTreeHelper.GetDpi(tb).PixelsPerDip);
                    if (ft.WidthIncludingTrailingWhitespace > tb.ActualWidth + 2)
                        problems.Add($"cut: \"{tb.Text}\" needs {ft.WidthIncludingTrailingWhitespace:0} px, has {tb.ActualWidth:0} px");
                }
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Walk(VisualTreeHelper.GetChild(d, i));
        }
        Walk(root);
        return problems;
    }

    static string Report(string what, List<string> problems) => what + ":" + Environment.NewLine + string.Join(Environment.NewLine, problems);
}
