using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Manages Windows logon auto-start via Task Scheduler XML so elevated privileges
/// are preserved without UAC prompts, battery restrictions, or 72-hour execution limits.
/// </summary>
public static class StartupService
{
    private const string TaskName = "NetTrafficMonitor_AutoStart";

    private static (int ExitCode, string Output, string Error) RunSchtasks(string args, int timeoutMs = 8000)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "schtasks.exe",
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi) ?? throw new InvalidOperationException("Could not launch schtasks.exe.");
        var outTask = proc.StandardOutput.ReadToEndAsync();
        var errTask = proc.StandardError.ReadToEndAsync();

        if (!proc.WaitForExit(timeoutMs))
        {
            try { proc.Kill(); } catch { }
            throw new TimeoutException("schtasks.exe timed out.");
        }
        proc.WaitForExit();
        return (proc.ExitCode, outTask.Result, errTask.Result);
    }

    public static bool IsAutoStartEnabled()
    {
        try
        {
            return RunSchtasks($"/Query /TN \"{TaskName}\"", 4000).ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Ensures an enabled auto-start task points to the current executable and uses the unrestricted XML settings.
    /// </summary>
    public static void SyncExePathIfEnabled()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath)) return;

            var (code, xmlOutput, _) = RunSchtasks($"/Query /TN \"{TaskName}\" /XML", 5000);
            if (code == 0)
            {
                bool pathMatches = xmlOutput.Contains(exePath, StringComparison.OrdinalIgnoreCase);
                bool hasNoBatteryLimit = xmlOutput.Contains("<DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>", StringComparison.OrdinalIgnoreCase);
                bool hasNoTimeLimit = xmlOutput.Contains("<ExecutionTimeLimit>PT0S</ExecutionTimeLimit>", StringComparison.OrdinalIgnoreCase);

                if (!pathMatches || !hasNoBatteryLimit || !hasNoTimeLimit)
                {
                    SetAutoStart(true);
                }
            }
        }
        catch
        {
            // Ignore sync errors.
        }
    }

    public static (bool Success, string? Error) SetAutoStart(bool enabled, string? overrideExePath = null)
    {
        string? tempXml = null;
        try
        {
            string args;
            if (enabled)
            {
                string? exePath = string.IsNullOrWhiteSpace(overrideExePath) ? Environment.ProcessPath : overrideExePath;
                if (string.IsNullOrWhiteSpace(exePath))
                    return (false, "Executable path is unavailable.");

                string workDir = Path.GetDirectoryName(exePath) ?? string.Empty;
                string xml = BuildTaskXml(exePath, workDir);
                tempXml = Path.Combine(Path.GetTempPath(), $"ntm_task_{Guid.NewGuid():N}.xml");
                File.WriteAllText(tempXml, xml, Encoding.Unicode);

                args = $"/Create /TN \"{TaskName}\" /XML \"{tempXml}\" /F";
            }
            else
            {
                args = $"/Delete /TN \"{TaskName}\" /F";
            }

            var (exitCode, _, stderr) = RunSchtasks(args, 8000);

            if (exitCode == 0 || (!enabled && exitCode != 0 && !IsAutoStartEnabled()))
                return (true, null);

            return (false, string.IsNullOrWhiteSpace(stderr) ? $"Exit code: {exitCode}" : stderr.Trim());
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
        finally
        {
            if (tempXml != null)
            {
                try { if (File.Exists(tempXml)) File.Delete(tempXml); } catch { }
            }
        }
    }

    private static string BuildTaskXml(string exePath, string workDir)
    {
        string escapedExe = SecurityElement.Escape(exePath) ?? exePath;
        string escapedDir = SecurityElement.Escape(workDir) ?? workDir;

        return $"""
            <?xml version="1.0" encoding="UTF-16"?>
            <Task version="1.3" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
              <Triggers>
                <LogonTrigger>
                  <Enabled>true</Enabled>
                  <Delay>PT10S</Delay>
                </LogonTrigger>
              </Triggers>
              <Principals>
                <Principal id="Author">
                  <LogonType>InteractiveToken</LogonType>
                  <RunLevel>HighestAvailable</RunLevel>
                </Principal>
              </Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <AllowHardTerminate>true</AllowHardTerminate>
                <StartWhenAvailable>true</StartWhenAvailable>
                <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
                <IdleSettings>
                  <StopOnIdleEnd>false</StopOnIdleEnd>
                  <RestartOnIdle>false</RestartOnIdle>
                </IdleSettings>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled>
                <Hidden>false</Hidden>
                <RunOnlyIfIdle>false</RunOnlyIfIdle>
                <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
                <Priority>7</Priority>
              </Settings>
              <Actions Context="Author">
                <Exec>
                  <Command>"{escapedExe}"</Command>
                  <Arguments>--minimized</Arguments>
                  <WorkingDirectory>{escapedDir}</WorkingDirectory>
                </Exec>
              </Actions>
            </Task>
            """;
    }
}
