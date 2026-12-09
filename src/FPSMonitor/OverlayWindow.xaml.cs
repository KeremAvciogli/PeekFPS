using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using static System.FormattableString;

namespace FPSMonitor;

public partial class OverlayWindow : Window
{
    public IntPtr Hwnd { get; }

    static readonly Dictionary<string, Brush> LabelColors = new()
    {
        ["GPU"] = Brush("#8BD448"), ["VRAM"] = Brush("#8BD448"),
        ["CPU"] = Brush("#4FC3F7"), ["RAM"] = Brush("#CE93D8"), ["FPS"] = Brush("#FFD54F"),
    };
    static readonly Brush ExtraColor = Brush("#B0BEC5");

    public OverlayWindow()
    {
        InitializeComponent();
        Hwnd = new WindowInteropHelper(this).EnsureHandle();
        Native.SetClickThrough(Hwnd); // never takes clicks; position is set in the settings window
    }

    public void Render(List<(string Label, string Value)> lines, Settings s)
    {
        Text.FontSize = s.FontSize;
        Frame.Background = BackgroundBrush(s.BackgroundOpacity);
        Fill(Text, lines, s.TextColor);
        UpdateLayout(); // resize now so placement uses the new size
    }

    public const double Radius = 4;

    /// <summary>
    /// Rounded corners, except where the panel touches an edge of its screen (or game): there a round corner would leave
    /// the screen's own pixels showing in the corner, so every corner on a touching side is square.
    /// </summary>
    public static CornerRadius Corners(bool left, bool top, bool right, bool bottom, double radius = Radius) => new(
        left || top ? 0 : radius, top || right ? 0 : radius, right || bottom ? 0 : radius, bottom || left ? 0 : radius);

    /// <summary>Squares the corners on the sides that touch the area (physical pixels, as Settings.Place works).</summary>
    public void SetEdges(int x, int y, int w, int h, Native.RECT area) =>
        Frame.CornerRadius = Corners(x <= area.Left, y <= area.Top, x + w >= area.Right, y + h >= area.Bottom);

    /// <summary>Text colour choices: "colorful" keeps per-metric label colours, the others colour the whole overlay.</summary>
    public static readonly (string Code, string Hex)[] TextColors =
    [
        ("colorful", ""), ("white", "#FFFFFF"), ("yellow", "#FFD54F"), ("green", "#8BD448"), ("cyan", "#4FC3F7"), ("red", "#FF6B6B"),
    ];

    /// <summary>Near-black panel behind the text; 0 % = invisible, 100 % = solid.</summary>
    public static Brush BackgroundBrush(int opacityPercent)
    {
        var b = new SolidColorBrush(Color.FromArgb((byte)Math.Round(Math.Clamp(opacityPercent, 0, 100) * 2.55), 16, 16, 16));
        b.Freeze();
        return b;
    }

    /// <summary>Put before a value in a line to show it in a warning colour, up to the next "  ": Hot = red, Low = yellow.</summary>
    public const char Hot = '\u0001', Low = '\u0002';

    static readonly Brush Red = Brush(TextColors.First(c => c.Code == "red").Hex), Yellow = Brush(TextColors.First(c => c.Code == "yellow").Hex);

    /// <summary>
    /// Colour of a warned value: red (Hot) or yellow (Low). In a colour its line already has (label or text) it would not
    /// stand out, and bold is hard to see in small overlay text, so the other warning colour is used instead
    /// (e.g. red for the 1% low beside the yellow FPS label of "colorful"); a line with both gets white and bold.
    /// </summary>
    public static (Brush Color, bool Bold) WarnLook(char mark, Brush label, Brush text)
    {
        bool InLine(Brush b) => Same(b, label) || Same(b, text);
        var (first, second) = mark == Hot ? (Red, Yellow) : (Yellow, Red);
        return !InLine(first) ? (first, false) : !InLine(second) ? (second, false) : (Brushes.White, true);
    }

