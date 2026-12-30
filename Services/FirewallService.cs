using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace NetTrafficMonitor.Services;

/// <summary>
/// Manages per-application Inbound/Outbound block rules in Windows Defender Firewall
/// via the HNetCfg.FwPolicy2 COM API (no CLI spawning or locale parsing issues).
/// </summary>
public static class FirewallService
{
    public const string RuleGroup = "NetTrafficMonitor";

    private const int NetFwRuleDirIn = 1;
    private const int NetFwRuleDirOut = 2;
    private const int NetFwActionBlock = 0;
    private const int NetFwIpProtocolAny = 256;
    private const int NetFwProfile2All = 0x7FFFFFFF;

    private static readonly object Gate = new();
    private static HashSet<string> _blockedPaths = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> HardDenyExeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "ntoskrnl.exe", "smss.exe", "csrss.exe", "wininit.exe", "winlogon.exe",
        "services.exe", "lsass.exe", "lsaiso.exe", "svchost.exe", "explorer.exe",
        "dwm.exe", "sihost.exe", "runtimebroker.exe", "taskhostw.exe", "spoolsv.exe",
        "wmiprvse.exe", "dashost.exe", "msmpeng.exe", "securityhealthservice.exe",
        "fontdrvhost.exe", "applicationframehost.exe", "searchhost.exe", "ctfmon.exe"
    };

    public static bool IsCriticalOrSelf(int pid, string? exePath)
    {
        if (pid <= 4 || pid == Environment.ProcessId) return true;
        if (string.IsNullOrWhiteSpace(exePath)) return true;

        try
        {
            string normalized = NormalizePath(exePath);
            string? selfPath = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(selfPath) &&
                string.Equals(normalized, NormalizePath(selfPath), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            string fileName = Path.GetFileName(normalized);
            if (HardDenyExeNames.Contains(fileName)) return true;
        }
        catch
        {
            return true;
        }

        return false;
    }

    public static bool IsSystemDirectoryPath(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return false;
        try
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (string.IsNullOrWhiteSpace(winDir)) return false;
            return NormalizePath(exePath).StartsWith(NormalizePath(winDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static bool IsStoreAppPath(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return false;
        return exePath.Contains(@"\Program Files\WindowsApps\", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsBlocked(string? exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath)) return false;
        string normalized = SafeNormalize(exePath);
        lock (Gate)
        {
            return _blockedPaths.Contains(normalized);
        }
    }

    public static IReadOnlyList<string> GetBlockedPaths()
    {
        lock (Gate)
        {
            return _blockedPaths.OrderBy(p => Path.GetFileName(p), StringComparer.OrdinalIgnoreCase).ToList();
        }
    }

    public static int BlockedCount
    {
        get
        {
            lock (Gate)
            {
                return _blockedPaths.Count;
            }
        }
    }

    public static bool IsFirewallEnabled()
    {
        try
        {
            Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null) return false;
            dynamic policy = Activator.CreateInstance(policyType)!;
            int activeProfiles = (int)policy.CurrentProfileTypes;
            // Check individual flags: Domain (1), Private (2), Public (4)
            foreach (int flag in new[] { 1, 2, 4 })
            {
                if ((activeProfiles & flag) != 0 && (bool)policy.FirewallEnabled[flag])
                    return true;
            }
            return false;
        }
        catch
        {
            return true; // Avoid noisy false warnings if COM query fails.
        }
    }

    public static void RefreshBlockedPaths()
    {
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null) return;
            dynamic policy = Activator.CreateInstance(policyType)!;
            foreach (dynamic rule in policy.Rules)
            {
                try
                {
                    string? group = rule.Grouping;
                    if (!string.Equals(group, RuleGroup, StringComparison.Ordinal)) continue;
                    bool enabled = rule.Enabled;
                    int action = rule.Action;
                    string? app = rule.ApplicationName;
                    if (enabled && action == NetFwActionBlock && !string.IsNullOrWhiteSpace(app))
                    {
                        found.Add(SafeNormalize(app));
                    }
                }
                catch
                {
                    // Skip unreadable rule.
                }
            }
        }
        catch
        {
            // Keep existing cache if COM query fails.
        }

        lock (Gate)
        {
            _blockedPaths = found;
        }
    }

    public static (bool Success, bool FirewallWasOff, string? Error) BlockApp(string exePath, int pidToDropTcp = -1)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return (false, false, "Executable path is empty.");

        string normalized = NormalizePath(exePath);
        if (!File.Exists(normalized))
            return (false, false, "Executable file does not exist.");

        try
        {
            bool fwEnabled = IsFirewallEnabled();
            Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            Type? ruleType = Type.GetTypeFromProgID("HNetCfg.FWRule");
            if (policyType == null || ruleType == null)
                return (false, false, "Windows Firewall COM API is unavailable.");

            dynamic policy = Activator.CreateInstance(policyType)!;

            // Remove any stale rules for this exact exe in our group first.
            RemoveRulesForPath(policy, normalized);

            string fileName = Path.GetFileName(normalized);
            string hash = ComputeShortHash(normalized);

            AddBlockRule(policy, ruleType, $"NetTrafficMonitor_Block_OUT_{fileName}_{hash}", normalized, NetFwRuleDirOut);
            AddBlockRule(policy, ruleType, $"NetTrafficMonitor_Block_IN_{fileName}_{hash}", normalized, NetFwRuleDirIn);

            if (pidToDropTcp > 4)
            {
                TryDropActiveIpv4TcpConnections(pidToDropTcp);
            }

            lock (Gate)
            {
                _blockedPaths.Add(normalized);
            }

            return (true, !fwEnabled, null);
        }
        catch (Exception ex)
        {
            return (false, false, ex.Message);
        }
    }

    public static (bool Success, string? Error) UnblockApp(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            return (false, "Executable path is empty.");

        string normalized = SafeNormalize(exePath);
        try
        {
            Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null)
                return (false, "Windows Firewall COM API is unavailable.");

            dynamic policy = Activator.CreateInstance(policyType)!;
            RemoveRulesForPath(policy, normalized);

            lock (Gate)
            {
                _blockedPaths.Remove(normalized);
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public static (bool Success, int RemovedCount, string? Error) UnblockAll()
    {
        try
        {
            Type? policyType = Type.GetTypeFromProgID("HNetCfg.FwPolicy2");
            if (policyType == null)
                return (false, 0, "Windows Firewall COM API is unavailable.");

            dynamic policy = Activator.CreateInstance(policyType)!;
            var toRemove = new List<string>();

            foreach (dynamic rule in policy.Rules)
            {
                try
                {
                    string? group = rule.Grouping;
                    if (string.Equals(group, RuleGroup, StringComparison.Ordinal))
                    {
                        string? name = rule.Name;
                        if (!string.IsNullOrEmpty(name))
                            toRemove.Add(name);
                    }
                }
                catch
                {
                    // Skip unreadable rule.
                }
            }

            foreach (string name in toRemove)
            {
                try { policy.Rules.Remove(name); } catch { }
            }

            lock (Gate)
            {
                _blockedPaths.Clear();
            }

            return (true, toRemove.Count, null);
        }
        catch (Exception ex)
        {
            return (false, 0, ex.Message);
        }
    }

    private static void AddBlockRule(dynamic policy, Type ruleType, string name, string normalizedPath, int direction)
    {
        dynamic rule = Activator.CreateInstance(ruleType)!;
        rule.Name = name;
        rule.Description = $"Blocked by NetTrafficMonitor: {normalizedPath}";
        rule.ApplicationName = normalizedPath;
        rule.Grouping = RuleGroup;
        rule.Protocol = NetFwIpProtocolAny;
        rule.Direction = direction;
        rule.Action = NetFwActionBlock;
        rule.Profiles = NetFwProfile2All;
        rule.Enabled = true;
        rule.EdgeTraversal = false;
        policy.Rules.Add(rule);
    }

    private static void RemoveRulesForPath(dynamic policy, string normalizedPath)
    {
        var toRemove = new List<string>();
        foreach (dynamic rule in policy.Rules)
        {
            try
            {
                string? group = rule.Grouping;
                if (!string.Equals(group, RuleGroup, StringComparison.Ordinal)) continue;
                string? app = rule.ApplicationName;
                if (!string.IsNullOrWhiteSpace(app) &&
                    string.Equals(SafeNormalize(app), normalizedPath, StringComparison.OrdinalIgnoreCase))
                {
                    string? name = rule.Name;
                    if (!string.IsNullOrEmpty(name))
                        toRemove.Add(name);
                }
            }
            catch
            {
                // Skip unreadable rule.
            }
        }

        foreach (string name in toRemove)
        {
            try { policy.Rules.Remove(name); } catch { }
        }
    }

    private static string NormalizePath(string path) => Path.GetFullPath(path.Trim());

    private static string SafeNormalize(string path)
    {
        try { return NormalizePath(path); }
        catch { return path.Trim(); }
    }

    private static string ComputeShortHash(string normalizedPath)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedPath.ToLowerInvariant()));
        return Convert.ToHexString(bytes)[..8];
    }

    #region Active IPv4 TCP Drop (iphlpapi.dll)

    private const int AfInet = 2;
    private const int TcpTableOwnerPidAll = 5;
    private const int MibTcpStateEstablished = 5;
    private const int MibTcpStateDeleteTcb = 12;

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRowOwnerPid
    {
        public uint dwState;
        public uint dwLocalAddr;
        public uint dwLocalPort;
        public uint dwRemoteAddr;
        public uint dwRemotePort;
        public uint dwOwningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MibTcpRow
    {
        public uint dwState;
        public uint dwLocalAddr;
        public uint dwLocalPort;
        public uint dwRemoteAddr;
        public uint dwRemotePort;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved = 0);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern int SetTcpEntry(ref MibTcpRow pTcpRow);

    private static void TryDropActiveIpv4TcpConnections(int pid)
    {
        IntPtr buffer = IntPtr.Zero;
        try
        {
            int size = 0;
            _ = GetExtendedTcpTable(IntPtr.Zero, ref size, false, AfInet, TcpTableOwnerPidAll);
            if (size <= 0) return;

            buffer = Marshal.AllocHGlobal(size);
            if (GetExtendedTcpTable(buffer, ref size, false, AfInet, TcpTableOwnerPidAll) != 0) return;

            int count = Marshal.ReadInt32(buffer);
            IntPtr rowPtr = buffer + 4;
            int rowSize = Marshal.SizeOf<MibTcpRowOwnerPid>();

            for (int i = 0; i < count; i++)
            {
                var entry = Marshal.PtrToStructure<MibTcpRowOwnerPid>(rowPtr);
                rowPtr += rowSize;

                if (entry.dwOwningPid == (uint)pid && entry.dwState == MibTcpStateEstablished)
                {
                    var drop = new MibTcpRow
                    {
                        dwState = MibTcpStateDeleteTcb,
                        dwLocalAddr = entry.dwLocalAddr,
                        dwLocalPort = entry.dwLocalPort,
                        dwRemoteAddr = entry.dwRemoteAddr,
                        dwRemotePort = entry.dwRemotePort
                    };
                    _ = SetTcpEntry(ref drop);
                }
            }
        }
        catch
        {
            // Best-effort drop; firewall rule still blocks traffic.
        }
        finally
        {
            if (buffer != IntPtr.Zero)
                Marshal.FreeHGlobal(buffer);
        }
    }

    #endregion
}
