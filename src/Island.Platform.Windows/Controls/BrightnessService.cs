using System.Runtime.InteropServices;
using Island.Core.Controls;
using Island.Core.Layout;
using Microsoft.Win32.SafeHandles;

namespace Island.Platform.Windows.Controls;

/// <summary>
/// Brightness of one display: DDC/CI for external monitors, the display driver for a laptop panel.
/// Both can be slow, so callers are never blocked. The panel is assumed to be the primary display.
/// </summary>
public sealed class BrightnessService
{
    private const uint QuerySupported = 0x230494, Query = 0x230498, Set = 0x23049C;

    /// <summary>Percent, or null when this display cannot be read.</summary>
    public Task<int?> GetAsync(PixelRect display, bool primary) =>
        Task.Run(() => Monitor(display, null) ?? (primary ? Panel(null) : null));

    public Task<bool> SetAsync(PixelRect display, bool primary, int percent) =>
        Task.Run(() => (Monitor(display, percent) ?? (primary ? Panel(percent) : null)) is not null);

    private static int? Monitor(PixelRect display, int? wanted)
    {
        var centre = new Point { X = display.X + display.Width / 2, Y = display.Y + display.Height / 2 };
        nint monitor = MonitorFromPoint(centre, 2 /* nearest */);
        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out int count) || count < 1)
            return null;
        var physical = new PhysicalMonitor[count];
        if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical))
            return null;
        try
        {
            nint handle = physical[0].Handle;
            if (!GetMonitorBrightness(handle, out int low, out int current, out int high) || high <= low)
                return null;
            if (wanted is not { } percent)
                return Percent.From((current - low) * 100.0 / (high - low));
            return SetMonitorBrightness(handle, low + (int)Math.Round((high - low) * percent / 100.0)) ? percent : null;
        }
        finally
        {
            DestroyPhysicalMonitors(count, physical);
        }
    }

    private static int? Panel(int? wanted)
    {
        using var panel = CreateFile(@"\\.\LCD", 0xC0000000 /* read, write */, 3, 0, 3 /* existing */, 0, 0);
        if (panel.IsInvalid)
            return null;

        var levels = new byte[256];
        if (!DeviceIoControl(panel, QuerySupported, null, 0, levels, levels.Length, out int count, 0) || count == 0)
            return null;

        if (wanted is { } percent)
        {
            byte level = levels.Take(count).MinBy(l => Math.Abs(l - percent));
            // Policy 3: both on mains and on battery.
            return DeviceIoControl(panel, Set, [3, level, level], 3, null, 0, out _, 0) ? level : null;
        }

        var now = new byte[3];
        if (!DeviceIoControl(panel, Query, null, 0, now, now.Length, out _, 0))
            return null;
        return Percent.From(GetSystemPowerStatus(out var power) && power.AcLine == 0 ? now[2] : now[1]);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PhysicalMonitor
    {
        public nint Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLine, Battery, Percent, Saver;
        public int Lifetime, FullLifetime;
    }

    [DllImport("user32.dll")] private static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint monitor, out int count);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(nint monitor, int count, [Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll", CharSet = CharSet.Unicode)]
    private static extern bool DestroyPhysicalMonitors(int count, PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")]
    private static extern bool GetMonitorBrightness(nint monitor, out int minimum, out int current, out int maximum);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(nint monitor, int brightness);
    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle CreateFile(
        string name, uint access, uint share, nint security, uint disposition, uint flags, nint template);
    [DllImport("kernel32.dll")]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[]? input, int inputSize,
        byte[]? output, int outputSize, out int returned, nint overlapped);
    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
}
