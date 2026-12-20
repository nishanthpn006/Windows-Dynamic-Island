using System.Runtime.InteropServices;
using Island.Core.Controls;

namespace Island.Platform.Windows.Controls;

/// <summary>
/// The Windows power mode for the power source in use, read and set through the documented power API
/// (Windows 11). Windows treats it as a preference and may override it, as energy saver does.
/// </summary>
public static class PowerModeReader
{
    public static PowerMode? Read()
    {
        try
        {
            if (!GetSystemPowerStatus(out var status))
                return null;
            uint failed = status.AcLineStatus == 0
                ? PowerGetUserConfiguredDCPowerMode(out var mode)
                : PowerGetUserConfiguredACPowerMode(out mode);
            return failed != 0 ? null : PowerModes.From(mode, saverOn: status.SystemStatusFlag == 1);
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

    /// <returns>False if Windows refused.</returns>
    public static bool Set(PowerMode mode)
    {
        try
        {
            if (!GetSystemPowerStatus(out var status))
                return false;
            var id = PowerModes.IdOf(mode);
            return (status.AcLineStatus == 0 ? PowerSetUserConfiguredDCPowerMode(in id)
                : PowerSetUserConfiguredACPowerMode(in id)) == 0;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);

    [DllImport("powrprof.dll")] private static extern uint PowerSetUserConfiguredACPowerMode(in Guid mode);

    [DllImport("powrprof.dll")] private static extern uint PowerSetUserConfiguredDCPowerMode(in Guid mode);

    [DllImport("powrprof.dll")] private static extern uint PowerGetUserConfiguredACPowerMode(out Guid mode);

    [DllImport("powrprof.dll")] private static extern uint PowerGetUserConfiguredDCPowerMode(out Guid mode);
}
