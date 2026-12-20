using System.Runtime.InteropServices;
using Island.Core.Widgets;

namespace Island.Platform.Windows.Widgets;

/// <summary>Processor times and physical memory. Neither needs any privilege.</summary>
public static class CpuMemoryReader
{
    public static CpuTimes? ReadCpu() =>
        GetSystemTimes(out ulong idle, out ulong kernel, out ulong user) ? new(idle, kernel, user) : null;

    public static MemoryReading? ReadMemory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        return GlobalMemoryStatusEx(ref status) ? new(status.TotalPhysical, status.AvailablePhysical) : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile;
        public ulong TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
