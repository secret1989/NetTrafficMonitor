using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Parsers.Kernel;
using Microsoft.Diagnostics.Tracing.Session;
using NetTrafficMonitor.Helpers;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Captures per-process network traffic in real time using Windows ETW kernel network events.
/// </summary>
public sealed class NetworkMonitorService : IDisposable
{
    public sealed class ProcessCounter
    {
        public int ProcessId { get; init; }
        public string ProcessName { get; set; } = "Unknown";
        public string ExecutablePath { get; set; } = string.Empty;
        public ImageSource? Icon { get; set; }
        public long TotalDownloadBytes;
        public long TotalUploadBytes;
        public long IntervalDownloadBytes;
        public long IntervalUploadBytes;
        public long LastActiveTicks = Environment.TickCount64;
        public long LastReuseCheckTicks = Environment.TickCount64;
        public DateTime? ProcessStartTimeUtc;
        public volatile bool MetadataResolved;
        public volatile bool NeedsReuseCheck;
    }

    private const string SessionName = "NetTrafficMonitor_KernelNet_ETW";
    private readonly ConcurrentDictionary<int, ProcessCounter> _counters = new();
    private readonly ConcurrentDictionary<string, ImageSource?> _iconCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly AutoResetEvent _metadataSignal = new(false);

    private TraceEventSession? _session;
    private Thread? _processingThread;
    private Thread? _metadataThread;
    private long _archivedSessionBytes;
    private volatile bool _isPaused;
    private volatile bool _includeLoopback;
    private volatile bool _disposed;

    public bool IsRunning { get; private set; }
    public string? LastError { get; private set; }
    public long ArchivedSessionBytes => Interlocked.Read(ref _archivedSessionBytes);

    public bool IsPaused
    {
        get => _isPaused;
        set => _isPaused = value;
    }

    public bool IncludeLoopback
    {
        get => _includeLoopback;
        set => _includeLoopback = value;
    }

    public void Start()
    {
        if (IsRunning || _disposed) return;

        try
        {
            if (TraceEventSession.IsElevated() != true)
            {
                LastError = "برای خواندن ترافیک شبکه هر برنامه، دسترسی Administrator لازم است.";
                return;
            }

            // Clean up any stale session with the same name from a previous crash.
            var existing = TraceEventSession.GetActiveSession(SessionName);
            if (existing != null)
            {
                try { existing.Stop(true); } catch { }
                existing.Dispose();
            }

            _session = new TraceEventSession(SessionName)
            {
                StopOnDispose = true
            };

            _session.EnableKernelProvider(KernelTraceEventParser.Keywords.NetworkTCPIP);

            var kernel = _session.Source.Kernel;

            kernel.TcpIpRecv += data => RecordDownload(data.ProcessID, data.size, data.saddr, data.daddr);
            kernel.TcpIpRecvIPV6 += data => RecordDownload(data.ProcessID, data.size, data.saddr, data.daddr);
            kernel.UdpIpRecv += data => RecordDownload(data.ProcessID, data.size, data.saddr, data.daddr);
            kernel.UdpIpRecvIPV6 += data => RecordDownload(data.ProcessID, data.size, data.saddr, data.daddr);

            kernel.TcpIpSend += data => RecordUpload(data.ProcessID, data.size, data.saddr, data.daddr);
            kernel.TcpIpSendIPV6 += data => RecordUpload(data.ProcessID, data.size, data.saddr, data.daddr);
            kernel.UdpIpSend += data => RecordUpload(data.ProcessID, data.size, data.saddr, data.daddr);
            kernel.UdpIpSendIPV6 += data => RecordUpload(data.ProcessID, data.size, data.saddr, data.daddr);

            IsRunning = true;
            LastError = null;

            _processingThread = new Thread(() =>
            {
                try
                {
                    _session.Source.Process();
                }
                catch (Exception ex) when (!_disposed)
                {
                    LastError = ex.Message;
                }
                finally
                {
                    IsRunning = false;
                }
            })
            {
                IsBackground = true,
                Name = "ETW-Network-Listener"
            };
            _processingThread.Start();

            _metadataThread = new Thread(MetadataAndCleanupLoop)
            {
                IsBackground = true,
                Name = "Process-Metadata-Worker"
            };
            _metadataThread.Start();
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            IsRunning = false;
        }
    }

    private bool ShouldSkipLoopback(IPAddress? src, IPAddress? dst)
    {
        if (_includeLoopback) return false;
        if (src != null && IPAddress.IsLoopback(src)) return true;
        if (dst != null && IPAddress.IsLoopback(dst)) return true;
        return false;
    }

