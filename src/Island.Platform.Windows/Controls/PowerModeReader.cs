using System.Runtime.InteropServices;
using Island.Core.Controls;

namespace Island.Platform.Windows.Controls;

/// <summary>
/// The power mode chosen in Windows Settings, for the power source in use. Read only: choosing it is
/// left to Settings. Null on a Windows that cannot say.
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

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);

    [DllImport("powrprof.dll")] private static extern uint PowerGetUserConfiguredACPowerMode(out Guid mode);

    [DllImport("powrprof.dll")] private static extern uint PowerGetUserConfiguredDCPowerMode(out Guid mode);
}
