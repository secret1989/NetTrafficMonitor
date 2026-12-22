using System.Net.NetworkInformation;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Periodically measures internet latency (ICMP ping), rolling Jitter, and Packet Loss asynchronously.
/// </summary>
public sealed class PingService
{
    private static readonly string[] Targets = ["1.1.1.1", "8.8.8.8", "9.9.9.9"];
    private const int HistoryWindow = 20;

    private readonly Queue<long> _recentResults = new();
    private readonly object _gate = new();
    private int _isPinging;

    public long LastLatencyMs { get; private set; } = -1;
    public double JitterMs { get; private set; }
    public double PacketLossPercent { get; private set; }

    public async Task<long?> ProbeAsync()
    {
        if (Interlocked.CompareExchange(ref _isPinging, 1, 0) != 0)
            return null;

        try
        {
            long measured = -1;
            using var ping = new Ping();
            foreach (var host in Targets)
            {
                try
                {
                    var reply = await ping.SendPingAsync(host, 2500);
                    if (reply.Status == IPStatus.Success)
                    {
                        measured = reply.RoundtripTime;
                        break;
                    }
                }
                catch
                {
                    // Try next host.
                }
            }

            LastLatencyMs = measured;
            RecordSample(measured);
            return measured;
        }
        finally
        {
            Interlocked.Exchange(ref _isPinging, 0);
        }
    }

    private void RecordSample(long ms)
    {
        lock (_gate)
        {
            _recentResults.Enqueue(ms);
            while (_recentResults.Count > HistoryWindow)
                _recentResults.Dequeue();

            int total = _recentResults.Count;
            int lost = 0;
            long prevSuccess = -1;
            double diffSum = 0;
            int diffCount = 0;

            foreach (long r in _recentResults)
            {
                if (r < 0)
                {
                    lost++;
                }
                else
                {
                    if (prevSuccess >= 0)
                    {
                        diffSum += Math.Abs(r - prevSuccess);
                        diffCount++;
                    }
                    prevSuccess = r;
                }
            }

            PacketLossPercent = total > 0 ? (double)lost / total * 100.0 : 0.0;
            JitterMs = diffCount > 0 ? diffSum / diffCount : 0.0;
        }
    }
}
