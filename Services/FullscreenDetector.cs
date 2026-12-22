using System.Runtime.InteropServices;
using System.Text;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Detects whether another application is currently running in fullscreen mode (games, videos, presentations).
/// </summary>
public static class FullscreenDetector
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    private const uint MonitorDefaultToNearest = 2;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

    [DllImport("user32.dll")]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    private static readonly HashSet<string> ShellClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow"
    };

    public static bool IsOtherAppFullscreen()
    {
        try
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;

            _ = GetWindowThreadProcessId(fg, out uint pid);
            if (pid == 0 || pid == Environment.ProcessId) return false;

            var cls = new StringBuilder(64);
            if (GetClassName(fg, cls, cls.Capacity) > 0 && ShellClasses.Contains(cls.ToString()))
                return false;

            if (!GetWindowRect(fg, out var winRect)) return false;

            IntPtr mon = MonitorFromWindow(fg, MonitorDefaultToNearest);
            if (mon == IntPtr.Zero) return false;

            var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(mon, ref mi)) return false;

            return winRect.Left <= mi.rcMonitor.Left &&
                   winRect.Top <= mi.rcMonitor.Top &&
                   winRect.Right >= mi.rcMonitor.Right &&
                   winRect.Bottom >= mi.rcMonitor.Bottom;
        }
        catch
        {
            return false;
        }
    }
}
