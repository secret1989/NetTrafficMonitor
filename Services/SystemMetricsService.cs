using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Lightweight Win32 CPU, RAM, Disk R/W, and Battery monitor.
/// </summary>
public sealed class SystemMetricsService : IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME
    {
        public uint dwLowDateTime;
        public uint dwHighDateTime;
        public ulong ToUInt64() => ((ulong)dwHighDateTime << 32) | dwLowDateTime;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasPrev;

    private readonly object _diskLock = new();
    private PerformanceCounter? _diskReadCounter;
    private PerformanceCounter? _diskWriteCounter;
    private bool _diskReady;
    private bool _disposed;

    public SystemMetricsService()
    {
        Task.Run(() =>
        {
            PerformanceCounter? r = null;
            PerformanceCounter? w = null;
            try
            {
                r = new PerformanceCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
                w = new PerformanceCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
                _ = r.NextValue();
                _ = w.NextValue();
                lock (_diskLock)
                {
                    if (_disposed)
                    {
                        r.Dispose();
                        w.Dispose();
                        return;
                    }
                    _diskReadCounter = r;
                    _diskWriteCounter = w;
                    _diskReady = true;
                }
            }
            catch
            {
                r?.Dispose();
                w?.Dispose();
            }
        });
    }

    public (double CpuPercent, double RamPercent, double UsedRamGb, double TotalRamGb, double DiskBytesPerSec, int BatteryPercent, bool IsCharging) Sample()
    {
        double cpuPercent = SampleCpu();
        var (ramPercent, usedGb, totalGb) = SampleRam();
        double diskBps = SampleDisk();
        var (battPct, charging) = SampleBattery();
        return (cpuPercent, ramPercent, usedGb, totalGb, diskBps, battPct, charging);
    }

    private double SampleDisk()
    {
        lock (_diskLock)
        {
            if (_disposed || !_diskReady || _diskReadCounter == null || _diskWriteCounter == null) return 0;
            try
            {
                return Math.Max(0, _diskReadCounter.NextValue() + _diskWriteCounter.NextValue());
            }
            catch
            {
                return 0;
            }
        }
    }

    private static (int Percent, bool Charging) SampleBattery()
    {
        try
        {
            if (GetSystemPowerStatus(out var st) && (st.BatteryFlag & 128) == 0 && st.BatteryLifePercent <= 100)
            {
                return (st.BatteryLifePercent, st.ACLineStatus == 1);
            }
        }
        catch
        {
            // No battery or query failed.
        }
        return (-1, false);
    }

    private double SampleCpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return 0;

        ulong idleVal = idle.ToUInt64();
        ulong kernelVal = kernel.ToUInt64();
        ulong userVal = user.ToUInt64();

        if (!_hasPrev)
        {
            _prevIdle = idleVal;
            _prevKernel = kernelVal;
            _prevUser = userVal;
            _hasPrev = true;
            return 0;
        }

        ulong idleDelta = idleVal - _prevIdle;
        ulong kernelDelta = kernelVal - _prevKernel;
        ulong userDelta = userVal - _prevUser;

        _prevIdle = idleVal;
        _prevKernel = kernelVal;
        _prevUser = userVal;

        ulong total = kernelDelta + userDelta;
        if (total == 0) return 0;

        double busy = total > idleDelta ? (double)(total - idleDelta) / total * 100.0 : 0.0;
        return Math.Clamp(busy, 0, 100);
    }

    private static (double RamPercent, double UsedGb, double TotalGb) SampleRam()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem) || mem.ullTotalPhys == 0)
            return (0, 0, 0);

        const double bytesPerGb = 1024.0 * 1024.0 * 1024.0;
        double totalGb = mem.ullTotalPhys / bytesPerGb;
        double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / bytesPerGb;
        return (mem.dwMemoryLoad, usedGb, totalGb);
    }

    public void Dispose()
    {
        lock (_diskLock)
        {
            if (_disposed) return;
            _disposed = true;
            _diskReady = false;
            _diskReadCounter?.Dispose();
            _diskWriteCounter?.Dispose();
            _diskReadCounter = null;
            _diskWriteCounter = null;
        }
    }
}
