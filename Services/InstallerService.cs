using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Installs or uninstalls NetTrafficMonitor in Program Files, Start Menu,
/// and Windows Installed Apps (Add/Remove Programs).
/// </summary>
public static class InstallerService
{
    private const string AppName = "NetTrafficMonitor";
    private const string UninstallSubKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\NetTrafficMonitor";

    public static string InstallDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        AppName);

    public static string InstalledExePath => Path.Combine(InstallDir, $"{AppName}.exe");

    private static string StartMenuShortcutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        "Programs",
        $"{AppName}.lnk");

    public static bool IsInstalled()
    {
        try
        {
            if (!File.Exists(InstalledExePath)) return false;
            using var key = Registry.LocalMachine.OpenSubKey(UninstallSubKey);
            return key != null;
        }
        catch
        {
            return false;
        }
    }

    public static (bool Success, string? Error) Install()
    {
        try
        {
            string? currentExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(currentExe) || !File.Exists(currentExe))
                return (false, "Current executable path not found.");

            Directory.CreateDirectory(InstallDir);

            if (!string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(InstalledExePath), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(currentExe, InstalledExePath, overwrite: true);
            }

            CreateShortcut(StartMenuShortcutPath, InstalledExePath, InstallDir);

            using var key = Registry.LocalMachine.CreateSubKey(UninstallSubKey);
            key.SetValue("DisplayName", "NetTrafficMonitor");
            key.SetValue("DisplayVersion", "2.3.0");
            key.SetValue("Publisher", "NetTrafficMonitor");
            key.SetValue("DisplayIcon", InstalledExePath);
            key.SetValue("InstallLocation", InstallDir);
            key.SetValue("UninstallString", $"cmd.exe /c \"taskkill /f /im NetTrafficMonitor.exe & powershell -NoProfile -NonInteractive -Command \\\"Remove-NetFirewallRule -Group '{FirewallService.RuleGroup}' -ErrorAction SilentlyContinue\\\" & rmdir /s /q \\\"{InstallDir}\\\" & del /f /q \\\"{StartMenuShortcutPath}\\\" & reg delete \\\"HKLM\\{UninstallSubKey}\\\" /f\"");
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);

            long sizeKb = new FileInfo(InstalledExePath).Length / 1024;
            key.SetValue("EstimatedSize", (int)sizeKb, RegistryValueKind.DWord);

            if (StartupService.IsAutoStartEnabled())
            {
                StartupService.SetAutoStart(true, InstalledExePath);
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workDir)
    {
        string? dir = Path.GetDirectoryName(shortcutPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        string escapedShortcut = shortcutPath.Replace("'", "''");
        string escapedTarget = targetPath.Replace("'", "''");
        string escapedWorkDir = workDir.Replace("'", "''");

        string psScript = $"$s=(New-Object -ComObject WScript.Shell).CreateShortcut('{escapedShortcut}');" +
                          $"$s.TargetPath='{escapedTarget}';" +
                          $"$s.WorkingDirectory='{escapedWorkDir}';" +
                          $"$s.IconLocation='{escapedTarget},0';" +
                          $"$s.Save()";

        var psi = new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = $"-NoProfile -NonInteractive -WindowStyle Hidden -Command \"{psScript}\"",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi);
        proc?.WaitForExit(5000);
    }
}
