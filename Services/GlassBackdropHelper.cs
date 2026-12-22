using System.Runtime.InteropServices;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Configures native Windows 11 DWM rounded corners and dark/light immersive frame.
/// </summary>
public static class GlassBackdropHelper
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwcpRound = 2;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    public static void ConfigureWindow(IntPtr hwnd, bool isLightTheme)
    {
        if (hwnd == IntPtr.Zero) return;

        try
        {
            int cornerPref = DwmwcpRound;
            _ = DwmSetWindowAttribute(hwnd, DwmwaWindowCornerPreference, ref cornerPref, sizeof(int));

            int darkMode = isLightTheme ? 0 : 1;
            _ = DwmSetWindowAttribute(hwnd, DwmwaUseImmersiveDarkMode, ref darkMode, sizeof(int));
        }
        catch
        {
            // Ignore on older OS builds.
        }
    }
}
