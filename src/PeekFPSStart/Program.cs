using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

/// <summary>
/// PeekFPSStart.exe, started by Windows at logon from HKCU\Software\Microsoft\Windows\CurrentVersion\Run "PeekFPS".
/// It runs as the user (no UAC) and only asks Task Scheduler to run the on-demand task "PeekFPS", which starts
/// PeekFPS.exe --tray elevated. Disabled in Task Manager > Startup apps: Windows does not start it, and when started
/// anyway (by hand) it does nothing either.
/// </summary>
static class Program
{
    const string Name = "PeekFPS";
    const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    static int Main()
    {
        if (Disabled(Registry.CurrentUser.OpenSubKey(ApprovedKey)?.GetValue(Name) as byte[])) return 0;
        try
        {
            using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "schtasks.exe"), "/run /tn " + Name)
                   { UseShellExecute = false, CreateNoWindow = true }))
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }
        catch (Exception) { return 1; }
    }

    /// <summary>Task Manager writes 02 (enabled) or 03 (disabled), then a time stamp: an odd first byte means disabled.</summary>
    static bool Disabled(byte[] approved) => approved != null && approved.Length > 0 && (approved[0] & 1) != 0;
}
