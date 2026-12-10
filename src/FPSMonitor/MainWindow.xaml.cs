using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace FPSMonitor;

/// <summary>Settings window: position (mini screen + presets + drag), metrics; Advanced mode adds the sensor list.</summary>
public partial class MainWindow : Window
{
    readonly Settings s;
    readonly App app;

    public MainWindow(Settings settings, App app)
    {
        InitializeComponent();
        s = settings;
        this.app = app;
        DataContext = s;
        (s.Advanced ? AdvancedRadio : StandardRadio).IsChecked = true;
        ShowChoice();
        HotkeyBox.Text = s.Hotkey;
        LanguageBox.ItemsSource = Lang.Languages.Select(l => l.Name).ToList();
        LanguageBox.SelectedIndex = Lang.Current.Index;
        loaded = true;
        // Any checkbox bound to Settings: persist after the binding has written the value.
        AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler(SaveLater));
        AddHandler(ToggleButton.UncheckedEvent, new RoutedEventHandler(SaveLater));
        Screen.SizeChanged += (_, _) => PlacePreview();
        LanguageTexts();
        Lang.Current.Changed += LanguageTexts;
    }

    bool loaded; // ignore Checked/SelectionChanged events raised while code sets the state

    /// <summary>Texts set from code (not XAML bindings) that must follow a language switch.</summary>
    void LanguageTexts()
    {
        VersionText.Text = Lang.Get("Version", typeof(App).Assembly.GetName().Version!.ToString(3));
        bool was = loaded;
        loaded = false; // rebuilding the list must not count as the user picking a colour
        ColorBox.ItemsSource = OverlayWindow.TextColors.Select(c => Lang.Current["Color_" + c.Code]).ToList();
        ColorBox.SelectedIndex = Math.Max(0, Array.FindIndex(OverlayWindow.TextColors, c => c.Code == s.TextColor));
        loaded = was;
    }

    void Color_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!loaded || ColorBox.SelectedIndex < 0) return;
        s.TextColor = OverlayWindow.TextColors[ColorBox.SelectedIndex].Code;
        s.Save();
        app.Refresh();
    }

    void Opacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!loaded) return;
        s.BackgroundOpacity = (int)e.NewValue; // ValueChanged fires before the binding writes the setting
        s.Save();
        app.Refresh();
    }

    void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!loaded || LanguageBox.SelectedIndex < 0) return;
        s.Language = Lang.Languages[LanguageBox.SelectedIndex].Code;
        Lang.Current.Set(s.Language);
        s.Save();
        app.Refresh();
    }

    // After the binding has written the value: persist it and show it on the overlay right away.
    void SaveLater(object sender, RoutedEventArgs e) => Dispatcher.InvokeAsync(() => { s.Save(); app.Refresh(); });

    /// <summary>Called every tick by App while the window is open.</summary>
    public void Update(List<(string Label, string Value)> lines, string status, string? warning, PawnIoState? pawnIoOffer)
    {
        OverlayWindow.Fill(PreviewText, lines, s.TextColor);
        Preview.Background = OverlayWindow.BackgroundBrush(s.BackgroundOpacity);
        PreviewText.FontSize = s.FontSize * PreviewScale;
        PlacePreview();
        StatusText.Text = status;
        WarningText.Text = warning;
        WarningPanel.Visibility = warning == null ? Visibility.Collapsed : Visibility.Visible;
        PawnIoButton.Visibility = pawnIoOffer == null ? Visibility.Collapsed : Visibility.Visible;
        if (pawnIoOffer != null && pawnIoOffer != offer && PawnIoButton.IsEnabled) // not while winget is running
        {
            offer = pawnIoOffer.Value;
            BindPawnIoButton();
        }
    }

    void Size_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!loaded) return;
        // ValueChanged fires before the binding writes Settings.FontSize, so take the new value from the event.
        s.FontSize = e.NewValue;
        s.Save();
        app.Refresh();
    }

    PawnIoState offer = PawnIoState.NotInstalled; // matches the button's binding in XAML

    void BindPawnIoButton() => PawnIoButton.SetBinding(ContentProperty,
        new System.Windows.Data.Binding(offer == PawnIoState.Outdated ? "[Btn_UpdatePawnIo]" : "[Btn_InstallPawnIo]") { Source = Lang.Current });

    void PawnIo_Click(object sender, RoutedEventArgs e)
    {
        bool update = offer == PawnIoState.Outdated;
        PawnIoButton.IsEnabled = false;
        PawnIoButton.Content = Lang.Current[update ? "Btn_Updating" : "Btn_Installing"]; // replaces the binding until done
        app.InstallPawnIo(update, r =>
        {
            PawnIoButton.IsEnabled = true;
            BindPawnIoButton();
            if (r == PawnIoResult.Failed) MessageBox.Show(this, Lang.Current[update ? "Msg_PawnIoUpdateFailed" : "Msg_PawnIoFailed"], "PeekFPS",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            else if (r == PawnIoResult.RestartNeeded) MessageBox.Show(this, Lang.Current[update ? "Msg_PawnIoRestart" : "Msg_PawnIoInstallRestart"], "PeekFPS",
                MessageBoxButton.OK, MessageBoxImage.Information);
        });
    }

    // The mini screen is ~1/5 of a 1080p screen, but text that small is unreadable; 0.6 keeps size changes visible.
    const double PreviewScale = 0.6;

    double PreviewGap => Settings.Gap(Screen.Height);

    public void PlacePreview()
    {
        Preview.UpdateLayout();
        double m = s.Free == true ? PreviewGap : 0; // same rule as Settings.Place and the overlay's corners
        Preview.CornerRadius = s.Free == true ? new CornerRadius(3) : OverlayWindow.Corners(s.X <= 0, s.Y <= 0, s.X >= 1, s.Y >= 1, 3);
        Canvas.SetLeft(Preview, m + s.X * Math.Max(0, Screen.Width - Preview.ActualWidth - 2 * m));
        Canvas.SetTop(Preview, m + s.Y * Math.Max(0, Screen.Height - Preview.ActualHeight - 2 * m));
    }

    Point? grab; // where inside the preview the mouse holds it while dragging

    void Drag_Changed(object sender, RoutedEventArgs e)
    {
        bool on = DragToggle.IsChecked == true;
        Screen.Cursor = on ? Cursors.SizeAll : null;
        Preview.BorderBrush = on ? Brushes.Gold : Brushes.Transparent;
    }

    void Screen_Down(object sender, MouseButtonEventArgs e)
    {
        if (DragToggle.IsChecked != true) return;
        var p = e.GetPosition(Screen);
        var inPreview = e.GetPosition(Preview);
        bool onPreview = inPreview.X >= 0 && inPreview.Y >= 0 && inPreview.X <= Preview.ActualWidth && inPreview.Y <= Preview.ActualHeight;
        // Grabbing the preview keeps the grip point; clicking empty space centres the preview there.
        grab = onPreview ? inPreview : new Point(Preview.ActualWidth / 2, Preview.ActualHeight / 2);
        Screen.CaptureMouse();
        MoveTo(p);
    }

    void Screen_Move(object sender, MouseEventArgs e)
    {
        if (grab != null) MoveTo(e.GetPosition(Screen));
    }

    void Screen_Up(object sender, MouseButtonEventArgs e) => Screen.ReleaseMouseCapture(); // LostMouseCapture saves

    void Screen_LostCapture(object sender, MouseEventArgs e)
    {
        if (grab == null) return;
        grab = null;
        s.Save(); // once per drag, not on every mouse move
    }

    void MoveTo(Point p)
    {
        double m = PreviewGap;
        s.Free = true;
        s.X = Settings.Frac(p.X - grab!.Value.X - m, Screen.Width - Preview.ActualWidth - 2 * m);
        s.Y = Settings.Frac(p.Y - grab.Value.Y - m, Screen.Height - Preview.ActualHeight - 2 * m);
        PlacePreview();
        app.Refresh(); // the real overlay follows the drag live
    }

    void Preset_Click(object sender, RoutedEventArgs e)
    {
        var xy = ((string)((Button)sender).Tag).Split(',');
        s.X = double.Parse(xy[0], CultureInfo.InvariantCulture);
        s.Y = double.Parse(xy[1], CultureInfo.InvariantCulture);
        s.Free = false; // a preset replaces the dragged position
        s.Save();
        PlacePreview();
        app.Refresh();
    }

    const double StandardWidth = 800;

    // SaveLater (bubbling Checked) saves the mode. The window grows and shrinks around its centre.
    void Mode_Changed(object sender, RoutedEventArgs e)
    {
        s.Advanced = AdvancedRadio.IsChecked == true;
        // Not shown yet (startup): CenterScreen places it. Physical pixels throughout, so any monitor and DPI works.
        var hwnd = IsVisible ? new WindowInteropHelper(this).Handle : IntPtr.Zero;
        var before = hwnd != IntPtr.Zero ? Native.FrameRect(hwnd) : default;
        var work = hwnd != IntPtr.Zero ? Native.MonitorOf(hwnd, workArea: true) : default; // the screen it is on now
        Sensors.Visibility = s.Advanced ? Visibility.Visible : Visibility.Collapsed;
        Width = StandardWidth + (s.Advanced ? Sensors.Width + Sensors.Margin.Left : 0);
        if (hwnd != IntPtr.Zero)
        {
            UpdateLayout(); // the new width and the height SizeToContent gives it, now
            var after = Native.FrameRect(hwnd);
            var (x, y) = Recenter(before, after.Right - after.Left, after.Bottom - after.Top, work);
            Native.MoveBy(hwnd, x - after.Left, y - after.Top);
        }
        if (loaded && s.Advanced) app.LoadSensors(); // at startup App loads them when it shows the window
    }

    /// <summary>
    /// Top-left of a window of size w x h that keeps the centre of <paramref name="before"/>, moved back inside the work
    /// area where it would stick out (a window wider than the area starts at its left edge). Visible frames, physical pixels.
    /// </summary>
    public static (int X, int Y) Recenter(Native.RECT before, int w, int h, Native.RECT work)
    {
        static int Fit(int start, int size, int min, int max) => Math.Max(min, Math.Min(start, max - size));
        int x = (int)Math.Round((before.Left + before.Right - w) / 2.0, MidpointRounding.AwayFromZero);
        int y = (int)Math.Round((before.Top + before.Bottom - h) / 2.0, MidpointRounding.AwayFromZero);
        return (Fit(x, w, work.Left, work.Right), Fit(y, h, work.Top, work.Bottom));
    }

    void Hotkey_Focus(object sender, KeyboardFocusChangedEventArgs e) => HotkeyBox.Text = "…";

    void Hotkey_Blur(object sender, KeyboardFocusChangedEventArgs e) => HotkeyBox.Text = s.Hotkey;

    /// <summary>Catches the pressed combination: waits while only modifiers are down, Esc cancels.</summary>
    void Hotkey_KeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true; // nothing reaches the text box, Tab included
        var key = e.Key == Key.System ? e.SystemKey : e.Key; // Alt+X arrives as Key.System
        if (key == Key.Escape) { Keyboard.ClearFocus(); return; }
        var k = new Shortcut(Keyboard.Modifiers, key);
        if (!k.IsValid) return; // a modifier alone or a bare key: keep waiting
        app.SetHotkey(k);
        Keyboard.ClearFocus(); // shows the hotkey now in use (the old one if the new one was taken)
    }

    /// <summary>Ticks the radio button of the current choice (also after the hotkey changed it).</summary>
    public void ShowChoice() =>
        (s.Show switch { ShowMode.Always => ShowAlwaysRadio, ShowMode.Never => ShowNeverRadio, _ => ShowGameRadio }).IsChecked = true;

    // Radio buttons in one group: only one display mode can be ticked. SaveLater (bubbling) saves and refreshes.
    void Show_Changed(object sender, RoutedEventArgs e) =>
        s.Show = ShowAlwaysRadio.IsChecked == true ? ShowMode.Always
               : ShowNeverRadio.IsChecked == true ? ShowMode.Never
               : ShowMode.Game;


    EventHandler? reveal; // waiting for the first frames

    /// <summary>
    /// Shows the window without the white surface Windows puts up until WPF has drawn: it stays cloaked until its first
    /// frame is on that surface, then its content fades in. (Opacity alone does not hide the frame and that surface.)
    /// </summary>
    /// <param name="shown">Called when it is fully visible.</param>
    public void Appear(Action? shown = null)
    {
        if (IsVisible) { shown?.Invoke(); return; }
        CompositionTarget.Rendering -= reveal; // closed before it was revealed
        var hwnd = new WindowInteropHelper(this).EnsureHandle();
        Native.SetCloak(hwnd, true);
        BeginAnimation(OpacityProperty, null);
        Opacity = 0;
        Show();
        // Not ContentRendered: it only comes the first time a window is shown, and before the frame is on the screen.
        // WPF starts a frame when the one before it was presented, so the third one means the first is there.
        int frames = 0;
        reveal = (_, _) =>
        {
            if (++frames < 3) return;
            CompositionTarget.Rendering -= reveal;
            Native.SetCloak(hwnd, false);
            Opacity = 1;
            var fade = new DoubleAnimation(0, 1, TimeSpan.FromSeconds(SplashClock.Overlap), FillBehavior.Stop);
            fade.Completed += (_, _) => shown?.Invoke();
            BeginAnimation(OpacityProperty, fade);
        };
        CompositionTarget.Rendering += reveal;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Closing the window keeps the app running in the tray. (app is null only if the constructor failed.)
        if (app is { Quitting: false }) { e.Cancel = true; DragToggle.IsChecked = false; Hide(); }
        base.OnClosing(e);
    }
}