    private void RecordDownload(int pid, int size, IPAddress? src, IPAddress? dst)
    {
        if (_isPaused || size <= 0 || pid < 0 || ShouldSkipLoopback(src, dst)) return;
        var counter = GetOrCreateCounter(pid);
        Interlocked.Add(ref counter.TotalDownloadBytes, size);
        Interlocked.Add(ref counter.IntervalDownloadBytes, size);
        Interlocked.Exchange(ref counter.LastActiveTicks, Environment.TickCount64);
        if (pid > 4 && counter.MetadataResolved) counter.NeedsReuseCheck = true;
    }

    private void RecordUpload(int pid, int size, IPAddress? src, IPAddress? dst)
    {
        if (_isPaused || size <= 0 || pid < 0 || ShouldSkipLoopback(src, dst)) return;
        var counter = GetOrCreateCounter(pid);
        Interlocked.Add(ref counter.TotalUploadBytes, size);
        Interlocked.Add(ref counter.IntervalUploadBytes, size);
        Interlocked.Exchange(ref counter.LastActiveTicks, Environment.TickCount64);
        if (pid > 4 && counter.MetadataResolved) counter.NeedsReuseCheck = true;
    }

    private ProcessCounter GetOrCreateCounter(int pid)
    {
        return _counters.GetOrAdd(pid, id =>
        {
            _metadataSignal.Set();
            return new ProcessCounter { ProcessId = id };
        });
    }

    /// <summary>
    /// Returns current in-memory counters without blocking the UI thread.
    /// </summary>
    public IReadOnlyCollection<ProcessCounter> SnapshotCounters()
    {
        return _counters.Values.ToArray();
    }

    private void MetadataAndCleanupLoop()
    {
        long lastCleanupTicks = Environment.TickCount64;
        while (!_disposed)
        {
            _metadataSignal.WaitOne(1000);
            if (_disposed) break;

            long nowTicks = Environment.TickCount64;
            bool runCleanup = nowTicks - lastCleanupTicks >= 10_000;
            if (runCleanup) lastCleanupTicks = nowTicks;

            foreach (var kvp in _counters)
            {
                if (_disposed) break;
                var c = kvp.Value;

                if (!c.MetadataResolved)
                {
                    ResolveProcessMetadata(c);
                    continue;
                }

                if (c.ProcessId <= 4) continue;

                if (c.NeedsReuseCheck && (nowTicks - Interlocked.Read(ref c.LastReuseCheckTicks)) >= 5_000)
                {
                    c.NeedsReuseCheck = false;
                    Interlocked.Exchange(ref c.LastReuseCheckTicks, nowTicks);
                    CheckPidReuseOrDead(c, nowTicks);
                }
                else if (runCleanup && (nowTicks - Interlocked.Read(ref c.LastActiveTicks)) >= 30_000)
                {
                    CheckPidReuseOrDead(c, nowTicks);
                }
            }

            if (runCleanup && _iconCache.Count > 500)
            {
                _iconCache.Clear();
            }
        }
    }

    private void CheckPidReuseOrDead(ProcessCounter c, long nowTicks)
    {
        try
        {
            using var proc = Process.GetProcessById(c.ProcessId);
            if (proc.HasExited)
            {
                if ((nowTicks - Interlocked.Read(ref c.LastActiveTicks)) >= 30_000)
                    ArchiveAndRemoveCounter(c.ProcessId);
                return;
            }

            bool reused = false;
            try
            {
                DateTime startUtc = proc.StartTime.ToUniversalTime();
                if (c.ProcessStartTimeUtc.HasValue && Math.Abs((startUtc - c.ProcessStartTimeUtc.Value).TotalSeconds) > 1.0)
                {
                    reused = true;
                }
            }
            catch
            {
                if (!string.Equals(proc.ProcessName, c.ProcessName, StringComparison.OrdinalIgnoreCase))
                    reused = true;
            }

            if (reused)
            {
                long oldBytes = Interlocked.Read(ref c.TotalDownloadBytes) + Interlocked.Read(ref c.TotalUploadBytes);
                if (oldBytes > 0) Interlocked.Add(ref _archivedSessionBytes, oldBytes);

                var replacement = new ProcessCounter { ProcessId = c.ProcessId };
                ResolveProcessMetadata(replacement);
                _counters[c.ProcessId] = replacement;
            }
        }
        catch
        {
            if ((nowTicks - Interlocked.Read(ref c.LastActiveTicks)) >= 30_000)
            {
                ArchiveAndRemoveCounter(c.ProcessId);
            }
        }
    }

    private void ArchiveAndRemoveCounter(int pid)
    {
        if (_counters.TryRemove(pid, out var removed))
        {
            long bytes = Interlocked.Read(ref removed.TotalDownloadBytes) + Interlocked.Read(ref removed.TotalUploadBytes);
            if (bytes > 0) Interlocked.Add(ref _archivedSessionBytes, bytes);
        }
    }

