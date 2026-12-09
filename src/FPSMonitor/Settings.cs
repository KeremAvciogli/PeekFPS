using System.IO;
using System.Text.Json;

namespace FPSMonitor;

/// <summary>When the overlay is on screen: only while a game runs, always, or never.</summary>
public enum ShowMode { Game, Always, Never }

public class Settings
{
    public bool Fps { get; set; } = true;
    public bool FrameTime { get; set; } = true;
    public bool OnePercentLow { get; set; }
    public bool CpuLoad { get; set; } = true;
    public bool CpuTemp { get; set; } = true;
    public bool GpuLoad { get; set; } = true;
    public bool GpuTemp { get; set; } = true;
    public bool GpuPower { get; set; }
    public bool Vram { get; set; } = true;
    public bool Ram { get; set; } = true;
    /// <summary>Hot temperatures and a low 1% low in warning colours (see Alerts).</summary>
    public bool WarningColors { get; set; }
    public ShowMode Show { get; set; } = ShowMode.Game;
    /// <summary>The choice the hotkey turned to Never, given back by the next press; null = none yet ("While gaming").</summary>
    public ShowMode? ShowBefore { get; set; }

    /// <summary>
    /// The show/hide hotkey changes the choice itself (no hidden state of its own): any choice but Never becomes Never and
    /// is remembered; Never goes back to the remembered one, or to "While gaming".
    /// </summary>
    public void ToggleShow()
    {
        if (Show != ShowMode.Never) (ShowBefore, Show) = (Show, ShowMode.Never);
        else Show = ShowBefore ?? ShowMode.Game;
    }
    /// <summary>UI language code (en, tr, ...); null = follow the Windows display language.</summary>
    public string? Language { get; set; }
    public double FontSize { get; set; } = 15;
    /// <summary>Overlay panel opacity in percent.</summary>
    public int BackgroundOpacity { get; set; } = 70;
    /// <summary>One of OverlayWindow.TextColors codes.</summary>
    public string TextColor { get; set; } = "colorful";
    public bool Advanced { get; set; }
    public List<string> AdvancedSensors { get; set; } = [];
    /// <summary>Position as a fraction (0..1) of the free space on the monitor: 0,0 = top-left, 1,1 = bottom-right.</summary>
    public double X { get; set; }
    public double Y { get; set; }
    /// <summary>True when the position was set with "Drag to move": it keeps the edge gap. Presets sit flush against the edge.
    /// Missing in files from 1.7.0 and older; Normalize works it out from the position.</summary>
    public bool? Free { get; set; }
    /// <summary>Show/hide hotkey in Shortcut text form; files from older versions get the default.</summary>
    public string Hotkey { get; set; } = Shortcut.Default.ToString();

    /// <summary>The hotkey to register; a broken value falls back to the default.</summary>
    public Shortcut GetHotkey() => Shortcut.Parse(Hotkey) ?? Shortcut.Default;

    /// <summary>%APPDATA%. The APPDATA variable wins over the known folder, so a check can run in a throwaway folder.</summary>
    public static readonly string AppData = Environment.GetEnvironmentVariable("APPDATA") is { Length: > 0 } appData ? appData
        : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    /// <summary>%APPDATA%\PeekFPS.</summary>
    public static readonly string Dir = Path.Combine(AppData, "PeekFPS");

    public static readonly string DefaultPath = Path.Combine(Dir, "settings.json");

    public static Settings Load(string? path = null)
    {
        path ??= DefaultPath;
        string json;
        try { json = File.ReadAllText(path); }
        catch { return new(); } // missing or unreadable file: start with defaults
        try { return (JsonSerializer.Deserialize<Settings>(json) ?? new()).Normalize(); }
        catch (JsonException)
        {
            // Broken file: keep a copy for the user before the next save overwrites it.
            try { File.Copy(path, path + ".bak", overwrite: true); } catch { }
            return new();
        }
    }

    /// <summary>Clamps numbers into their ranges and resets unknown values (hand-edited or old files) to the defaults.</summary>
    public Settings Normalize()
    {
        var d = new Settings();
        FontSize = double.IsFinite(FontSize) ? Math.Clamp(FontSize, 10, 32) : d.FontSize;
        BackgroundOpacity = Math.Clamp(BackgroundOpacity, 0, 100);
        X = double.IsFinite(X) ? Math.Clamp(X, 0, 1) : d.X;
        Y = double.IsFinite(Y) ? Math.Clamp(Y, 0, 1) : d.Y;
        Free ??= !Presets.Contains((X, Y));
        if (!OverlayWindow.TextColors.Any(c => c.Code == TextColor)) TextColor = d.TextColor;
        if (Language != null && !Lang.Languages.Any(l => l.Code == Language)) Language = null;
        if (!Enum.IsDefined(Show)) Show = d.Show;
        if (ShowBefore is { } b && (!Enum.IsDefined(b) || b == ShowMode.Never)) ShowBefore = null;
        AdvancedSensors ??= [];
        Hotkey = GetHotkey().ToString(); // a broken value becomes the default
        return this;
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    /// <summary>The preset buttons' positions (top-left, top-centre, top-right, bottom-left, bottom-right).</summary>
    public static readonly (double X, double Y)[] Presets = [(0, 0), (0.5, 0), (1, 0), (0, 1), (1, 1)];

    /// <summary>Gap between a dragged overlay and the screen edge, as a share of the screen height (11 px on 1080p, 22 px on 4K).
    /// Presets have none since 1.7.1; an EdgeGap value in older settings files is ignored.</summary>
    public const double GapRatio = 0.01;

    public static double Gap(double screenHeight) => Math.Round(screenHeight * GapRatio);

    /// <param name="free">Dragged position: keep the edge gap. Preset: flush against the edge.</param>
    public static (int X, int Y) Place(double fx, double fy, Native.RECT area, int w, int h, bool free)
    {
        int m = free ? (int)Gap(area.Bottom - area.Top) : 0;
        return (area.Left + m + (int)Math.Round(fx * (area.Right - area.Left - w - 2 * m)),
                area.Top + m + (int)Math.Round(fy * (area.Bottom - area.Top - h - 2 * m)));
    }

    /// <summary>Inverse of Place on one axis: an offset within the free space as a clamped 0..1 fraction.</summary>
    public static double Frac(double offset, double free) => free <= 0 ? 0 : Math.Clamp(offset / free, 0, 1);
}
