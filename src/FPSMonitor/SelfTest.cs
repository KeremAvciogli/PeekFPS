using System.IO;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Win32;

namespace FPSMonitor;

/// <summary>
/// PeekFPS.exe --selftest: checks PresentMon, sensors, hotkey, startup task XML and the settings file
/// without opening any window, writes a report and exits with the number of failed checks.
/// </summary>
public static class SelfTest
{
    public enum Result { Pass, Fail, Skip }

    public record Check(string Name, Result Result, string Detail);

    public static readonly string ReportPath = Path.Combine(Settings.Dir, "selftest.txt");

    const string Session = FpsSource.SelfTestSession; // never the app's own ETW session
    const uint MOD_NOREPEAT = 0x4000; // same flags as App

    /// <returns>Number of failed checks (process exit code).</returns>
    public static int Run(string? reportPath = null, int presentMonSeconds = 15)
    {
        var checks = new List<Check>();
        void Do(string name, Func<Check> check)
        {
            try { checks.Add(check()); }
            catch (Exception ex) { checks.Add(new(name, Result.Fail, ex.Message)); }
        }

        bool admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        bool appRunning = AppRunning();

        Do("Ayar dosyası", CheckSettings);
        Do("PresentMon", () => CheckPresentMon(admin, presentMonSeconds, appRunning));
        Do("PresentMon işe atandı", () => CheckPresentMonJob(appRunning));
        var hotkey = Settings.Load().GetHotkey(); // the one the app would register
        Do($"Kısayol ({hotkey})", () => CheckHotkey(hotkey, appRunning));
        Do("Zamanlanmış görev XML", CheckTaskXml);
        checks.AddRange(CheckSensors(admin));

        var path = reportPath ?? ReportPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, Format(checks, admin), Encoding.UTF8);
        return checks.Count(c => c.Result == Result.Fail);
    }

    /// <summary>PeekFPS is open (its single-instance mutex exists).</summary>
    public static bool AppRunning()
    {
        bool open = Mutex.TryOpenExisting("FPSMonitor.SingleInstance", out var m) && m != null;
        m?.Dispose();
        return open;
    }

    public static string Format(IReadOnlyList<Check> checks, bool admin)
    {
        static string Label(Result r) => r switch { Result.Pass => "GEÇTİ", Result.Fail => "KALDI", _ => "ATLANDI" };
        var sb = new StringBuilder();
        sb.AppendLine($"PeekFPS {typeof(SelfTest).Assembly.GetName().Version?.ToString(3)} self-test  {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        sb.AppendLine($"Windows {Environment.OSVersion.Version}, yönetici: {(admin ? "evet" : "hayır")}");
        sb.AppendLine();
        int width = checks.Max(c => c.Name.Length) + 2;
        foreach (var c in checks) sb.AppendLine($"{Label(c.Result),-8} {c.Name.PadRight(width)} {c.Detail}");
        sb.AppendLine();
        sb.AppendLine($"Sonuç: {checks.Count(c => c.Result == Result.Pass)} geçti, " +
                      $"{checks.Count(c => c.Result == Result.Fail)} kaldı, {checks.Count(c => c.Result == Result.Skip)} atlandı");
        return sb.ToString();
    }

    static Check CheckSettings()
    {
        const string name = "Ayar dosyası";
        if (!File.Exists(Settings.DefaultPath)) return new(name, Result.Skip, $"yok, varsayılanlar kullanılır ({Settings.DefaultPath})");
        var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(Settings.DefaultPath)); // throws on a broken file
        return s == null
            ? new(name, Result.Fail, "dosya boş")
            : new(name, Result.Pass, $"okundu: dil={s.Language ?? "otomatik"}, görünme={s.Show}, yazı={s.FontSize:0}");
    }

    static Check CheckPresentMon(bool admin, int seconds, bool appRunning)
    {
        const string name = "PresentMon";
        using var fps = new FpsSource();
        fps.Start(Session, keepAppSession: appRunning);
        for (int i = 0; i < seconds * 10 && !fps.HeaderSeen; i++) Thread.Sleep(100);
        if (fps.HeaderSeen) Thread.Sleep(1000); // let a few frame rows arrive
        if (!fps.HeaderSeen && fps.Running) // PresentMon prints its header only once something draws frames
            return new(name, Result.Skip, "ekranda kare üreten uygulama yok");
        if (!fps.HeaderSeen)
            return new(name, Result.Fail, $"{seconds} sn içinde çıktı gelmedi" + (admin ? "" : " (yönetici değil; ETW yönetici ister)"));
        if (fps.MissingColumns != null)
            return new(name, Result.Fail, $"sütun bulunamadı ({fps.MissingColumns})");
        return new(name, Result.Pass, $"çıktı geldi, {fps.FrameRows} kare satırı okundu");
    }

    static Check CheckPresentMonJob(bool appRunning)
    {
        const string name = "PresentMon işe atandı";
        using var fps = new FpsSource();
        fps.Start(Session, keepAppSession: appRunning);
        return fps.InJob
            ? new(name, Result.Pass, "PeekFPS kapanırsa PresentMon da kapanır (Job Object)")
            : new(name, Result.Fail, $"atanamadı, ayrıntı: {Log.Path}");
    }

    static Check CheckHotkey(Shortcut hotkey, bool appRunning)
    {
        string name = $"Kısayol ({hotkey})";
        if (appRunning) return new(name, Result.Skip, "PeekFPS çalışıyor, kısayol onda");
        const int id = 0x5E1F;
        if (!Native.RegisterHotKey(IntPtr.Zero, id, hotkey.Win32Mods | MOD_NOREPEAT, hotkey.Vk)) return new(name, Result.Fail, "başka bir uygulama kullanıyor");
        Native.UnregisterHotKey(IntPtr.Zero, id);
        return new(name, Result.Pass, "kaydedilebiliyor");
    }

    static Check CheckTaskXml()
    {
        const string name = "Zamanlanmış görev XML";
        var doc = XDocument.Parse(Autostart.TaskXml(Environment.ProcessPath ?? "PeekFPS.exe", WindowsIdentity.GetCurrent().Name));
        var ns = doc.Root!.Name.Namespace;
        bool ok = doc.Descendants(ns + "ExecutionTimeLimit").Single().Value == "PT0S"
                  && doc.Descendants(ns + "Arguments").Single().Value == "--tray";
        string state = Autostart.Enabled ? "otomatik başlatma açık" : "otomatik başlatma kapalı";
        return new(name, ok ? Result.Pass : Result.Fail, ok ? $"geçerli ({state})" : "beklenen alanlar yok");
    }

    static Check CheckPawnIoVersion()
    {
        const string name = "PawnIO sürümü";
        var st = PawnIo.Detect(PawnIo.Probe());
        return st.State switch
        {
            PawnIoState.UpToDate => new(name, Result.Pass, $"{st.Version} ({st.Source})"),
            PawnIoState.Outdated => new(name, Result.Fail, $"{st.Version} ({st.Source}): {PawnIo.Minimum} altı, FACEIT ile uyumsuz"),
            PawnIoState.NotInstalled => new(name, Result.Skip, "kurulu değil"),
            _ => new(name, Result.Fail, "kurulu ama sürüm okunamadı"),
        };
    }

    static List<Check> CheckSensors(bool admin)
    {
        bool pawnIo = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO") != null;
        var list = new List<Check>
        {
            new("PawnIO sürücüsü", pawnIo ? Result.Pass : Result.Fail, pawnIo ? "kurulu" : "kurulu değil (CPU sıcaklığı için gerekli)"),
            CheckPawnIoVersion(),
        };

        HardwareSource.Snapshot snap;
        try
        {
            using var hw = new HardwareSource();
            hw.Update(null, []);
            Thread.Sleep(600); // CPU load needs two samples
            hw.Update(null, []);
            snap = hw.Read();
        }
        catch (Exception ex)
        {
            list.Add(new("Sensörler", Result.Fail, "donanım okunamadı: " + ex.Message));
            return list;
        }
        static string F(float? v, string unit) => v is { } x ? $"{x:0.#}{unit}" : "—";

        list.Add(snap.CpuLoad != null ? new("CPU kullanımı", Result.Pass, F(snap.CpuLoad, " %"))
                                      : new("CPU kullanımı", Result.Fail, "okunamadı"));
        list.Add(snap.CpuTemp != null ? new("CPU sıcaklığı", Result.Pass, F(snap.CpuTemp, " °C"))
            : new("CPU sıcaklığı", Result.Fail,
                  !admin ? "okunamadı (yönetici değil)" : pawnIo ? "okunamadı (PawnIO kurulu ama değer yok)" : "okunamadı (PawnIO yok)"));
        list.Add(snap.GpuLoad != null ? new("GPU", Result.Pass, $"{F(snap.GpuLoad, " %")}, {F(snap.GpuTemp, " °C")} ({snap.GpuId})")
                                      : new("GPU", Result.Fail, "ekran kartı okunamadı"));
        // Not a failure without one: some GPUs (older cards, many iGPUs) have no power sensor, the overlay then hides it.
        list.Add(snap.GpuPower != null ? new("GPU gücü", Result.Pass, $"{snap.GpuPowerName}: {F(snap.GpuPower, " W")}")
                                       : new("GPU gücü", Result.Skip, "güç sensörü yok"));
        list.Add(snap.VramUsedGb != null && snap.VramTotalGb != null
            ? new("VRAM", Result.Pass, $"{F(snap.VramUsedGb, "")} / {F(snap.VramTotalGb, " GB")}")
            : new("VRAM", Result.Fail, "okunamadı"));
        list.Add(snap.RamUsedGb != null && snap.RamTotalGb != null
            ? new("RAM", Result.Pass, $"{F(snap.RamUsedGb, "")} / {F(snap.RamTotalGb, " GB")}")
            : new("RAM", Result.Fail, "okunamadı"));
        return list;
    }
}
