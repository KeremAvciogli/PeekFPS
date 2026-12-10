using System.Runtime.InteropServices;

namespace FPSMonitor;

public static class Native
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public int dwFlags; }

    public const int WM_HOTKEY = 0x0312;
    const int GWL_EXSTYLE = -20;
    public const int WS_POPUP = unchecked((int)0x80000000), WS_EX_TOOLWINDOW = 0x80;
    const int WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x8000000;
    const uint SWP_NOSIZE = 0x1, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
    const int DWMWA_EXTENDED_FRAME_BOUNDS = 9, DWMWA_CLOAK = 13;
    const uint MONITOR_DEFAULTTOPRIMARY = 1, MONITOR_DEFAULTTONEAREST = 2;
    static readonly IntPtr HWND_TOPMOST = new(-1);

    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int pid);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hWnd, ref POINT point);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT point, uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hWnd, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);

    /// <summary>Mouse clicks pass through to the game; never steals focus, never in Alt-Tab.</summary>
    public static void SetClickThrough(IntPtr hwnd) =>
        SetWindowLong(hwnd, GWL_EXSTYLE,
            GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT);

    /// <summary>Keeps a shown window off the screen (DWM cloak): it draws as usual but nobody sees it yet.</summary>
    public static void SetCloak(IntPtr hwnd, bool on)
    {
        int value = on ? 1 : 0;
        DwmSetWindowAttribute(hwnd, DWMWA_CLOAK, ref value, sizeof(int));
    }

    /// <summary>Moves to physical pixel position and re-asserts topmost (games can push us under).</summary>
    public static void PlaceTopmost(IntPtr hwnd, int x, int y) =>
        SetWindowPos(hwnd, HWND_TOPMOST, x, y, 0, 0, SWP_NOSIZE | SWP_NOACTIVATE);

    public static RECT WindowRect(IntPtr hwnd) { GetWindowRect(hwnd, out var r); return r; }

    /// <summary>The window as seen on screen, without the invisible resize borders Windows puts around it (physical pixels).</summary>
    public static RECT FrameRect(IntPtr hwnd) =>
        DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out var r, Marshal.SizeOf<RECT>()) == 0 ? r : WindowRect(hwnd);

    /// <summary>Moves a window by (dx, dy) physical pixels; size, z-order and focus stay.</summary>
    public static void MoveBy(IntPtr hwnd, int dx, int dy)
    {
        if (dx == 0 && dy == 0) return;
        var r = WindowRect(hwnd);
        SetWindowPos(hwnd, IntPtr.Zero, r.Left + dx, r.Top + dy, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
    }

    public static RECT MonitorOf(IntPtr hwnd, bool workArea) =>
        MonitorRect(MonitorFromWindow(hwnd, hwnd == IntPtr.Zero ? MONITOR_DEFAULTTOPRIMARY : MONITOR_DEFAULTTONEAREST), workArea);

    public static RECT MonitorRect(IntPtr monitor, bool workArea)
    {
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(monitor, ref info);
        return workArea ? info.rcWork : info.rcMonitor;
    }

    /// <summary>The screen the mouse is on: WPF centres a new window there.</summary>
    public static IntPtr CursorMonitor()
    {
        GetCursorPos(out var p);
        return MonitorFromPoint(p, MONITOR_DEFAULTTONEAREST);
    }

    /// <summary>Physical pixels per WPF unit on a screen.</summary>
    public static double MonitorScale(IntPtr monitor) => GetDpiForMonitor(monitor, 0, out uint x, out _) == 0 ? x / 96.0 : 1;

    public static void ShowInFront(IntPtr hwnd)
    {
        ShowWindow(hwnd, 5); // SW_SHOW
        SetForegroundWindow(hwnd);
    }

    /// <summary>The window's drawable area (no title bar or borders) in screen pixels: where a windowed game draws.</summary>
    public static RECT ClientRect(IntPtr hwnd)
    {
        GetClientRect(hwnd, out var r);
        var origin = new POINT();
        ClientToScreen(hwnd, ref origin);
        return new RECT { Left = origin.X, Top = origin.Y, Right = origin.X + r.Right, Bottom = origin.Y + r.Bottom };
    }

    [DllImport("kernel32.dll")] public static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    /// <summary>Physical memory in GB from Windows, independent of any sensor driver.</summary>
    public static (float? UsedGb, float? TotalGb) Memory()
    {
        var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref m)) return (null, null);
        const float Gb = 1024f * 1024 * 1024;
        return ((m.ullTotalPhys - m.ullAvailPhys) / Gb, m.ullTotalPhys / Gb);
    }

    public static (IntPtr Hwnd, int Pid) Foreground()
    {
        var hwnd = GetForegroundWindow();
        GetWindowThreadProcessId(hwnd, out int pid);
        return (hwnd, pid);
    }
}
