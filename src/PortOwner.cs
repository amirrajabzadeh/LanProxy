using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LanProxy
{
    /// <summary>Finds the program that is listening on a TCP port.</summary>
    public static class PortOwner
    {
        [DllImport("iphlpapi.dll")]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool order, int family, int tableClass, uint reserved);

        /// <summary>E.g. "nginx (PID 1234)", or null when no listener is found.</summary>
        public static string Find(int port)
        {
            // IPv4 first; rows of the IPv6 table are longer and keep port and process id elsewhere.
            int pid = Lookup(port, 2, 24, 8, 20);
            if (pid < 0) pid = Lookup(port, 23, 56, 20, 52);
            if (pid < 0) return null;
            var name = "?";
            try
            {
                using (var process = Process.GetProcessById(pid)) name = process.ProcessName;
            }
            catch (ArgumentException) { }         // it has just exited
            catch (InvalidOperationException) { }
            return name + " (PID " + pid + ")";
        }

        private static int Lookup(int port, int family, int rowSize, int portOffset, int pidOffset)
        {
            const int ListenersWithOwner = 3;
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, ListenersWithOwner, 0);
            if (size <= 0) return -1;
            var table = Marshal.AllocHGlobal(size);
            try
            {
                if (GetExtendedTcpTable(table, ref size, false, family, ListenersWithOwner, 0) != 0) return -1;
                int count = Marshal.ReadInt32(table);
                for (int i = 0; i < count; i++)
                {
                    int row = 4 + i * rowSize;
                    // the port is stored in network byte order
                    int local = (Marshal.ReadByte(table, row + portOffset) << 8) | Marshal.ReadByte(table, row + portOffset + 1);
                    if (local == port) return Marshal.ReadInt32(table, row + pidOffset);
                }
                return -1;
            }
            finally { Marshal.FreeHGlobal(table); }
        }
    }
}
