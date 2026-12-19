using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace NetTrafficMonitor.Services;

public sealed record ActiveConnectionItem(
    string Protocol,
    string LocalAddress,
    string RemoteAddress,
    string State);

/// <summary>
/// Queries active TCP and UDP connections for a specific process ID using Win32 iphlpapi.dll.
/// </summary>
public static class ConnectionScannerService
{
    private const int AfInet = 2;
    private const int TcpTableOwnerPidAll = 5;
    private const int UdpTableOwnerPid = 1;

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_TCPROW_OWNER_PID
    {
        public uint state;
        public uint localAddr;
        public byte localPort1, localPort2, localPort3, localPort4;
        public uint remoteAddr;
        public byte remotePort1, remotePort2, remotePort3, remotePort4;
        public int owningPid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MIB_UDPROW_OWNER_PID
    {
        public uint localAddr;
        public byte localPort1, localPort2, localPort3, localPort4;
        public int owningPid;
    }

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedTcpTable(
        IntPtr pTcpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

    [DllImport("iphlpapi.dll", SetLastError = true)]
    private static extern uint GetExtendedUdpTable(
        IntPtr pUdpTable, ref int dwOutBufLen, bool sort, int ipVersion, int tblClass, uint reserved);

    public static List<ActiveConnectionItem> GetConnectionsForPid(int pid)
    {
        var list = new List<ActiveConnectionItem>();
        AddTcpConnections(pid, list);
        AddUdpConnections(pid, list);
        return list;
    }

    private static void AddTcpConnections(int pid, List<ActiveConnectionItem> list)
    {
        int bufferSize = 0;
        _ = GetExtendedTcpTable(IntPtr.Zero, ref bufferSize, true, AfInet, TcpTableOwnerPidAll, 0);
        if (bufferSize <= 0) return;

        IntPtr buffer = Marshal.AllocHGlobal(bufferSize);
        try
        {
            if (GetExtendedTcpTable(buffer, ref bufferSize, true, AfInet, TcpTableOwnerPidAll, 0) != 0)
                return;

            int count = Marshal.ReadInt32(buffer);
            IntPtr rowPtr = buffer + 4;
            int rowSize = Marshal.SizeOf<MIB_TCPROW_OWNER_PID>();

            for (int i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<MIB_TCPROW_OWNER_PID>(rowPtr);
                rowPtr += rowSize;
                if (row.owningPid != pid) continue;

                string localIp = new IPAddress(row.localAddr).ToString();
                int localPort = (row.localPort1 << 8) + row.localPort2;
                string remoteIp = new IPAddress(row.remoteAddr).ToString();
                int remotePort = (row.remotePort1 << 8) + row.remotePort2;

                list.Add(new ActiveConnectionItem(
                    "TCP",
                    $"{localIp}:{localPort}",
                    $"{remoteIp}:{remotePort}",
                    FormatTcpState(row.state)));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static void AddUdpConnections(int pid, List<ActiveConnectionItem> list)
    {
        int bufferSize = 0;
        _ = GetExtendedUdpTable(IntPtr.Zero, ref bufferSize, true, AfInet, UdpTableOwnerPid, 0);
        if (bufferSize <= 0) return;

        IntPtr buffer = Marshal.AllocHGlobal(bufferSize);
        try
        {
            if (GetExtendedUdpTable(buffer, ref bufferSize, true, AfInet, UdpTableOwnerPid, 0) != 0)
                return;

            int count = Marshal.ReadInt32(buffer);
            IntPtr rowPtr = buffer + 4;
            int rowSize = Marshal.SizeOf<MIB_UDPROW_OWNER_PID>();

            for (int i = 0; i < count; i++)
            {
                var row = Marshal.PtrToStructure<MIB_UDPROW_OWNER_PID>(rowPtr);
                rowPtr += rowSize;
                if (row.owningPid != pid) continue;

                string localIp = new IPAddress(row.localAddr).ToString();
                int localPort = (row.localPort1 << 8) + row.localPort2;

                list.Add(new ActiveConnectionItem(
                    "UDP",
                    $"{localIp}:{localPort}",
                    "*:*",
                    "Active"));
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private static string FormatTcpState(uint state) => state switch
    {
        1 => "CLOSED",
        2 => "LISTEN",
        3 => "SYN_SENT",
        4 => "SYN_RCVD",
        5 => "ESTABLISHED",
        6 => "FIN_WAIT1",
        7 => "FIN_WAIT2",
        8 => "CLOSE_WAIT",
        9 => "CLOSING",
        10 => "LAST_ACK",
        11 => "TIME_WAIT",
        12 => "DELETE_TCB",
        _ => state.ToString()
    };
}
