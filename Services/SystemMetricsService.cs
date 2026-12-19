using System.Runtime.InteropServices;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Lightweight Win32 CPU and RAM usage monitor (similar to TrafficMonitor's system metrics).
/// </summary>
public sealed class SystemMetricsService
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

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FILETIME idleTime, out FILETIME kernelTime, out FILETIME userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    private ulong _prevIdle;
    private ulong _prevKernel;
    private ulong _prevUser;
    private bool _hasPrev;

    public (double CpuPercent, double RamPercent, double UsedRamGb, double TotalRamGb) Sample()
    {
        double cpuPercent = SampleCpu();
        var (ramPercent, usedGb, totalGb) = SampleRam();
        return (cpuPercent, ramPercent, usedGb, totalGb);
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
}
