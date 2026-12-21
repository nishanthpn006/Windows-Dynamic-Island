using System.Runtime.InteropServices;
using Island.Core.Widgets;
using Microsoft.Windows.System.Power;

namespace Island.Platform.Windows.Widgets;

/// <summary>Reads the battery and says when Windows reports a change. Nothing is polled.</summary>
public sealed class BatteryReader : IDisposable
{
    private bool _listening;

    /// <summary>Raised on any thread.</summary>
    public event Action? Changed;

    public static BatteryReading? Read()
    {
        if (!GetSystemPowerStatus(out var status))
            return null;
        if (status.BatteryFlag == 0xFF)
            return null;
        bool present = (status.BatteryFlag & 0x80) == 0;
        return new(present,
            present && status.BatteryLifePercent <= 100 ? status.BatteryLifePercent : null,
            present && (status.BatteryFlag & 0x08) != 0,
            status.AcLineStatus == 1,
            status.BatteryLifeTime == uint.MaxValue ? null : status.BatteryLifeTime,
            PowerSourceKnown: status.AcLineStatus is 0 or 1);
    }

    public void Start()
    {
        if (_listening)
            return;
        _listening = true;
        PowerManager.RemainingChargePercentChanged += OnPower;
        PowerManager.RemainingDischargeTimeChanged += OnPower;
        PowerManager.BatteryStatusChanged += OnPower;
        PowerManager.PowerSupplyStatusChanged += OnPower;
    }

    public void Dispose()
    {
        if (!_listening)
            return;
        _listening = false;
        PowerManager.RemainingChargePercentChanged -= OnPower;
        PowerManager.RemainingDischargeTimeChanged -= OnPower;
        PowerManager.BatteryStatusChanged -= OnPower;
        PowerManager.PowerSupplyStatusChanged -= OnPower;
    }

    private void OnPower(object? sender, object e) => Changed?.Invoke();

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")] private static extern bool GetSystemPowerStatus(out PowerStatus status);
}
