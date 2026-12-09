using System.Diagnostics;
using System.IO;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Win32;

namespace FPSMonitor;

/// <summary>
/// Start with Windows, chosen in the installer (PeekFPS.exe --autostart on|off): HKCU Run "PeekFPS" starts
/// PeekFPSStart.exe as the user, so Task Manager > Startup apps lists it as PeekFPS and can disable it. The launcher runs
/// the scheduled task "PeekFPS", which has no trigger of its own and starts PeekFPS.exe --tray elevated without a UAC
/// prompt (an elevated exe in the Run key would prompt at every logon). Up to 1.7.1 the task had a logon trigger.
/// </summary>
public static class Autostart
{
    const string TaskName = "PeekFPS";
    public const string Launcher = "PeekFPSStart.exe";
    public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    /// <summary>The task and the Run entry exist and Task Manager has not disabled it.</summary>
    public static bool Enabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            return Schtasks($"/query /tn {TaskName}") == 0 && run?.GetValue(TaskName) != null
                && !Disabled(approved?.GetValue(TaskName) as byte[]);
        }
    }

    /// <summary>Task Manager writes 02 (enabled) or 03 (disabled), then a time stamp: an odd first byte means disabled.</summary>
    public static bool Disabled(byte[]? approved) => approved is [var first, ..] && (first & 1) != 0;

    /// <summary>The exe the startup task starts, "" when it cannot be read, null when there is no task.</summary>
    public static string? Command(string task = TaskName) => Schtasks($"/query /tn {task} /xml", out var xml) == 0 ? CommandOf(xml) : null;

    public static string CommandOf(string taskXml)
    {
        try
        {
            var doc = XDocument.Parse(taskXml);
            return doc.Descendants(doc.Root!.Name.Namespace + "Command").FirstOrDefault()?.Value.Trim('"') ?? "";
        }
        catch (XmlException) { return ""; }
    }

    /// <summary>
    /// True when a task exists and the exe it starts is gone (the app was moved, or an update replaced FPSMonitor.exe):
    /// only then may this exe take the task over. A task that starts an existing exe belongs to that copy, so starting
    /// another copy (a test build, a portable one) never moves the user's start with Windows to itself.
    /// </summary>
    public static bool Stale(string? command) => command != null && !File.Exists(command);

    /// <summary>
    /// On: the task for this exe, the Run entry for the launcher beside it, and Task Manager's "disabled" mark cleared.
    /// Off: all three removed. Also turns a task of 1.7.1 or older (logon trigger) into the new one.
    /// </summary>
    public static void Set(bool on)
    {
        using var run = Registry.CurrentUser.CreateSubKey(RunKey);
        using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
        approved?.DeleteValue(TaskName, throwOnMissingValue: false);
        if (!on)
        {
            run.DeleteValue(TaskName, throwOnMissingValue: false);
            Schtasks($"/delete /f /tn {TaskName}");
            return;
        }
        var exe = Environment.ProcessPath!;
        var xml = Path.Combine(Path.GetTempPath(), "PeekFPS-task.xml");
        File.WriteAllText(xml, TaskXml(exe, WindowsIdentity.GetCurrent().Name), Encoding.Unicode);
        try
        {
            if (Schtasks($"/create /f /tn {TaskName} /xml \"{xml}\"") != 0)
                throw new InvalidOperationException("schtasks /create failed");
        }
        finally { File.Delete(xml); }
        run.SetValue(TaskName, $"\"{Path.Combine(Path.GetDirectoryName(exe)!, Launcher)}\"");
    }

    /// <summary>
    /// "--autostart on|off" from the installer; exit code 0 when done. Errors go to error.log (the installer runs it hidden).
    /// </summary>
    public static int Run(string? arg)
    {
        try
        {
            Set(arg switch { "on" => true, "off" => false, _ => throw new ArgumentException($"--autostart {arg}") });
            return 0;
        }
        catch (Exception ex) { Log.Error(ex, "autostart"); return 1; }
    }

    /// <summary>
    /// No trigger: it only runs when the launcher asks. Defaults would skip it on battery and kill the app after
    /// 72 hours; both are turned off here.
    /// </summary>
    public static string TaskXml(string exePath, string user) => $"""
        <?xml version="1.0" encoding="UTF-16"?>
        <Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
          <Principals>
            <Principal id="Author">
              <UserId>{SecurityElement.Escape(user)}</UserId>
              <LogonType>InteractiveToken</LogonType>
              <RunLevel>HighestAvailable</RunLevel>
            </Principal>
          </Principals>
          <Settings>
            <AllowStartOnDemand>true</AllowStartOnDemand>
            <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
            <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
            <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
            <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
          </Settings>
          <Actions Context="Author">
            <Exec><Command>{SecurityElement.Escape(exePath)}</Command><Arguments>--tray</Arguments></Exec>
          </Actions>
        </Task>
        """;

    internal static int Schtasks(string args) => Schtasks(args, out _);

    static int Schtasks(string args, out string output)
    {
        using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
        })!;
        output = p.StandardOutput.ReadToEnd();
        p.StandardError.ReadToEnd();
        p.WaitForExit();
        return p.ExitCode;
    }
}
