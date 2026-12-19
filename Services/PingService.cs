using System.Net.NetworkInformation;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Periodically measures internet latency (ICMP ping) asynchronously without blocking the UI thread.
/// </summary>
public sealed class PingService
{
    private static readonly string[] Targets = ["1.1.1.1", "8.8.8.8"];
    private int _isPinging;

    public long LastLatencyMs { get; private set; } = -1;

    public async Task<long> ProbeAsync()
    {
        if (Interlocked.CompareExchange(ref _isPinging, 1, 0) != 0)
            return LastLatencyMs;

        try
        {
            using var ping = new Ping();
            foreach (var host in Targets)
            {
                try
                {
                    var reply = await ping.SendPingAsync(host, 1500);
                    if (reply.Status == IPStatus.Success)
                    {
                        LastLatencyMs = reply.RoundtripTime;
                        return LastLatencyMs;
                    }
                }
                catch
                {
                    // Try next host.
                }
            }
            LastLatencyMs = -1;
            return -1;
        }
        finally
        {
            Interlocked.Exchange(ref _isPinging, 0);
        }
    }
}
