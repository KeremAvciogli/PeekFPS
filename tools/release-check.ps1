# Release check: installs a setup silently and checks the installed app.
# Usage (from the repo root, with a game open in a window):
#   powershell -ExecutionPolicy Bypass -File tools\release-check.ps1 [-Tag <tag> | -Setup <path>]
#   (none)  checks dist\PeekFPS-Setup-<csproj version>.exe
#   -Tag    downloads the setup of that tag's GitHub release (drafts too) with gh into dist\<tag>\ and checks it
#   -Setup  checks the given setup file
#   -AutoGame  starts CS2 with Steam (windowed) when it is not running, brings it to the front for f), closes it at the end
#   -NoGame    no game needed: f) is skipped ("atlandı (gerekmiyor)") and h) measures the presets on the desktop instead
# Elevates itself once (UAC may ask, depending on its setting), then writes dist\release-check-<version or tag>.txt with Geçti/Kaldı per check;
# its first line is the SHA256 of the tested setup.
# The real settings file is only read (a broken one is tried in a throwaway APPDATA); f) changes three boxes for its
# measurement and restores the file afterwards. Exit code = failed checks.
# a0) first installs 1.5.0, the last version named FPSMonitor (dist\v1.5.0\, downloaded with gh when missing).
# g) drives the settings window and saves dist\window-<version>-Standard.png and -Advanced.png.
# h) (with -NoGame) shows the overlay on the desktop ("Always") and checks each preset touches the screen edges, in a
#    screenshot (first painted pixel); saves a close-up of the top-left corner as dist\corner-<version>-TL.png.
# j) presses the show/hide hotkey with the settings window open: the "When to show it?" choice and the overlay follow it.
# k) the opening animation: a normal start shows it and then the settings window, Esc skips it, a second start and --tray
#    do not show it. Needs an unlocked screen (a real Esc key press).
# i1-i3) run this setup with its wizard (Repair) over the installed app and the start-with-Windows launcher; start with
#    Windows is put back as it was (on: the new Run entry and task).
param([string]$Tag, [string]$Setup, [switch]$AutoGame, [switch]$NoGame)
if ($AutoGame -and $NoGame) { throw '-AutoGame ve -NoGame birlikte kullanılamaz' }
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if ($Tag -and -not $Setup) {
    # Downloaded before elevating, with the user's own gh login; the elevated copy gets -Setup.
    $dl = "$root\dist\$Tag"
    Remove-Item -Recurse -Force $dl -ErrorAction SilentlyContinue
    gh release download $Tag --pattern 'PeekFPS-Setup-*.exe' --dir $dl
    if ($LASTEXITCODE) { throw "gh release download $Tag failed" }
    $Setup = (Get-Item "$dl\PeekFPS-Setup-*.exe").FullName
}
if (-not $Setup) {
    $v = ([xml](Get-Content "$root\src\FPSMonitor\FPSMonitor.csproj")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
    $Setup = "$root\dist\PeekFPS-Setup-$v.exe"
}
$oldSetup = "$root\dist\v1.5.0\FPSMonitor-Setup-1.5.0.exe"
if (-not (Test-Path $oldSetup)) { gh release download v1.5.0 --pattern 'FPSMonitor-Setup-*.exe' --dir (Split-Path $oldSetup) }
$Setup = [IO.Path]::GetFullPath($Setup)
$version = (Split-Path $Setup -Leaf) -replace '^PeekFPS-Setup-(.+)\.exe$', '$1'
$report = "$root\dist\release-check-$(if ($Tag) { $Tag } else { $version }).txt"

$identity = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $identity.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Remove-Item $report -ErrorAction SilentlyContinue
    $game = $null
    if ($AutoGame -and -not (Get-Process cs2 -ErrorAction SilentlyContinue)) {
        # Only launch options: the game's own settings and config files are not touched.
        Start-Process (Get-ItemProperty HKCU:\Software\Valve\Steam).SteamExe '-applaunch 730 -windowed -novid'
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while (-not ($game = Get-Process cs2 -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1)) {
            if ($clock.Elapsed.TotalMinutes -ge 3) { throw 'CS2 3 dk içinde açılmadı' }
            Start-Sleep 1
        }
        Start-Sleep 20 # to its main menu
    }
    $arguments = '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Setup', "`"$Setup`""
    if ($Tag) { $arguments += '-Tag', $Tag }
    if ($AutoGame) { $arguments += '-AutoGame' }
    if ($NoGame) { $arguments += '-NoGame' }
    # Not -Wait: it also waits for the PeekFPS the check restarts at the end, so it would never return.
    $p = Start-Process powershell.exe -Verb RunAs -PassThru -ArgumentList $arguments
    $p.WaitForExit()
    if ($game) {
        $game.CloseMainWindow() | Out-Null
        if (-not $game.WaitForExit(30000)) { Stop-Process -Id $game.Id -Force }
    }
    if (Test-Path $report) { Get-Content $report -Encoding UTF8 | Write-Host } else { Write-Host "Rapor yazılmadı: $report" }
    exit $p.ExitCode
}

$data = "$env:APPDATA\PeekFPS"
$settings = "$data\settings.json"
$log = "$data\error.log"
$uninstallKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{A6B019A4-7301-4BBF-B033-7373274DB7B2}_is1'
$dir = $null
$exe = $null
$app = $null
$leftover = $false

$results = New-Object System.Collections.Generic.List[string]
$counts = @{ 'Geçti' = 0; 'Kaldı' = 0; 'Atlandı' = 0 }
# $body returns ($ok, $detail); $ok = $null means skipped. An exception is a failure.
function Check([string]$name, [scriptblock]$body) {
    Write-Host "$name ..."
    try { $ok, $detail = & $body } catch { $ok = $false; $detail = "hata: $($_.Exception.Message)" }
    $label = if ($null -eq $ok) { 'Atlandı' } elseif ($ok) { 'Geçti' } else { 'Kaldı' }
    $counts[$label]++
    $line = '{0,-8} {1,-55} {2}' -f $label, $name, $detail
    $results.Add($line)
    Write-Host $line
}

# Started directly (no shell) so an environment variable can be given; this script is already elevated.
function Start-App([string]$arguments, [string]$appData) {
    $si = New-Object Diagnostics.ProcessStartInfo $script:exe, $arguments
    $si.UseShellExecute = $false
    if ($appData) { $si.EnvironmentVariables['APPDATA'] = $appData }
    [Diagnostics.Process]::Start($si)
}

function PresentMons { @(Get-Process PresentMon -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$script:dir\*" }) }

# Names of running ETW sessions that start with PeekFPS or the old name FPSMonitor.
function Sessions {
    $ErrorActionPreference = 'Continue'
    @(logman query -ets | Where-Object { $_ -match '^(PeekFPS|FPSMonitor)\S*' } | ForEach-Object { ($_ -split '\s+')[0] })
}

function WaitFor([scriptblock]$condition, [double]$seconds) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($clock.Elapsed.TotalSeconds -lt $seconds) {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 100
    }
    [bool](& $condition)
}

function Hash([string]$path) { if (Test-Path $path) { (Get-FileHash $path).Hash } }

# For f): is the app's overlay window shown, wholly on one screen, and which process owns the foreground window.
# For g): a picture of a window and its size.
Add-Type -ReferencedAssemblies System.Drawing, Accessibility -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class ReleaseCheckWin {
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT Monitor, Work; public int Flags; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);

    public static bool OverlayShown(int pid) {
        SetThreadDpiAwarenessContext(new IntPtr(-4)); // per-monitor v2: window and screen in the same physical pixels
        for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, "PeekFPS Overlay")) != IntPtr.Zero; ) {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner != pid) continue;
            RECT r;
            MONITORINFO m = new MONITORINFO();
            m.cbSize = Marshal.SizeOf(m);
            IntPtr mon = MonitorFromWindow(h, 0); // 0 = null when the window is on no screen
            return IsWindowVisible(h) && GetWindowRect(h, out r) && r.Right > r.Left && r.Bottom > r.Top
                && mon != IntPtr.Zero && GetMonitorInfo(mon, ref m)
                && r.Left >= m.Monitor.Left && r.Top >= m.Monitor.Top && r.Right <= m.Monitor.Right && r.Bottom <= m.Monitor.Bottom;
        }
        return false;
    }

    // Saves the window as PNG (PrintWindow, so also when covered); returns its width and height in WPF units (1/96 inch).
    public static double[] SaveWindow(IntPtr h, string path) {
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        RECT r;
        GetWindowRect(h, out r);
        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
        using (var bmp = new System.Drawing.Bitmap(w, ht)) {
            using (var g = System.Drawing.Graphics.FromImage(bmp)) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); }
            bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
        double scale = GetDpiForWindow(h) / 96.0;
        return new[] { w / scale, ht / scale };
    }

    // For h): the overlay's distance to the edges of its screen's work area (left, top, right, bottom) in physical pixels.
    public static int[] OverlayEdges(int pid) {
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, "PeekFPS Overlay")) != IntPtr.Zero; ) {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner != pid || !IsWindowVisible(h)) continue;
            RECT r;
            MONITORINFO m = new MONITORINFO();
            m.cbSize = Marshal.SizeOf(m);
            if (!GetWindowRect(h, out r) || !GetMonitorInfo(MonitorFromWindow(h, 2), ref m)) continue;
            return new[] { r.Left - m.Work.Left, r.Top - m.Work.Top, m.Work.Right - r.Right, m.Work.Bottom - r.Bottom };
        }
        return null;
    }

    public static int ForegroundPid() {
        uint pid;
        GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        return (int)pid;
    }

    // For j): presses Ctrl+Shift+O as the keyboard would (this script runs elevated like the app, so the input reaches it).
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    public static void PressHotkey() {
        byte[] keys = { 0x11, 0x10, 0x4F }; // Ctrl, Shift, O
        foreach (var k in keys) keybd_event(k, 0, 0, UIntPtr.Zero);
        for (int i = keys.Length - 1; i >= 0; i--) keybd_event(keys[i], 0, 2, UIntPtr.Zero);
    }

    // For k): is a window of this process with this title on screen; and the Esc key as the keyboard would send it.
    public static bool WindowShown(int pid, string title) {
        for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, title)) != IntPtr.Zero; ) {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            if (owner == pid && IsWindowVisible(h)) return true;
        }
        return false;
    }
    public static void PressEscape() {
        keybd_event(0x1B, 0, 0, UIntPtr.Zero);
        keybd_event(0x1B, 0, 2, UIntPtr.Zero);
    }

    // For g): the window's centre in physical pixels (x, y).
    public static double[] Centre(IntPtr h) {
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        RECT r;
        GetWindowRect(h, out r);
        return new[] { (r.Left + r.Right) / 2.0, (r.Top + r.Bottom) / 2.0 };
    }

    // For h): the overlay's window rectangle (left, top, right, bottom), physical pixels; null when not shown.
    public static int[] OverlayRect(int pid) {
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, null, "PeekFPS Overlay")) != IntPtr.Zero; ) {
            uint owner;
            GetWindowThreadProcessId(h, out owner);
            RECT r;
            if (owner == pid && IsWindowVisible(h) && GetWindowRect(h, out r)) return new[] { r.Left, r.Top, r.Right, r.Bottom };
        }
        return null;
    }

    // For h): in a screenshot of the overlay's rectangle, how many pixels each corner (TL, TR, BR, BL) is from the first
    // pixel painted in the background colour, walking diagonally inwards; 0 = painted from the very first pixel.
    // Optionally saves a 20x close-up of the 16x16 pixels at the top-left corner.
    public static int[] CornerGaps(int[] r, int bg, string closeUp) {
        SetThreadDpiAwarenessContext(new IntPtr(-4));
        int w = r[2] - r[0], h = r[3] - r[1];
        using (var bmp = new System.Drawing.Bitmap(w, h)) {
            using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(r[0], r[1], 0, 0, bmp.Size);
            if (closeUp != null) {
                using (var z = new System.Drawing.Bitmap(320, 320))
                using (var g = System.Drawing.Graphics.FromImage(z)) {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(bmp, new System.Drawing.Rectangle(0, 0, 320, 320), new System.Drawing.Rectangle(0, 0, 16, 16), System.Drawing.GraphicsUnit.Pixel);
                    z.Save(closeUp, System.Drawing.Imaging.ImageFormat.Png);
                }
            }
            var gaps = new int[4];
            int[][] corners = { new[] { 0, 0, 1, 1 }, new[] { w - 1, 0, -1, 1 }, new[] { w - 1, h - 1, -1, -1 }, new[] { 0, h - 1, 1, -1 } };
            for (int c = 0; c < 4; c++) {
                int x = corners[c][0], y = corners[c][1], d = 0;
                while (d < 8 && (bmp.GetPixel(x, y).ToArgb() & 0xFFFFFF) != bg) { x += corners[c][2]; y += corners[c][3]; d++; }
                gaps[c] = d;
            }
            return gaps;
        }
    }
}

// For i): the installer's wizard. Its controls are Delphi windows that UI Automation shows only as panes, so lists are
// read through MSAA and buttons and check boxes are clicked with window messages, as a mouse click would.
public static class Wizard {
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object acc);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, ref RECT r);

    static Accessibility.IAccessible Acc(IntPtr h) {
        Guid iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");
        object o;
        AccessibleObjectFromWindow(h, 0xFFFFFFFC, ref iid, out o);
        return (Accessibility.IAccessible)o;
    }

    // Items of a check list box (check boxes or radio buttons): "name|checked|enabled".
    public static string[] Items(IntPtr h) {
        var a = Acc(h);
        var list = new System.Collections.Generic.List<string>();
        for (int i = 1; i <= a.accChildCount; i++) {
            int st = (int)a.get_accState(i);
            list.Add(a.get_accName(i) + "|" + ((st & 0x10) != 0) + "|" + ((st & 0x1) == 0));
        }
        return list.ToArray();
    }

    // A click on the check box at the left end of the item's row.
    public static void Toggle(IntPtr h, int index) {
        var r = new RECT();
        SendMessage(h, 0x198, new IntPtr(index), ref r); // LB_GETITEMRECT
        var at = new IntPtr(((r.T + r.B) / 2 << 16) | (r.L + 10));
        SendMessage(h, 0x201, new IntPtr(1), at); // WM_LBUTTONDOWN
        SendMessage(h, 0x202, IntPtr.Zero, at);   // WM_LBUTTONUP
    }

    public static void Click(IntPtr button) { SendMessage(button, 0xF5, IntPtr.Zero, IntPtr.Zero); } // BM_CLICK
}
'@

function NewLogText([long]$from) {
    if (-not (Test-Path $log)) { return '' }
    $bytes = [IO.File]::ReadAllBytes($log)
    if ($bytes.Length -lt $from) { $from = 0 } # the log was cleared when it grew past 1 MB
    [Text.Encoding]::UTF8.GetString($bytes, $from, $bytes.Length - $from)
}

$running = @(Get-Process PeekFPS, FPSMonitor -ErrorAction SilentlyContinue)
$wasRunning = $running.Count -gt 0
if ($wasRunning) { $running | Stop-Process -Force; Start-Sleep 1 } # the installer cannot replace a running exe

# The real settings may still be under the old name; a1) moves them.
$settingsBefore = Hash $(if (Test-Path $settings) { $settings } else { "$env:APPDATA\FPSMonitor\settings.json" })

# a0) An update from 1.5.0, the last version named FPSMonitor, once with start with Windows off and once on. Each pass
# installs 1.5.0 with its data in a throwaway APPDATA and both old ETW sessions running (and, when on, the startup task
# exactly as 1.5.0 writes it), then this setup over it; its "PeekFPS.exe --migrate" step inherits that APPDATA.
# The startup task is the real one; afterwards it is as the user had it (on = the PeekFPS task for the installed exe).
# PowerShell unrolls a function's array, and one task alone (a CimInstance) has no Count: callers wrap it in @().
function StartupTasks { Get-ScheduledTask -TaskPath '\' | Where-Object { $_.TaskName -in 'PeekFPS', 'FPSMonitor' } }
# Since 1.8.0 start with Windows is also the Run entry (the launcher) and Task Manager's enabled/disabled mark.
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$approvedKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run'
function RunEntry { (Get-ItemProperty $runKey -Name PeekFPS -ErrorAction SilentlyContinue).PeekFPS }
function Approved { (Get-ItemProperty $approvedKey -Name PeekFPS -ErrorAction SilentlyContinue).PeekFPS }
function Remove-StartupTasks {
    foreach ($n in 'PeekFPS', 'FPSMonitor') { Unregister-ScheduledTask -TaskName $n -Confirm:$false -ErrorAction SilentlyContinue }
    Remove-ItemProperty $runKey -Name PeekFPS -ErrorAction SilentlyContinue
    Remove-ItemProperty $approvedKey -Name PeekFPS -ErrorAction SilentlyContinue
}
# Task Manager's "disabled" mark: 03 and a time stamp (02 = enabled).
function Set-Approved([byte]$first) {
    # Never New-Item -Force on an existing key: it recreates it and drops every other app's enabled/disabled mark.
    if (-not (Test-Path $approvedKey)) { New-Item $approvedKey | Out-Null }
    Set-ItemProperty $approvedKey -Name PeekFPS -Type Binary -Value ([byte[]](@($first, 0, 0, 0) + [BitConverter]::GetBytes([DateTime]::Now.ToFileTime())))
}

# Creates the startup task as the app does (Autostart.TaskXml, the same in 1.5.0); $true when schtasks succeeded.
function New-StartupTask([string]$name, [string]$exe) {
    $user = [Security.SecurityElement]::Escape([Security.Principal.WindowsIdentity]::GetCurrent().Name)
    $xml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>$user</UserId></LogonTrigger></Triggers>
  <Principals>
    <Principal id="Author"><UserId>$user</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal>
  </Principals>
  <Settings>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
  </Settings>
  <Actions Context="Author">
    <Exec><Command>$([Security.SecurityElement]::Escape($exe))</Command><Arguments>--tray</Arguments></Exec>
  </Actions>
</Task>
"@
    $file = Join-Path $env:TEMP "peekfps-task-$PID.xml"
    [IO.File]::WriteAllText($file, $xml, [Text.Encoding]::Unicode)
    try { schtasks /create /f /tn $name /xml $file | Out-Null; $LASTEXITCODE -eq 0 } finally { Remove-Item $file }
}

# One update from 1.5.0; returns what it left behind.
function Update-From150([bool]$autostart) {
    $tmp = Join-Path $env:TEMP "peekfps-upgrade-$PID"
    Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
    New-Item -ItemType Directory "$tmp\FPSMonitor" -Force | Out-Null
    Set-Content "$tmp\FPSMonitor\settings.json" '{ "FontSize": 20 }' -Encoding ASCII
    Set-Content "$tmp\FPSMonitor\error.log" 'old log' -Encoding ASCII
    $old = 'FPSMonitor', 'FPSMonitorSelfTest'
    try {
        Remove-StartupTasks
        $p = Start-Process $oldSetup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
        if ($p.ExitCode) { throw "1.5.0 setup çıkış kodu $($p.ExitCode)" }
        $dir = (Get-ItemProperty $uninstallKey).InstallLocation.TrimEnd('\')
        if ($autostart -and -not (New-StartupTask FPSMonitor "$dir\FPSMonitor.exe")) { throw '1.5.0 görevi oluşturulamadı' }
        foreach ($s in $old) { logman start $s -ets -o "$tmp\$s.etl" -p Microsoft-Windows-Kernel-Process | Out-Null }
        $realAppData = $env:APPDATA
        $env:APPDATA = $tmp
        try { $p = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru }
        finally { $env:APPDATA = $realAppData }
        if ($p.ExitCode) { throw "setup çıkış kodu $($p.ExitCode)" }
        $menu = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs"
        [pscustomobject]@{
            Dir      = $dir
            Tasks    = @(StartupTasks)
            Run      = RunEntry
            Moved    = (Test-Path "$tmp\PeekFPS\error.log") -and -not (Test-Path "$tmp\FPSMonitor") -and
                       (Get-Content "$tmp\PeekFPS\settings.json" -Raw -ErrorAction SilentlyContinue) -match '"FontSize": 20'
            OldLinks = @("$menu\FPSMonitor.lnk", "$env:PUBLIC\Desktop\FPSMonitor.lnk" | Where-Object { Test-Path $_ }).Count
            NewLink  = Test-Path "$menu\PeekFPS.lnk"
            Sessions = @(Sessions | Where-Object { $_ -in $old })
            Entries  = @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall' |
                ForEach-Object { Get-ChildItem $_ } | ForEach-Object { (Get-ItemProperty $_.PSPath).DisplayName } | Where-Object { $_ -match 'FPSMonitor|PeekFPS' })
            OldExe   = Test-Path "$dir\FPSMonitor.exe"
        }
    }
    finally {
        foreach ($s in Sessions | Where-Object { $_ -in $old }) { logman stop $s -ets | Out-Null }
        Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
    }
}

$hadTask = @(StartupTasks).Count -gt 0
$approvedBefore = Approved # put back at the end, byte for byte
Check 'a0a) 1.5.0 üzerine, otomatik başlatma kapalıyken' {
    if (-not (Test-Path $oldSetup)) { return $false, "1.5.0 setup yok: $oldSetup" }
    $r = Update-From150 $false
    return ($r.Tasks.Count -eq 0 -and -not $r.Run),
        "güncellemeden sonra görev: $(if ($r.Tasks.Count) { $r.Tasks.TaskName -join ', ' } else { 'yok' }), Run kaydı: $(if ($r.Run) { $r.Run } else { 'yok' })"
}
Check 'a0b) 1.5.0 üzerine, otomatik başlatma açıkken' {
    if (-not (Test-Path $oldSetup)) { return $false, "1.5.0 setup yok: $oldSetup" }
    try {
        $r = Update-From150 $true
        $t = $r.Tasks | Where-Object { $_.TaskName -eq 'PeekFPS' }
        $a = if ($t) { $t.Actions[0] }
        # The 1.5.0 logon task becomes the 1.8.0 pair: an on-demand task (no trigger) and the launcher in the Run key.
        $taskOk = $r.Tasks.Count -eq 1 -and $t -and $a.Execute -eq "$($r.Dir)\PeekFPS.exe" -and $a.Arguments -eq '--tray' -and
            $t.Principal.RunLevel -eq 'Highest' -and @($t.Triggers | Where-Object { $_ }).Count -eq 0 -and $r.Run -eq "`"$($r.Dir)\PeekFPSStart.exe`""
        $ok = $taskOk -and $r.Moved -and $r.OldLinks -eq 0 -and $r.NewLink -and $r.Sessions.Count -eq 0 -and "$($r.Entries)" -eq 'PeekFPS' -and -not $r.OldExe
        return $ok, ("görevler: $($r.Tasks.TaskName -join ', '); PeekFPS: $($a.Execute) $($a.Arguments), yetki $($t.Principal.RunLevel), " +
            "tetikleyici: $(@($t.Triggers | Where-Object { $_ }).Count), Run: $($r.Run); " +
            "ayarlar ve error.log taşındı: $($r.Moved); eski kısayol: $($r.OldLinks), PeekFPS kısayolu: $($r.NewLink); " +
            "kalan eski oturum: $($r.Sessions -join ', '); kaldırma kaydı: $($r.Entries -join ', '); FPSMonitor.exe kaldı: $($r.OldExe)")
    }
    finally {
        if (-not $hadTask) { Remove-StartupTasks }
        elseif (-not (Get-ScheduledTask -TaskPath '\' -TaskName PeekFPS -ErrorAction SilentlyContinue)) {
            New-StartupTask PeekFPS "$((Get-ItemProperty $uninstallKey).InstallLocation.TrimEnd('\'))\PeekFPS.exe" | Out-Null
        }
    }
}

