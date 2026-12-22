using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Checks GitHub Releases asynchronously for newer versions and supports one-click in-app self-update.
/// </summary>
public static class UpdateCheckService
{
    public const string CurrentVersion = "2.2.0";
    private const string LatestReleaseApi = "https://api.github.com/repos/secret1989/NetTrafficMonitor/releases/latest";

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private static readonly HttpClient DownloadHttp = new()
    {
        Timeout = TimeSpan.FromMinutes(5)
    };

    static UpdateCheckService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd($"NetTrafficMonitor/{CurrentVersion}");
        DownloadHttp.DefaultRequestHeaders.UserAgent.ParseAdd($"NetTrafficMonitor/{CurrentVersion}");
    }

    public sealed record UpdateCheckResult(
        bool HasUpdate,
        string LatestVersion,
        string ReleaseUrl,
        string? DownloadAssetUrl,
        string? Error);

    public static async Task<UpdateCheckResult> CheckForUpdateAsync()
    {
        try
        {
            using var resp = await Http.GetAsync(LatestReleaseApi);
            if (!resp.IsSuccessStatusCode)
                return new UpdateCheckResult(false, CurrentVersion, string.Empty, null, $"HTTP {(int)resp.StatusCode}");

            string json = await resp.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            string tag = root.TryGetProperty("tag_name", out var tagEl) ? (tagEl.GetString() ?? string.Empty) : string.Empty;
            string htmlUrl = root.TryGetProperty("html_url", out var urlEl)
                ? (urlEl.GetString() ?? "https://github.com/secret1989/NetTrafficMonitor/releases/latest")
                : "https://github.com/secret1989/NetTrafficMonitor/releases/latest";

            string? assetUrl = null;
            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsEl.EnumerateArray())
                {
                    string name = asset.TryGetProperty("name", out var nEl) ? (nEl.GetString() ?? string.Empty) : string.Empty;
                    string dl = asset.TryGetProperty("browser_download_url", out var dEl) ? (dEl.GetString() ?? string.Empty) : string.Empty;
                    if (string.IsNullOrWhiteSpace(dl)) continue;

                    if (name.Equals("NetTrafficMonitor.exe", StringComparison.OrdinalIgnoreCase))
                    {
                        assetUrl = dl;
                        break;
                    }
                    if (assetUrl == null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        assetUrl = dl;
                    }
                }
            }

            string cleanTag = tag.TrimStart('v', 'V');
            if (Version.TryParse(cleanTag, out var latest) && Version.TryParse(CurrentVersion, out var current))
            {
                return new UpdateCheckResult(latest > current, cleanTag, htmlUrl, assetUrl, null);
            }

            return new UpdateCheckResult(false, cleanTag, htmlUrl, assetUrl, null);
        }
        catch (Exception ex)
        {
            return new UpdateCheckResult(false, CurrentVersion, string.Empty, null, ex.Message);
        }
    }

    /// <summary>
    /// Downloads the new single-file executable and launches a hidden helper script to replace the current exe and restart.
    /// </summary>
    public static async Task<(bool Success, string? Error)> DownloadAndApplyUpdateAsync(
        string assetUrl,
        IProgress<int>? progress = null)
    {
        string? tempExe = null;
        try
        {
            string? currentExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(currentExe) ||
                !File.Exists(currentExe) ||
                Path.GetFileName(currentExe).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                return (false, "Cannot self-update in non-packaged mode.");
            }

            string tempDir = Path.GetTempPath();
            string stamp = Guid.NewGuid().ToString("N")[..8];
            tempExe = Path.Combine(tempDir, $"NetTrafficMonitor_update_{stamp}.exe");
            string scriptPath = Path.Combine(tempDir, $"NetTrafficMonitor_updater_{stamp}.cmd");

            using var resp = await DownloadHttp.GetAsync(assetUrl, HttpCompletionOption.ResponseHeadersRead);
            resp.EnsureSuccessStatusCode();

            long totalBytes = resp.Content.Headers.ContentLength ?? -1L;
            await using (var remoteStream = await resp.Content.ReadAsStreamAsync())
            await using (var fileStream = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                byte[] buffer = new byte[81920];
                long readTotal = 0;
                int lastPct = -1;
                int read;
                while ((read = await remoteStream.ReadAsync(buffer)) > 0)
                {
                    await fileStream.WriteAsync(buffer.AsMemory(0, read));
                    readTotal += read;
                    if (totalBytes > 0)
                    {
                        int pct = (int)Math.Clamp(readTotal * 100L / totalBytes, 0, 100);
                        if (pct != lastPct)
                        {
                            lastPct = pct;
                            progress?.Report(pct);
                        }
                    }
                }
            }

            var fi = new FileInfo(tempExe);
            if (!fi.Exists || fi.Length < 100_000)
            {
                try { File.Delete(tempExe); } catch { }
                return (false, "Downloaded file is invalid or incomplete.");
            }

            string script = $"""
                @echo off
                chcp 65001 >nul
                setlocal enabledelayedexpansion
                set /a tries=0
                :retry
                timeout /t 1 /nobreak >nul
                move /y "{tempExe}" "{currentExe}" >nul 2>&1
                if errorlevel 1 (
                    set /a tries+=1
                    if !tries! LSS 15 goto retry
                    exit /b 1
                )
                start "" "{currentExe}"
                del "%~f0" >nul 2>&1
                """;

            await File.WriteAllTextAsync(scriptPath, script, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c \"{scriptPath}\"",
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });

            return (true, null);
        }
        catch (Exception ex)
        {
            if (tempExe != null)
            {
                try { File.Delete(tempExe); } catch { }
            }
            return (false, ex.Message);
        }
    }
}
