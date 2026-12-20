using System.Runtime.InteropServices;
using Windows.UI.Notifications;

namespace Island.Platform.Windows.Controls;

/// <summary>
/// Whether Do not disturb is on. Windows lets apps read this (from build 23504) and has no supported way to
/// change it. It is not a Focus session, which is a separate thing.
/// </summary>
public sealed class DoNotDisturbReader
{
    private ToastNotificationManagerForUser? _manager;

    /// <summary>Raised on a background thread.</summary>
    public event Action? Changed;

    /// <summary>Null on a Windows that cannot say.</summary>
    public bool? IsOn { get; private set; }

    public void Start()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 23504) || _manager is not null)
            return;
        try
        {
            _manager = ToastNotificationManager.GetDefault();
            _manager.NotificationModeChanged += OnChanged;
            IsOn = _manager.NotificationMode != ToastNotificationMode.Unrestricted;
        }
        catch (Exception e) when (e is COMException or UnauthorizedAccessException or InvalidCastException)
        {
            IsOn = null;
        }
    }

    public void Stop()
    {
        if (_manager is null || !OperatingSystem.IsWindowsVersionAtLeast(10, 0, 23504))
            return;
        _manager.NotificationModeChanged -= OnChanged;
        _manager = null;
    }

    private void OnChanged(ToastNotificationManagerForUser sender, object args)
    {
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 23504))
            IsOn = sender.NotificationMode != ToastNotificationMode.Unrestricted;
        Changed?.Invoke();
    }
}
