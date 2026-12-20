using System.Runtime.InteropServices;
using Windows.System.Power;

namespace Island.Platform.Windows.Controls;

/// <summary>
/// Reports changes to energy saver, the battery and the laptop panel's brightness, wherever they were
/// made. Windows calls back. It has no such call for the chosen power mode, which has to be re-read.
/// </summary>
public sealed class PowerWatch
{
    private const uint Callback = 2; // DEVICE_NOTIFY_CALLBACK
    private static readonly Guid Brightness = new("aded5e82-b909-4619-9949-f5d71dac0bcb");

    private readonly SettingCallback _setting;
    private nint _brightnessHandle;
    private bool _running;

    public PowerWatch()
    {
        _setting = (_, _, _) =>
        {
            BrightnessChanged?.Invoke();
            return 0;
        };
    }

    /// <summary>Both are raised on a background thread.</summary>
    public event Action? PowerChanged, BrightnessChanged;

    public static bool EnergySaverOn => PowerManager.EnergySaverStatus == EnergySaverStatus.On;

    public void Start()
    {
        if (_running)
            return;
        _running = true;
        PowerManager.EnergySaverStatusChanged += OnPower;
        PowerManager.RemainingChargePercentChanged += OnPower;
        PowerManager.PowerSupplyStatusChanged += OnPower;
        var setting = Brightness;
        var parameters = new Subscribe { Callback = Marshal.GetFunctionPointerForDelegate(_setting) };
        if (PowerSettingRegisterNotification(ref setting, Callback, ref parameters, out _brightnessHandle) != 0)
            _brightnessHandle = 0;
    }

    public void Stop()
    {
        if (!_running)
            return;
        _running = false;
        PowerManager.EnergySaverStatusChanged -= OnPower;
        PowerManager.RemainingChargePercentChanged -= OnPower;
        PowerManager.PowerSupplyStatusChanged -= OnPower;
        if (_brightnessHandle != 0)
            _ = PowerSettingUnregisterNotification(_brightnessHandle);
        _brightnessHandle = 0;
    }

    private void OnPower(object? sender, object args) => PowerChanged?.Invoke();

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate uint SettingCallback(nint context, uint type, nint setting);

    [StructLayout(LayoutKind.Sequential)]
    private struct Subscribe
    {
        public nint Callback, Context;
    }

    [DllImport("powrprof.dll")]
    private static extern uint PowerSettingRegisterNotification(
        ref Guid setting, uint flags, ref Subscribe recipient, out nint registration);
    [DllImport("powrprof.dll")] private static extern uint PowerSettingUnregisterNotification(nint registration);
}
