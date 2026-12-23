using Island.Core.Notifications;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Windows.ApplicationModel;
using Windows.Foundation;
using Windows.Storage.Streams;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

namespace Island.Platform.Windows.Notifications;

/// <summary>
/// Announces toasts that arrive while the island runs. Needs package identity and the user's consent.
/// Text is handed on and forgotten; only ids are kept, and nothing about content is logged.
/// </summary>
public sealed class WindowsNotificationSource(DispatcherQueue queue, ILogger logger) : INotificationSource
{
    private const uint MaxIconBytes = 1024 * 1024;

    private readonly HashSet<uint> _known = [];
    private UserNotificationListener? _listener;
    private bool _enabled, _reading, _again, _disposed;

    /// <summary>Whether Windows knows this process as a package.</summary>
    public static bool HasIdentity
    {
        get
        {
            try
            {
                return Package.Current.Id is not null;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    public NotificationAccess Access { get; private set; } = NotificationAccess.Available;
    public event Action<NotificationItem>? Arrived;
    public event Action<uint>? Removed;

    /// <summary>Call on the UI thread: Windows may show its consent prompt.</summary>
    public async void SetEnabled(bool enabled)
    {
        if (_disposed || enabled == _enabled)
            return;
        _enabled = enabled;
        if (!enabled)
        {
            Detach();
            return;
        }

        try
        {
            var listener = UserNotificationListener.Current;
            var status = listener.GetAccessStatus();
            if (status == UserNotificationListenerAccessStatus.Unspecified)
                status = await listener.RequestAccessAsync();
            if (!_enabled || _disposed || _listener is not null)
                return;
            if (status != UserNotificationListenerAccessStatus.Allowed)
            {
                Access = NotificationAccess.Denied;
                logger.LogInformation("notification access={Access}", Access);
                return;
            }

            // What is already in the notification centre is old news.
            foreach (var old in await listener.GetNotificationsAsync(NotificationKinds.Toast))
                _known.Add(old.Id);
            if (!_enabled || _disposed || _listener is not null)
                return;
            listener.NotificationChanged += OnChanged;
            _listener = listener;
            Access = NotificationAccess.Available;
            logger.LogInformation("notification access={Access}", Access);
        }
        catch (Exception e)
        {
            Access = NotificationAccess.Unsupported;
            logger.LogWarning(e, "Windows notifications are not available");
        }
    }

    private void OnChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args) =>
        queue.TryEnqueue(Read);

    /// <summary>Compares the whole list with what was seen, one read at a time.</summary>
    private async void Read()
    {
        _again = true;
        if (_reading)
            return;
        _reading = true;
        try
        {
            while (_again && _listener is { } listener)
            {
                _again = false;
                var current = await listener.GetNotificationsAsync(NotificationKinds.Toast);
                if (_listener is null)
                    break;

                var ids = current.Select(n => n.Id).ToHashSet();
                foreach (uint gone in _known.Where(id => !ids.Contains(id)).ToList())
                {
                    _known.Remove(gone);
                    Removed?.Invoke(gone);
                }
                foreach (var notification in current)
                {
                    if (_known.Add(notification.Id))
                        Arrived?.Invoke(await ItemAsync(notification));
                }
            }
        }
        catch (Exception e)
        {
            logger.LogWarning(e, "Notifications could not be read");
        }
        finally
        {
            _reading = false;
        }
    }

    private async Task<NotificationItem> ItemAsync(UserNotification notification)
    {
        string app = "", title = "", body = "";
        byte[]? icon = null;
        string? appId = null;
        try
        {
            appId = notification.AppInfo.AppUserModelId;
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "A notification has no application id");
        }
        try
        {
            var info = notification.AppInfo.DisplayInfo;
            app = info.DisplayName;
            icon = await IconAsync(info.GetLogo(new Size(40, 40)));
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "A notification has no application details");
        }
        try
        {
            var text = notification.Notification.Visual
                .GetBinding(KnownNotificationBindings.ToastGeneric)?.GetTextElements();
            if (text is { Count: > 0 })
            {
                title = text[0].Text;
                body = string.Join(Environment.NewLine, text.Skip(1).Select(t => t.Text));
            }
        }
        catch (Exception e)
        {
            logger.LogDebug(e, "A notification has no readable text");
        }
        return new NotificationItem(notification.Id, app, title, body, icon, appId);
    }

    private static async Task<byte[]?> IconAsync(RandomAccessStreamReference? reference)
    {
        if (reference is null)
            return null;
        using var stream = await reference.OpenReadAsync();
        if (stream.Size == 0 || stream.Size > MaxIconBytes)
            return null;
        using var reader = new DataReader(stream);
        await reader.LoadAsync((uint)stream.Size);
        var bytes = new byte[stream.Size];
        reader.ReadBytes(bytes);
        return bytes;
    }

    private void Detach()
    {
        if (_listener is not null)
            _listener.NotificationChanged -= OnChanged;
        _listener = null;
        _known.Clear();
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _enabled = false;
        Detach();
    }
}