    private void ResolveProcessMetadata(ProcessCounter counter)
    {
        counter.MetadataResolved = true;
        if (counter.ProcessId == 0)
        {
            counter.ProcessName = "System Idle / Kernel";
            return;
        }
        if (counter.ProcessId == 4)
        {
            counter.ProcessName = "System";
            return;
        }

        try
        {
            using var proc = Process.GetProcessById(counter.ProcessId);
            counter.ProcessName = proc.ProcessName;
            try { counter.ProcessStartTimeUtc = proc.StartTime.ToUniversalTime(); } catch { }

            string? path = null;
            try
            {
                path = proc.MainModule?.FileName;
            }
            catch
            {
                path = TryQueryProcessImagePath(counter.ProcessId);
            }

            if (!string.IsNullOrWhiteSpace(path))
            {
                counter.ExecutablePath = path;
                counter.Icon = _iconCache.GetOrAdd(path, p => FormatHelper.ExtractFileIcon(p));
            }
        }
        catch
        {
            if (string.IsNullOrEmpty(counter.ProcessName) || counter.ProcessName == "Unknown")
                counter.ProcessName = $"Process ({counter.ProcessId})";
        }
    }

    private const uint ProcessQueryLimitedInformation = 0x1000;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    private static string? TryQueryProcessImagePath(int pid)
    {
        IntPtr handle = OpenProcess(ProcessQueryLimitedInformation, false, pid);
        if (handle == IntPtr.Zero) return null;
        try
        {
            var sb = new StringBuilder(1024);
            int size = sb.Capacity;
            return QueryFullProcessImageName(handle, 0, sb, ref size) ? sb.ToString() : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    public void ResetCounters()
    {
        _counters.Clear();
        Interlocked.Exchange(ref _archivedSessionBytes, 0);
    }

    private static bool IsVirtualOrTunnelAdapter(NetworkInterface ni)
    {
        if (ni.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            return true;

        string desc = ni.Description;
        string name = ni.Name;
        string[] virtualKeywords =
        [
            "Hyper-V", "vEthernet", "VMware", "VirtualBox", "TAP-Windows",
            "WireGuard", "Wintun", "WSL", "Loopback", "Pseudo", "Teredo", "isatap"
        ];

        foreach (var kw in virtualKeywords)
        {
            if (desc.Contains(kw, StringComparison.OrdinalIgnoreCase) ||
                name.Contains(kw, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    public static List<(string Id, string Name)> GetActiveAdapters()
    {
        var list = new List<(string Id, string Name)>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.OperationalStatus != OperationalStatus.Up)
                    continue;

                list.Add((ni.Id, ni.Name));
            }
        }
        catch
        {
            // Ignore adapter enumeration errors.
        }
        return list;
    }

    public static Dictionary<string, (long Bytes, bool IsWifi)> GetAdapterTotalsWithType(string? adapterId = null)
    {
        var map = new Dictionary<string, (long Bytes, bool IsWifi)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;

                if (string.IsNullOrEmpty(adapterId))
                {
                    if (IsVirtualOrTunnelAdapter(ni)) continue;
                }
                else if (!string.Equals(ni.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var stats = ni.GetIPStatistics();
                bool isWifi = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
                map[ni.Id] = (stats.BytesReceived + stats.BytesSent, isWifi);
            }
        }
        catch
        {
            // Ignore transient adapter query errors.
        }
        return map;
    }

    public static Dictionary<string, long> GetAdapterTotalsMap(string? adapterId = null)
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;

                if (string.IsNullOrEmpty(adapterId))
                {
                    if (IsVirtualOrTunnelAdapter(ni)) continue;
                }
                else if (!string.Equals(ni.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var stats = ni.GetIPStatistics();
                map[ni.Id] = stats.BytesReceived + stats.BytesSent;
            }
        }
        catch
        {
            // Ignore transient adapter query errors.
        }
        return map;
    }

    /// <summary>
    /// Reads cumulative bytes sent and received across physical/active network interfaces since OS boot.
    /// </summary>
    public static (long ReceivedBytes, long SentBytes) GetSystemAdapterTotals(string? adapterId = null)
    {
        long rx = 0;
        long tx = 0;
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up)
                    continue;

                if (string.IsNullOrEmpty(adapterId))
                {
                    if (IsVirtualOrTunnelAdapter(ni)) continue;
                }
                else if (!string.Equals(ni.Id, adapterId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var stats = ni.GetIPStatistics();
                rx += stats.BytesReceived;
                tx += stats.BytesSent;
            }
        }
        catch
        {
            // Ignore transient adapter query errors.
        }
        return (rx, tx);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _metadataSignal.Set();
            _session?.Stop(true);
            _session?.Dispose();
            _metadataThread?.Join(500);
            _metadataSignal.Dispose();
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}