Check 'a1) Sessiz kurulum, kurulu exe sürümü' {
    if (-not (Test-Path $setup)) { return $false, "setup yok: $setup" }
    $p = Start-Process $setup -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait -PassThru
    if ($p.ExitCode) { return $false, "setup çıkış kodu $($p.ExitCode)" }
    $script:dir = (Get-ItemProperty $uninstallKey).InstallLocation.TrimEnd('\')
    $script:exe = "$script:dir\PeekFPS.exe"
    $v = ([version](Get-Item $script:exe).VersionInfo.FileVersion).ToString(3)
    return ($v -eq $version), "$script:exe sürüm $v (beklenen $version)"
}
Check 'a2) Ayar dosyası korundu' {
    if (-not $settingsBefore) { return $null, "ayar dosyası yok: $settings" }
    return ((Hash $settings) -eq $settingsBefore), 'kurulumdan önce ve sonra SHA256 aynı mı'
}

Check 'b) Kurulu exe ile --selftest' {
    $p = Start-App '--selftest'
    $p.WaitForExit()
    $summary = (Get-Content "$data\selftest.txt" -Encoding UTF8 | Select-String '^Sonuç').Line
    return ($p.ExitCode -eq 0), "$($p.ExitCode) kaldı; $summary"
}

Check 'c1) Zorla öldürünce PresentMon 2 sn içinde kapanıyor' {
    $script:app = Start-App '--tray'
    if (-not (WaitFor { (PresentMons).Count -gt 0 } 15)) { return $false, 'PresentMon 15 sn içinde başlamadı' }
    Start-Sleep 2
    $ids = (PresentMons).Id
    Stop-Process -Id $script:app.Id -Force
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $gone = WaitFor { -not (Get-Process -Id $ids -ErrorAction SilentlyContinue) } 2
    $script:leftover = (Sessions) -contains 'PeekFPS'
    $detail = if ($gone) { 'PresentMon {0:0.0} sn içinde kapandı' -f $clock.Elapsed.TotalSeconds } else { 'PresentMon 2 sn sonra hâlâ açık' }
    return $gone, $detail
}
Check 'c2) Yeniden açınca kalıntı oturum temizlenip PresentMon başlıyor' {
    $logBefore = if (Test-Path $log) { (Get-Item $log).Length } else { 0 }
    $script:app = Start-App '--tray'
    $was = if ($script:leftover) { 'vardı' } else { 'yoktu' }
    if (-not (WaitFor { (PresentMons).Count -gt 0 } 15)) { return $false, "PresentMon 15 sn içinde başlamadı (kalıntı oturum $was)" }
    Start-Sleep 5
    $alive = (PresentMons).Count -gt 0
    $session = (Sessions) -contains 'PeekFPS'
    $errors = (NewLogText $logBefore) -match 'ETW|PresentMon exited'
    return ($alive -and $session -and -not $errors),
        "kalıntı oturum $was; 5 sn sonra PresentMon açık: $alive, PeekFPS oturumu: $session, hata kaydında ETW hatası: $errors"
}
Check 'c3) Normal kapanınca PeekFPS ETW oturumu kalmıyor' {
    (Start-App '--quit').WaitForExit()
    if (-not $script:app.WaitForExit(15000)) { return $false, 'uygulama 15 sn içinde kapanmadı' }
    $pmGone = WaitFor { (PresentMons).Count -eq 0 } 2
    $left = Sessions
    $detail = if ($left.Count) { "kalan oturum: $($left -join ', ')" } else { 'oturum yok' }
    return ($left.Count -eq 0 -and $pmGone), "$detail; PresentMon kapandı: $pmGone"
}

Check 'd) Otomatik başlatma: Run kaydı başlatıcıyı, o da görevi açar' {
    $t = Get-ScheduledTask -TaskPath '\' -TaskName PeekFPS -ErrorAction SilentlyContinue
    if (-not $t) { return $false, 'görev yok (setup''ta "Windows açılınca arka planda başlat" kapalı mı?)' }
    $a = $t.Actions[0]
    $run = RunEntry
    $launcher = "$script:dir\PeekFPSStart.exe"
    $info = (Get-Item $launcher -ErrorAction SilentlyContinue).VersionInfo
    # Only the user's Run entry, never an elevated exe in a Run key (that would ask UAC at every logon).
    $others = @('HKCU:\Software\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' |
        ForEach-Object { (Get-ItemProperty $_).PSObject.Properties | Where-Object { "$($_.Value)" -like '*PeekFPS*' -and $_.Name -ne 'PeekFPS' } })
    $ok = $t.Principal.RunLevel -eq 'Highest' -and $a.Execute -eq $script:exe -and $a.Arguments -eq '--tray' -and @($t.Triggers | Where-Object { $_ }).Count -eq 0 -and
        $run -eq "`"$launcher`"" -and $info.FileDescription -eq 'PeekFPS' -and $info.ProductName -eq 'PeekFPS' -and $others.Count -eq 0
    return $ok, ("görev: en yüksek yetki $($t.Principal.RunLevel), tetikleyici $(@($t.Triggers | Where-Object { $_ }).Count), komut $($a.Execute) $($a.Arguments); " +
        "Run: $run; başlatıcı açıklaması/ürün: $($info.FileDescription)/$($info.ProductName); başka Run kaydı: $($others.Count)")
}

Check 'e) Bozuk ayar dosyası (geçici APPDATA)' {
    $tmp = Join-Path $env:TEMP "peekfps-check-$PID"
    New-Item -ItemType Directory "$tmp\PeekFPS" -Force | Out-Null
    Set-Content "$tmp\PeekFPS\settings.json" '{ "FontSize": 20, ' -Encoding ASCII
    $real = Hash $settings
    $p = Start-App '--tray' $tmp
    Start-Sleep 6
    $alive = -not $p.HasExited
    $bak = Test-Path "$tmp\PeekFPS\settings.json.bak"
    $crash = (Test-Path "$tmp\PeekFPS\error.log") -and (Select-String -Path "$tmp\PeekFPS\error.log" -Pattern ' (crash|UI|task) \|' -Quiet)
    (Start-App '--quit').WaitForExit()
    $closed = $p.WaitForExit(15000)
    $untouched = (Hash $settings) -eq $real
    Remove-Item -Recurse -Force $tmp
    return ($alive -and $bak -and -not $crash -and $closed -and $untouched),
        "6 sn sonra açık: $alive, .bak oluştu: $bak, hata kaydında çökme: $crash, kapandı: $closed, gerçek ayarlar aynı: $untouched"
}

if ($AutoGame -and -not $NoGame) {
    # Windows of this check may have come to the front since the game started.
    Add-Type -AssemblyName Microsoft.VisualBasic
    $cs2 = Get-Process cs2 -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($cs2) { try { [Microsoft.VisualBasic.Interaction]::AppActivate($cs2.Id) } catch { } }
}
if (-not $NoGame) { Write-Host 'f) Oyunu pencereli olarak öne getirin (en fazla 2 dk bekler; oyun 3 sn kesintisiz önde kalınca 60 sn ölçer).' -ForegroundColor Yellow }
# Measured while the installed app runs, so its overlay is in the screenshot; the probe uses its own ETW session.
# For the screenshot the overlay shows GPU power, 1% low and warning colors: the settings file is copied first
# and put back byte for byte once the app has closed (removed if there was none).
# Started with --tray so the settings window cannot cover the game. The probe measures once the game has been in front
# for 3 s without a break. Once a second this records whether the overlay is shown and which process is in front:
# over the 60 s measurement the game must be in front for at least 45 s, and the overlay shown at least 95 % of that
# time (other windows coming to the front for a few seconds do not fail it).
Check 'f) Uygulama açıkken --fpsprobe 60: "--" oranı %0, overlay oyunun önünde' {
    if ($NoGame) { return $null, 'atlandı (gerekmiyor)' }
    $shot = "$root\dist\fpsprobe-$version.png"
    Remove-Item "$data\fpsprobe.txt", "$data\fpsprobe.png", $shot -ErrorAction SilentlyContinue
    $backup = "$settings.release-check"
    $had = Test-Path $settings
    if ($had) { Copy-Item $settings $backup -Force }
    try {
        $s = if ($had) { Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json } else { New-Object PSObject }
        foreach ($box in 'GpuPower', 'OnePercentLow', 'WarningColors') { $s | Add-Member -NotePropertyName $box -NotePropertyValue $true -Force }
        New-Item -ItemType Directory $data -Force | Out-Null
        $s | ConvertTo-Json -Depth 10 | Set-Content $settings -Encoding UTF8

        $script:app = Start-App '--tray'
        if (-not (WaitFor { (PresentMons).Count -gt 0 } 15)) { return $false, 'uygulamanın PresentMon''u 15 sn içinde başlamadı' }
        $appPm = (PresentMons).Id
        $p = Start-App '--fpsprobe 60'
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $seen = New-Object System.Collections.Generic.List[object]
        while (-not $p.WaitForExit(1000)) {
            if ($clock.Elapsed.TotalMinutes -ge 4) { $p.Kill(); return $false, '4 dk içinde bitmedi' }
            $front = [ReleaseCheckWin]::ForegroundPid()
            $seen.Add([pscustomobject]@{ T = $clock.Elapsed.TotalSeconds; Overlay = [ReleaseCheckWin]::OverlayShown($script:app.Id)
                Pid = $front; Name = (Get-Process -Id $front -ErrorAction SilentlyContinue).ProcessName })
        }
        # The measurement is the probe's last 60 s; 2 s off each end for the game wait before it and the report after it.
        $end = $clock.Elapsed.TotalSeconds
        $measured = @($seen | Where-Object { $_.T -ge $end - 58 -and $_.T -le $end - 2 })
        # Every PresentMon of the app still runs and its session is still there.
        $kept = @(Get-Process -Id $appPm -ErrorAction SilentlyContinue).Count -eq @($appPm).Count -and ((Sessions) -contains 'PeekFPS')
        (Start-App '--quit').WaitForExit()
        $closed = $script:app.WaitForExit(15000)
    }
    finally {
        # An early return leaves the app open: close it first so it cannot save over the restored file.
        if ($script:app -and -not $script:app.HasExited) { (Start-App '--quit').WaitForExit(); $script:app.WaitForExit(15000) | Out-Null }
        if ($had) { Move-Item $backup $settings -Force } else { Remove-Item $settings -ErrorAction SilentlyContinue }
    }
    if (Test-Path "$data\fpsprobe.png") { Copy-Item "$data\fpsprobe.png" $shot }
    $lines = Get-Content "$data\fpsprobe.txt" -Encoding UTF8 | Select-Object -Skip 1 | Where-Object { $_ -notmatch '^Ekran görüntüsü' }
    $shotText = if (Test-Path $shot) { $shot } else { 'alınmadı' }
    $gamePid = if (($lines -join "`n") -match 'Süreç: .+ \(pid (\d+)\)') { [int]$Matches[1] }
    $inFront = @($measured | Where-Object { $gamePid -and $_.Pid -eq $gamePid })
    $shown = @($inFront | Where-Object { $_.Overlay }).Count
    $gameInFront = $inFront.Count -ge 45 # one sample a second
    $overlay = $inFront.Count -gt 0 -and $shown -ge 0.95 * $inFront.Count
    # Seconds per foreground process (one sample a second), most first.
    $fronts = @($measured | Group-Object { if ($_.Name) { $_.Name } else { "pid $($_.Pid)" } } | Sort-Object Count -Descending |
        ForEach-Object { "$($_.Name) $($_.Count) sn" })
    $frontText = if ($fronts.Count) { $fronts -join ', ' } else { 'ölçülmedi' }
    return ($p.ExitCode -eq 0 -and $kept -and $closed -and $overlay -and $gameInFront),
        ("$($lines -join '; '); overlay görünür: $(if ($overlay) { 'evet' } else { 'hayır' }) (oyun öndeyken $shown/$($inFront.Count) sn); " +
         "öndeki süreç: $frontText; uygulamanın PresentMon'u ve oturumu yerinde: $kept; ekran görüntüsü: $shotText")
}

# g) The settings window of the installed app, used through UI Automation: opens in Standard, Advanced, one sensor group
# closed and opened, a search for "Core", back to Standard. Each mode is saved as a picture and must fit a 1280x720 screen.
# The settings file is put back as in f).
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$Auto = [Windows.Automation.AutomationElement]
function Where-Uia($property, $value) { New-Object Windows.Automation.PropertyCondition($property, $value) }
function ById($element, [string]$id) { $element.FindFirst('Descendants', (Where-Uia ($Auto::AutomationIdProperty) $id)) }
function Expanders($element) { @($element.FindAll('Descendants', (Where-Uia ($Auto::ClassNameProperty) 'Expander'))) }
Check 'g) Ayar penceresi: Standart → Gelişmiş → Standart, merkez, grup, arama, 1280x720' {
    $backup = "$settings.release-check"
    $had = Test-Path $settings
    if ($had) { Copy-Item $settings $backup -Force }
    try {
        $s = if ($had) { Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json } else { New-Object PSObject }
        $s | Add-Member -NotePropertyName Advanced -NotePropertyValue $false -Force
        New-Item -ItemType Directory $data -Force | Out-Null
        $s | ConvertTo-Json -Depth 10 | Set-Content $settings -Encoding UTF8

        $script:app = Start-App ''
        $script:win = $null
        $found = WaitFor {
            $script:win = @($Auto::RootElement.FindAll('Children', (Where-Uia ($Auto::ProcessIdProperty) $script:app.Id)) |
                Where-Object { ById $_ 'StandardRadio' }) | Select-Object -First 1
            [bool]$script:win
        } 20
        if (-not $found) { return $false, 'ayar penceresi 20 sn içinde açılmadı' }
        $win = $script:win
        $h = [IntPtr]$win.Current.NativeWindowHandle
        $sizes = @{}
        $script:shots = @()
        function Shot([string]$mode) {
            Start-Sleep 1 # layout and render after the switch
            $file = "$root\dist\window-$version-$mode.png"
            $size = [ReleaseCheckWin]::SaveWindow($h, $file)
            $sizes[$mode] = '{0:0}x{1:0}' -f $size[0], $size[1]
            $script:shots += $file
            $size[0] -le 1280 -and $size[1] -le 720
        }
        function Pick([string]$id) { (ById $win $id).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select() }

        # The start-with-Windows box moved to the installer in 1.8.0.
        $noAutostartBox = -not (ById $win 'AutostartBox')
        $fitStandard = Shot 'Standard'
        # The window grows and shrinks around its centre (it opens centred, so nothing has to be pulled back on screen).
        $centres = @(, [ReleaseCheckWin]::Centre($h))
        Pick 'AdvancedRadio'
        if (-not (WaitFor { (Expanders $win).Count -gt 0 } 20)) { return $false, 'Gelişmiş: sensör grupları 20 sn içinde gelmedi' }
        $fitAdvanced = Shot 'Advanced'
        $centres += , [ReleaseCheckWin]::Centre($h)
        # The search waits for a filled list: sensor rows present and their number steady for 1 s.
        function SensorBoxes { @((ById $win 'Sensors').FindAll('Descendants', (Where-Uia ($Auto::ControlTypeProperty) ([Windows.Automation.ControlType]::CheckBox)))) }
        $script:filled = 0
        WaitFor {
            $n = (SensorBoxes).Count
            $steady = $n -gt 0 -and $n -eq $script:filled
            $script:filled = $n
            if (-not $steady) { Start-Sleep -Milliseconds 900 }
            $steady
        } 20 | Out-Null

        $pattern = [Windows.Automation.ExpandCollapsePattern]::Pattern
        $group = Expanders $win | Where-Object { $_.GetCurrentPattern($pattern).Current.ExpandCollapseState -eq 'Expanded' } | Select-Object -First 1
        $toggled = $false
        if ($group) {
            $ec = $group.GetCurrentPattern($pattern)
            $ec.Collapse()
            $collapsed = WaitFor { $ec.Current.ExpandCollapseState -eq 'Collapsed' } 3
            $ec.Expand()
            $toggled = $collapsed -and (WaitFor { $ec.Current.ExpandCollapseState -eq 'Expanded' } 3)
        }
        $groupName = if ($group) { $group.Current.Name } else { 'açık grup yok' }

        (ById $win 'Search').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Core')
        $script:hits = @()
        WaitFor {
            $script:hits = @(SensorBoxes | Where-Object { $_.Current.Name -match 'Core' })
            $script:hits.Count -gt 0
        } 5 | Out-Null

        Pick 'StandardRadio'
        $back = WaitFor { -not ($x = ById $win 'Search') -or $x.Current.IsOffscreen } 5
        $fitBack = Shot 'Standard'
        $centres += , [ReleaseCheckWin]::Centre($h)
        $moved = 0
        for ($i = 1; $i -lt $centres.Count; $i++) {
            $moved = [Math]::Max($moved, [Math]::Max([Math]::Abs($centres[$i][0] - $centres[0][0]), [Math]::Abs($centres[$i][1] - $centres[0][1])))
        }
        $centred = $moved -le 2

        (Start-App '--quit').WaitForExit()
        $closedApp = $script:app.WaitForExit(15000)
    }
    finally {
        if ($script:app -and -not $script:app.HasExited) { (Start-App '--quit').WaitForExit(); $script:app.WaitForExit(15000) | Out-Null }
        if ($had) { Move-Item $backup $settings -Force } else { Remove-Item $settings -ErrorAction SilentlyContinue }
    }
    $ok = $fitStandard -and $fitAdvanced -and $fitBack -and $toggled -and $script:hits.Count -gt 0 -and $back -and $closedApp -and $centred -and $noAutostartBox
    $centreText = ($centres | ForEach-Object { '{0:0.#},{1:0.#}' -f $_[0], $_[1] }) -join ' → '
    return $ok, ("Standart $($sizes['Standard']), Gelişmiş $($sizes['Advanced']) (en çok 1280x720); merkez $centreText (en çok 2 px kayma, kayma $moved); " +
        "grup '$groupName' kapandı ve açıldı: $toggled; liste $script:filled satır doldu, 'Core' araması: $($script:hits.Count) sonuç; " +
        "Standart'a dönünce panel gizli: $back; otomatik başlatma kutusu yok: $noAutostartBox; kapandı: $closedApp; " +
        "ekran görüntüsü: $(($script:shots | Select-Object -Unique) -join ', ')")
}

# h) Instead of f) when no game is needed: the overlay is shown on the desktop ("Always") and each preset button of the
# settings window is pressed. Each must put the overlay flush against the edges of its screen (work area, so above the
# taskbar), in physical pixels, so it holds on any monitor and DPI. It starts from a dragged position, which must keep its
# gap until a preset replaces it. The settings file is put back as in f).
Check 'h) Hazır konumlar ekran kenarına bitişik, ilk pikselden boyalı (masaüstü)' {
    if (-not $NoGame) { return $null, 'atlandı (yalnız -NoGame ile)' }
    $backup = "$settings.release-check"
    $had = Test-Path $settings
    if ($had) { Copy-Item $settings $backup -Force }
    $out = @()
    try {
        $s = if ($had) { Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json } else { New-Object PSObject }
        # A solid background (100 %) is exactly #101010 on screen, so the first painted pixel can be found in a screenshot.
        foreach ($p in @{ Show = 1; X = 0.37; Y = 0.4; Free = $true; Advanced = $false; BackgroundOpacity = 100 }.GetEnumerator()) {
            $s | Add-Member -NotePropertyName $p.Key -NotePropertyValue $p.Value -Force
        }
        New-Item -ItemType Directory $data -Force | Out-Null
        $s | ConvertTo-Json -Depth 10 | Set-Content $settings -Encoding UTF8

        $script:app = Start-App ''
        $script:win = $null
        $found = WaitFor {
            $script:win = @($Auto::RootElement.FindAll('Children', (Where-Uia ($Auto::ProcessIdProperty) $script:app.Id)) |
                Where-Object { ById $_ 'Pos_TL' }) | Select-Object -First 1
            [bool]$script:win
        } 20
        if (-not $found) { return $false, 'ayar penceresi 20 sn içinde açılmadı' }
        if (-not (WaitFor { $null -ne [ReleaseCheckWin]::OverlayEdges($script:app.Id) } 10)) { return $false, 'overlay 10 sn içinde masaüstünde görünmedi' }
        $e = [ReleaseCheckWin]::OverlayEdges($script:app.Id)
        $ok = $e[0] -gt 0 -and $e[1] -gt 0
        $out += "sürüklenmiş konum sol/üst/sağ/alt $($e -join '/') (boşluk korunmalı)"
        # The edges that must be 0 (0 left, 1 top, 2 right, 3 bottom); top-centre also has left and right within 1 px.
        # Then the screenshot: each corner on a touching side (0 TL, 1 TR, 2 BR, 3 BL) must be painted from its first pixel.
        $cornerNames = 'TL', 'TR', 'BR', 'BL'
        foreach ($p in @{ Name = 'Pos_TL'; Edges = 0, 1; Corners = 0, 1, 3 }, @{ Name = 'Pos_TC'; Edges = , 1; Corners = 0, 1 },
                       @{ Name = 'Pos_TR'; Edges = 2, 1; Corners = 0, 1, 2 }, @{ Name = 'Pos_BL'; Edges = 0, 3; Corners = 0, 3, 2 },
                       @{ Name = 'Pos_BR'; Edges = 2, 3; Corners = 1, 2, 3 }) {
            (ById $script:win $p.Name).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Milliseconds 1500
            $e = [ReleaseCheckWin]::OverlayEdges($script:app.Id)
            $r = [ReleaseCheckWin]::OverlayRect($script:app.Id)
            if (-not $e -or -not $r) { $ok = $false; $out += "$($p.Name): overlay yok"; continue }
            $closeUp = if ($p.Name -eq 'Pos_TL') { "$root\dist\corner-$version-TL.png" }
            $gaps = [ReleaseCheckWin]::CornerGaps($r, 0x101010, $closeUp)
            if ($closeUp) { $script:closeUp = $closeUp }
            $off = @($p.Edges | Where-Object { $e[$_] -ne 0 })
            $unpainted = @($p.Corners | Where-Object { $gaps[$_] -ne 0 })
            $ok = $ok -and $off.Count -eq 0 -and $unpainted.Count -eq 0 -and ($p.Name -ne 'Pos_TC' -or [Math]::Abs($e[0] - $e[2]) -le 1)
            $out += "$($p.Name) pencere $($e -join '/'), boyanmış ilk piksel köşede " + (($p.Corners | ForEach-Object { "$($cornerNames[$_]) $($gaps[$_])" }) -join ' ')
        }
        $out += "sol üst yakın çekim: $script:closeUp"
        $free = (Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json).Free
        $ok = $ok -and $free -eq $false
        $out += "kaydedilen Free: $free"
        (Start-App '--quit').WaitForExit()
        $ok = $ok -and $script:app.WaitForExit(15000)
    }
    finally {
        if ($script:app -and -not $script:app.HasExited) { (Start-App '--quit').WaitForExit(); $script:app.WaitForExit(15000) | Out-Null }
        if ($had) { Move-Item $backup $settings -Force } else { Remove-Item $settings -ErrorAction SilentlyContinue }
    }
    return $ok, ($out -join '; ')
}

# j) The hotkey changes the "When to show it?" choice itself: Always -> Never (window ticks it, overlay goes) -> Always,
# and a choice clicked in the window after the hotkey counts at once. Desktop, so no game is needed. Settings put back.
Check 'j) Kısayol görünme seçimini değiştirir, pencereden seçim hemen geçerli' {
    $backup = "$settings.release-check"
    $had = Test-Path $settings
    if ($had) { Copy-Item $settings $backup -Force }
    $out = @()
    try {
        $s = if ($had) { Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json } else { New-Object PSObject }
        foreach ($p in @{ Show = 1; ShowBefore = $null; Hotkey = 'Ctrl+Shift+O'; Advanced = $false; X = 0; Y = 0; Free = $false }.GetEnumerator()) {
            $s | Add-Member -NotePropertyName $p.Key -NotePropertyValue $p.Value -Force
        }
        New-Item -ItemType Directory $data -Force | Out-Null
        $s | ConvertTo-Json -Depth 10 | Set-Content $settings -Encoding UTF8

        $script:app = Start-App ''
        $script:win = $null
        $found = WaitFor {
            $script:win = @($Auto::RootElement.FindAll('Children', (Where-Uia ($Auto::ProcessIdProperty) $script:app.Id)) |
                Where-Object { ById $_ 'ShowNeverRadio' }) | Select-Object -First 1
            [bool]$script:win
        } 20
        if (-not $found) { return $false, 'ayar penceresi 20 sn içinde açılmadı' }
        function Ticked([string]$id) { (ById $script:win $id).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected }
        function Shown { $null -ne [ReleaseCheckWin]::OverlayRect($script:app.Id) }
        function Saved { (Get-Content $settings -Raw -Encoding UTF8 | ConvertFrom-Json).Show }
        $ok = WaitFor { Shown } 10
        $out += "başta Hep göster, overlay görünür: $ok"
        [ReleaseCheckWin]::PressHotkey()
        $hidden = WaitFor { (Ticked 'ShowNeverRadio') -and -not (Shown) -and (Saved) -eq 2 } 5
        $out += "kısayol: Gösterme işaretli, overlay gizli, dosyada Gösterme: $hidden"
        [ReleaseCheckWin]::PressHotkey()
        $back = WaitFor { (Ticked 'ShowAlwaysRadio') -and (Shown) -and (Saved) -eq 1 } 5
        $out += "kısayol yine: Hep göster işaretli, overlay görünür: $back"
        [ReleaseCheckWin]::PressHotkey()
        $hiddenAgain = WaitFor { -not (Shown) } 5
        (ById $script:win 'ShowAlwaysRadio').GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        $picked = WaitFor { (Shown) -and (Saved) -eq 1 } 5
        $out += "kısayolla gizlenince ($hiddenAgain) pencereden Hep göster: overlay görünür: $picked"
        $ok = $ok -and $hidden -and $back -and $hiddenAgain -and $picked
        (Start-App '--quit').WaitForExit()
        $ok = $ok -and $script:app.WaitForExit(15000)
    }
    finally {
        if ($script:app -and -not $script:app.HasExited) { (Start-App '--quit').WaitForExit(); $script:app.WaitForExit(15000) | Out-Null }
        if ($had) { Move-Item $backup $settings -Force } else { Remove-Item $settings -ErrorAction SilentlyContinue }
    }
    return $ok, ($out -join '; ')
}

# k) The opening animation (window title "PeekFPS Splash"; the settings window is "PeekFPS").
Check 'k) Açılış animasyonu: görünür, ardından ana pencere; Esc ile geçilir; ikinci başlatmada ve --tray''de yok' {
    function SplashShown($p) { [ReleaseCheckWin]::WindowShown($p.Id, 'PeekFPS Splash') }
    function MainShown($p) { [ReleaseCheckWin]::WindowShown($p.Id, 'PeekFPS') }
    function Close-App { (Start-App '--quit').WaitForExit(); $script:app.WaitForExit(15000) }
    $out = @()
    try {
        $script:app = Start-App ''
        $splash = WaitFor { SplashShown $script:app } 10
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $alone = $splash -and -not (MainShown $script:app)
        $main = WaitFor { MainShown $script:app } 15
        $seconds = $clock.Elapsed.TotalSeconds
        $gone = WaitFor { -not (SplashShown $script:app) } 3
        # 4.6 s of animation; more only while the app is still loading, then 10 s and the rest of the animation at most.
        $normal = $alone -and $main -and $gone -and $seconds -ge 4 -and $seconds -le 12
        $out += 'normal: splash {0}, ana pencere {1:0.0} sn sonra {2}, splash kapandı {3}' -f $splash, $seconds, $main, $gone

        $second = Start-App ''
        $again = WaitFor { (SplashShown $second) -or (SplashShown $script:app) } 3
        $secondEnded = $second.WaitForExit(10000)
        $out += "ikinci başlatmada splash: $again, kapandı: $secondEnded"
        $closed = Close-App

        $script:app = Start-App ''
        $front = (WaitFor { SplashShown $script:app } 10) -and (WaitFor { [ReleaseCheckWin]::ForegroundPid() -eq $script:app.Id } 2)
        Start-Sleep -Milliseconds 700
        $clock = [Diagnostics.Stopwatch]::StartNew()
        [ReleaseCheckWin]::PressEscape()
        $skipped = WaitFor { MainShown $script:app } 2
        $out += 'Esc (splash önde: {0}): ana pencere {1:0.0} sn içinde {2}' -f $front, $clock.Elapsed.TotalSeconds, $skipped
        $closed = (Close-App) -and $closed

        $script:app = Start-App '--tray'
        $trayWindow = WaitFor { (SplashShown $script:app) -or (MainShown $script:app) } 7
        $alive = -not $script:app.HasExited
        $out += "--tray: 7 sn içinde splash ya da pencere: $trayWindow, uygulama açık: $alive"
        $closed = (Close-App) -and $closed
    }
    finally {
        if ($script:app -and -not $script:app.HasExited) { Close-App | Out-Null }
    }
    return ($normal -and -not $again -and $secondEnded -and $front -and $skipped -and -not $trayWindow -and $alive -and $closed), ($out -join '; ')
}

# i) This setup's own wizard over the installed app (same version, so Repair is the choice), driven as a user would,
# in English so the texts are known. Messages boxes of the setup count as questions; none may appear.
function Visible($w, [string]$cls) { @($w.FindAll('Descendants', (Where-Uia ($Auto::ClassNameProperty) $cls)) | Where-Object { -not $_.Current.IsOffscreen }) }
function Hwnd($e) { [IntPtr]$e.Current.NativeWindowHandle }
function WizardButton($w, [string]$name) { Visible $w 'TNewButton' | Where-Object { $_.Current.Name -match "^&?$name" -and $_.Current.IsEnabled } | Select-Object -First 1 }
# A message box is owned by the wizard, so UI Automation lists it under the wizard window, not on the desktop.
function Questions($w, [int]$tmpPid) {
    @(@($w.FindAll('Children', (Where-Uia ($Auto::ClassNameProperty) '#32770'))) +
      @($Auto::RootElement.FindAll('Children', (Where-Uia ($Auto::ProcessIdProperty) $tmpPid)) | Where-Object { $_.Current.ClassName -eq '#32770' }) |
      Where-Object { $_ })
}
function Run-Wizard([bool]$autostart) {
    $r = [ordered]@{ Options = @(); Box = $null; BoxAfter = $null; Questions = @(); Finished = $false; LaunchOff = $null; PawnIo = 'yok' }
    $setupLog = Join-Path $env:TEMP "peekfps-wizard-$PID.log"
    Remove-Item $setupLog -ErrorAction SilentlyContinue
    $p = Start-Process $setup -ArgumentList '/LANG=english', "/LOG=`"$setupLog`"" -PassThru
    try {
        $script:wiz = $null
        if (-not (WaitFor { [bool]($script:wiz = $Auto::RootElement.FindFirst('Children', (Where-Uia ($Auto::ClassNameProperty) 'TWizardForm'))) } 30)) {
            throw 'kurulum penceresi 30 sn içinde açılmadı'
        }
        $w = $script:wiz
        $tmp = $w.Current.ProcessId
        Start-Sleep 1
        $r.Options = [Wizard]::Items((Hwnd (Visible $w 'TNewCheckListBox')[0]))
        $tasks = $null
        for ($k = 0; $k -lt 4 -and -not $tasks; $k++) {
            [Wizard]::Click((Hwnd (WizardButton $w 'Next')))
            Start-Sleep 1
            $tasks = Visible $w 'TNewCheckListBox' | Where-Object { [Wizard]::Items((Hwnd $_))[0] -like 'Start in the background with Windows|*' } | Select-Object -First 1
        }
        if (-not $tasks) { throw 'ek işlemler sayfası gelmedi' }
        $r.Box = ([Wizard]::Items((Hwnd $tasks))[0] -split '\|')[1] -eq 'True'
        if ($r.Box -ne $autostart) { [Wizard]::Toggle((Hwnd $tasks), 0); Start-Sleep -Milliseconds 300 }
        $r.BoxAfter = ([Wizard]::Items((Hwnd $tasks))[0] -split '\|')[1] -eq 'True'
        [Wizard]::Click((Hwnd (WizardButton $w 'Next')))
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $installClicked = $false
        while ($clock.Elapsed.TotalSeconds -lt 240) {
            $q = Questions $w $tmp
            if ($q.Count) {
                # Its text, then the wizard is closed by force (finally) instead of waiting on the box.
                $r.Questions = @($q | ForEach-Object { (@($_.FindAll('Descendants', (Where-Uia ($Auto::ControlTypeProperty) ([Windows.Automation.ControlType]::Text))) |
                    ForEach-Object { $_.Current.Name }) -join ' ') -replace '\s+', ' ' })
                break
            }
            if (-not $installClicked -and ($b = WizardButton $w 'Install')) { [Wizard]::Click((Hwnd $b)); $installClicked = $true }
            elseif ($b = WizardButton $w 'Finish') {
                # The "Launch PeekFPS" box: off, the check starts the app itself.
                foreach ($l in Visible $w 'TNewCheckListBox') {
                    if (([Wizard]::Items((Hwnd $l))[0] -split '\|')[1] -eq 'True') { [Wizard]::Toggle((Hwnd $l), 0); Start-Sleep -Milliseconds 300 }
                    $r.LaunchOff = ([Wizard]::Items((Hwnd $l))[0] -split '\|')[1] -eq 'False'
                }
                [Wizard]::Click((Hwnd $b))
                $r.Finished = $true
                break
            }
            Start-Sleep -Milliseconds 500
        }
        if (-not $r.Questions.Count -and -not $p.WaitForExit(30000)) { throw 'kurulum 30 sn içinde kapanmadı' }
    }
    finally {
        if (-not $p.HasExited) { Get-Process | Where-Object { $_.ProcessName -like 'PeekFPS-Setup*' } | Stop-Process -Force }
    }
    # The PawnIO step (winget through cmd.exe): its exit code from the setup log; a failure is no question, only a code.
    $lines = @(Get-Content $setupLog -ErrorAction SilentlyContinue)
    $i = [Array]::FindIndex([string[]]$lines, [Predicate[string]] { param($l) $l -match 'Filename: .*cmd\.exe' })
    if ($i -ge 0) { $r.PawnIo = (@($lines[$i..($i + 5)] | Where-Object { $_ -match 'exit code: (\S+)' } | ForEach-Object { $Matches[1] }) + 'kod yok')[0] }
    Remove-Item $setupLog -ErrorAction SilentlyContinue
    [pscustomobject]$r
}
function Set-Autostart([string]$value) { (Start-App "--autostart $value").WaitForExit() }
function Stop-RunningApp { if (Get-Process PeekFPS -ErrorAction SilentlyContinue) { (Start-App '--quit').WaitForExit(); WaitFor { -not (Get-Process PeekFPS -ErrorAction SilentlyContinue) } 15 | Out-Null } }

Check 'i1) Setup kuruluyken: üç seçenek, Onar, açık PeekFPS sorusuz kapanır, kutu açık gelir, kapatılınca kayıtlar silinir' {
    Set-Autostart on
    $before = Hash $settings
    $script:app = Start-App '--tray'
    if (-not (WaitFor { (PresentMons).Count -gt 0 } 15)) { return $false, 'PeekFPS''in PresentMon''u 15 sn içinde başlamadı' }
    $pm = (PresentMons).Id
    $r = Run-Wizard $false
    $closed = $script:app.HasExited -and -not (Get-Process -Id $pm -ErrorAction SilentlyContinue)
    # Same version: Repair enabled and picked, Uninstall offered, Update shown but off.
    $o = $r.Options
    $options = $o.Count -eq 3 -and $o[0] -like 'Repair*|True|True' -and $o[1] -eq 'Uninstall|False|True' -and $o[2] -like 'Update*|False|False'
    $t = Get-ScheduledTask -TaskPath '\' -TaskName PeekFPS -ErrorAction SilentlyContinue
    $off = -not $t -and -not (RunEntry)
    $kept = (Hash $settings) -eq $before
    return ($options -and $r.Finished -and $r.Questions.Count -eq 0 -and $closed -and $r.Box -eq $true -and $r.BoxAfter -eq $false -and $off -and $kept),
        ("seçenekler: $($o -join ' ; '); bitti: $($r.Finished); soru: $(if ($r.Questions.Count) { $r.Questions -join ', ' } else { 'yok' }); " +
         "PawnIO adımı (winget) çıkış kodu: $($r.PawnIo); 'PeekFPS'i başlat' kaldırıldı: $($r.LaunchOff); " +
         "çalışan PeekFPS ve PresentMon kapandı: $closed; kutu geldi: $($r.Box), bırakıldı: $($r.BoxAfter); görev ve Run kaydı silindi: $off; ayarlar aynı: $kept")
}
Check 'i2) Onar: Görev Yöneticisi''nde devre dışıysa kutu kapalı gelir, işaretlenince Run kaydı ve görev gelir, işaret temizlenir' {
    Set-Autostart on
    Set-Approved 3
    $r = Run-Wizard $true
    $t = Get-ScheduledTask -TaskPath '\' -TaskName PeekFPS -ErrorAction SilentlyContinue
    $run = RunEntry
    $mark = Approved
    $on = $t -and @($t.Triggers | Where-Object { $_ }).Count -eq 0 -and $t.Actions[0].Execute -eq $script:exe -and $run -eq "`"$script:dir\PeekFPSStart.exe`"" -and -not $mark
    return ($r.Finished -and $r.Questions.Count -eq 0 -and $r.Box -eq $false -and $r.BoxAfter -eq $true -and $on),
        ("bitti: $($r.Finished); soru: $(if ($r.Questions.Count) { $r.Questions -join ', ' } else { 'yok' }); kutu geldi: $($r.Box), işaretlendi: $($r.BoxAfter); " +
         "görev: $(if ($t) { "$($t.Actions[0].Execute), tetikleyici $(@($t.Triggers | Where-Object { $_ }).Count)" } else { 'yok' }); Run: $run; devre dışı işareti: $(if ($mark) { 'kaldı' } else { 'temizlendi' })")
}
Check 'i3) Başlatıcı: devre dışıyken uygulamayı açmaz, etkinken UAC sormadan açar' {
    Start-Sleep 3 # anything the wizard started after it closed
    Stop-RunningApp
    $launcher = "$script:dir\PeekFPSStart.exe"
    # Through Explorer, so it runs as the signed-in user without elevation, as Windows starts it at logon.
    # The task's last run time tells whether the launcher started the app.
    Set-Approved 3
    $lastRun = (Get-ScheduledTaskInfo -TaskName PeekFPS).LastRunTime
    Start-Process explorer.exe "`"$launcher`""
    $openedWhileOff = WaitFor { (Get-Process PeekFPS -ErrorAction SilentlyContinue) -or (Get-ScheduledTaskInfo -TaskName PeekFPS).LastRunTime -gt $lastRun } 8
    Stop-RunningApp
    $lastRun = (Get-ScheduledTaskInfo -TaskName PeekFPS).LastRunTime
    Set-Approved 2
    Start-Process explorer.exe "`"$launcher`""
    $opened = WaitFor { [bool](Get-Process PeekFPS -ErrorAction SilentlyContinue) } 20
    $uac = [bool](Get-Process consent -ErrorAction SilentlyContinue)
    $byTask = (Get-ScheduledTaskInfo -TaskName PeekFPS).LastRunTime -gt $lastRun
    $path = (Get-Process PeekFPS -ErrorAction SilentlyContinue | Select-Object -First 1).Path
    Stop-RunningApp
    Remove-ItemProperty $approvedKey -Name PeekFPS -ErrorAction SilentlyContinue
    return (-not $openedWhileOff -and $opened -and -not $uac -and $byTask -and $path -eq $script:exe),
        "devre dışıyken açıldı: $openedWhileOff; etkinken açıldı: $opened ($path), görev çalıştı: $byTask; UAC penceresi: $uac"
}

# Start with Windows as it was (on: the 1.8.0 Run entry and task for the installed exe); Task Manager's mark byte for byte.
Set-Autostart $(if ($hadTask) { 'on' } else { 'off' })
if ($approvedBefore) { Set-ItemProperty $approvedKey -Name PeekFPS -Type Binary -Value $approvedBefore }
else { Remove-ItemProperty $approvedKey -Name PeekFPS -ErrorAction SilentlyContinue }

if ($wasRunning) { Start-App '--tray' | Out-Null }

$from = if ($Tag) { "  ($Tag release'inden indirildi)" }
$head = "SHA256 $(Hash $setup)  $setup$from",
        "PeekFPS $version yayın kontrolü  $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')", ''
$tail = '', "Sonuç: $($counts['Geçti']) geçti, $($counts['Kaldı']) kaldı, $($counts['Atlandı']) atlandı"
$head + $results + $tail | Set-Content $report -Encoding UTF8
Write-Host "Rapor: $report"
Start-Sleep 3
exit $counts['Kaldı']