    /// <summary>Writes the overlay lines with coloured labels; shared with the settings window preview.</summary>
    public static void Fill(TextBlock text, List<(string Label, string Value)> lines, string colorCode)
    {
        var hex = TextColors.FirstOrDefault(c => c.Code == colorCode).Hex;
        Brush? single = string.IsNullOrEmpty(hex) ? null : Brush(hex);
        int width = lines.Count == 0 ? 0 : lines.Max(l => l.Label.Length) + 2;
        text.Inlines.Clear();
        foreach (var (label, value) in lines)
        {
            if (text.Inlines.Count > 0) text.Inlines.Add(new LineBreak());
            var labelColor = single ?? LabelColors.GetValueOrDefault(label, ExtraColor);
            text.Inlines.Add(new Run(label.PadRight(width)) { Foreground = labelColor });
            var plain = single ?? Brushes.White;
            int i = value.IndexOfAny([Hot, Low]);
            if (i < 0)
            {
                text.Inlines.Add(new Run(value) { Foreground = plain });
                continue;
            }
            int end = value.IndexOf("  ", i, StringComparison.Ordinal);
            if (end < 0) end = value.Length;
            var (warn, bold) = WarnLook(value[i], labelColor, plain);
            text.Inlines.Add(new Run(value[..i]) { Foreground = plain });
            text.Inlines.Add(new Run(value[(i + 1)..end]) { Foreground = warn, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal });
            text.Inlines.Add(new Run(value[end..]) { Foreground = plain });
        }
    }

    /// <summary>Overlay text: fixed groups in Standard order, disabled metrics dropped, missing values as "—",
    /// then the picked sensors in Advanced mode only;
    /// values with an active warning carry a Hot or Low mark.</summary>
    public static List<(string Label, string Value)> Lines(Settings s, HardwareSource.Snapshot hw,
        (double Fps, double Ms)? fps, IEnumerable<(string, string)> extra, double? low = null, Alerts? alerts = null)
    {
        var lines = new List<(string, string)>();
        void Add(string label, params (bool On, string Text)[] parts)
        {
            var text = string.Join("  ", parts.Where(p => p.On).Select(p => p.Text));
            if (text.Length > 0) lines.Add((label, text));
        }
        static string Pct(float? v) => v is { } x ? Invariant($"{x:0}%") : "—";
        static string Temp(float? v) => v is { } x ? Invariant($"{x:0}°C") : "—";
        static string Mem(float? used, float? total) => used is { } u && total is { } t ? Invariant($"{u:0.0} / {t:0.0} GB") : "—";
        static string Mark(bool warn, char mark, string text) => warn ? mark + text : text;

        // No power sensor: the watts are left out rather than shown as "—".
        Add("GPU", (s.GpuLoad, Pct(hw.GpuLoad)), (s.GpuTemp, Mark(alerts?.Gpu == true, Hot, Temp(hw.GpuTemp))),
            (s.GpuPower && hw.GpuPower != null, Invariant($"{hw.GpuPower:0}W")));
        Add("VRAM", (s.Vram, Mem(hw.VramUsedGb, hw.VramTotalGb)));
        Add("CPU", (s.CpuLoad, Pct(hw.CpuLoad)), (s.CpuTemp, Mark(alerts?.Cpu == true, Hot, Temp(hw.CpuTemp))));
        Add("RAM", (s.Ram, Mem(hw.RamUsedGb, hw.RamTotalGb)));
        Add("FPS", (s.Fps, fps is { } f ? Invariant($"{f.Fps:0}") : "—"),
                   (s.FrameTime, (fps is { } g ? Invariant($"{g.Ms:0.0}") : "—") + " ms"),
                   (s.OnePercentLow, Mark(alerts?.Low == true, Low, "1% " + (low is { } l ? Invariant($"{l:0}") : "—"))));
        if (s.Advanced) lines.AddRange(extra); // readings taken before a switch to Standard may still carry them
        return lines;
    }

    static bool Same(Brush a, Brush b) => ((SolidColorBrush)a).Color == ((SolidColorBrush)b).Color;

    static Brush Brush(string hex)
    {
        var b = (Brush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }
}
