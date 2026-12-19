using System.Diagnostics;
using System.IO;
using NetTrafficMonitor.Models;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Loads historical per-application network usage from Windows SRUM via powercfg /srumutil.
/// </summary>
public static class SrumHistoryService
{
    public static async Task<(List<SrumAppUsageItem> Items, string? Error)> LoadHistoryAsync()
    {
        string tempCsv = Path.Combine(Path.GetTempPath(), $"nettraffic_srum_{Guid.NewGuid():N}.csv");
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = $"/srumutil /output \"{tempCsv}\" /csv",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(psi);
            if (proc == null)
                return ([], "اجرای powercfg.exe ناموفق بود.");

            string stderr;
            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90)))
            {
                var stdoutTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
                var stderrTask = proc.StandardError.ReadToEndAsync(cts.Token);
                try
                {
                    await Task.WhenAll(stdoutTask, stderrTask, proc.WaitForExitAsync(cts.Token));
                    stderr = await stderrTask;
                }
                catch (OperationCanceledException)
                {
                    try { proc.Kill(entireProcessTree: true); } catch { }
                    return ([], "زمان اجرای powercfg /srumutil به پایان رسید (Timeout 30s).");
                }
            }

            if (!File.Exists(tempCsv))
            {
                string msg = string.IsNullOrWhiteSpace(stderr)
                    ? "فایل خروجی SRUM ایجاد نشد (احتمالاً دسترسی Administrator یا سرویس DPS فعال نیست)."
                    : stderr.Trim();
                return ([], msg);
            }

            var lines = await File.ReadAllLinesAsync(tempCsv);
            if (lines.Length < 2)
                return ([], "داده‌ای در تاریخچه SRUM یافت نشد.");

            var headers = ParseCsvLine(lines[0]);
            int appIdx = FindColumn(headers, "AppId", "Application", "AppName");
            int rxIdx = FindColumn(headers, "BytesRecvd", "NetworkBytesReceived", "BytesReceived", "BytesRecv");
            int txIdx = FindColumn(headers, "BytesSent", "NetworkBytesSent");

            if (appIdx < 0 || rxIdx < 0 || txIdx < 0)
                return ([], "ساختار ستون‌های خروجی SRUM پشتیبانی نشد.");

            var aggregated = new Dictionary<string, (long Rx, long Tx)>(StringComparer.OrdinalIgnoreCase);

            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cols = ParseCsvLine(lines[i]);
                if (cols.Count <= Math.Max(appIdx, Math.Max(rxIdx, txIdx))) continue;

                string appId = cols[appIdx].Trim();
                if (string.IsNullOrEmpty(appId)) continue;

                long.TryParse(cols[rxIdx].Trim(), out long rx);
                long.TryParse(cols[txIdx].Trim(), out long tx);
                if (rx == 0 && tx == 0) continue;

                if (aggregated.TryGetValue(appId, out var existing))
                    aggregated[appId] = (existing.Rx + rx, existing.Tx + tx);
                else
                    aggregated[appId] = (rx, tx);
            }

            var result = aggregated
                .Select(kvp => new SrumAppUsageItem
                {
                    RawAppId = kvp.Key,
                    AppName = ExtractFriendlyAppName(kvp.Key),
                    BytesReceived = kvp.Value.Rx,
                    BytesSent = kvp.Value.Tx
                })
                .OrderByDescending(x => x.TotalBytes)
                .ToList();

            return (result, null);
        }
        catch (Exception ex)
        {
            return ([], ex.Message);
        }
        finally
        {
            try
            {
                if (File.Exists(tempCsv)) File.Delete(tempCsv);
            }
            catch { }
        }
    }

    private static int FindColumn(List<string> headers, params string[] candidates)
    {
        for (int i = 0; i < headers.Count; i++)
        {
            string h = headers[i].Trim();
            foreach (var c in candidates)
            {
                if (h.Equals(c, StringComparison.OrdinalIgnoreCase) ||
                    h.Contains(c, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
        }
        return -1;
    }

    private static string ExtractFriendlyAppName(string rawAppId)
    {
        // SRUM AppId often looks like \Device\HarddiskVolume3\...\chrome.exe or Microsoft.StorePurchaseApp_8wekyb3d8bbwe
        string cleaned = rawAppId.Trim();
        int slashIdx = cleaned.LastIndexOfAny(['\\', '/']);
        if (slashIdx >= 0 && slashIdx < cleaned.Length - 1)
            return cleaned[(slashIdx + 1)..];

        int underscoreIdx = cleaned.IndexOf('_');
        if (underscoreIdx > 0 && cleaned.Contains('.'))
            return cleaned[..underscoreIdx];

        return cleaned;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var result = new List<string>();
        bool inQuotes = false;
        var current = new System.Text.StringBuilder();

        for (int i = 0; i < line.Length; i++)
        {
            char ch = line[i];
            if (ch == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (ch == ',' && !inQuotes)
            {
                result.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(ch);
            }
        }
        result.Add(current.ToString());
        return result;
    }
}
