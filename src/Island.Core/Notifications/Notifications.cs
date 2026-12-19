using Island.Core.State;

namespace Island.Core.Notifications;

/// <summary>A notification as the island shows it. Held in memory only; never written or logged.</summary>
public sealed record NotificationItem(
    uint Id, string AppName, string Title, string Body, byte[]? Icon = null);

public enum NotificationAccess { Available, Denied, NeedsPackageIdentity, Unsupported }

/// <summary>Where notifications come from. Events arrive on the UI thread.</summary>
public interface INotificationSource : IDisposable
{
    NotificationAccess Access { get; }
    /// <summary>Off means not listening at all.</summary>
    void SetEnabled(bool enabled);
    event Action<NotificationItem>? Arrived;
    event Action<uint>? Removed;
}

/// <summary>For a build that has no supported way to hear about notifications.</summary>
public sealed class UnavailableNotificationSource(NotificationAccess access) : INotificationSource
{
    public NotificationAccess Access => access;
    public void SetEnabled(bool enabled) { }
    public event Action<NotificationItem>? Arrived { add { } remove { } }
    public event Action<uint>? Removed { add { } remove { } }
    public void Dispose() { }
}

/// <summary>Shows one notification at a time, each for the same length of time, in order of arrival.</summary>
public sealed class NotificationQueue(IDelayScheduler scheduler)
{
    /// <summary>A burst keeps only the newest of those still waiting.</summary>
    public const int MaxWaiting = 5;

    private readonly List<NotificationItem> _waiting = [];
    private bool _held;

    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(5);
    public NotificationItem? Current { get; private set; }
    public int Waiting => _waiting.Count;
    public event Action? Changed;

    public void Add(NotificationItem item)
    {
        if (Current?.Id == item.Id)
        {
            Current = item;
        }
        else if (Current is null)
        {
            Show(item);
            return;
        }
        else
        {
            int at = _waiting.FindIndex(w => w.Id == item.Id);
            if (at >= 0)
                _waiting[at] = item;
            else
                _waiting.Add(item);
            if (_waiting.Count > MaxWaiting)
                _waiting.RemoveAt(0);
        }
        Changed?.Invoke();
    }

    /// <summary>Removed by the user here, or elsewhere in Windows.</summary>
    public void Remove(uint id)
    {
        if (Current?.Id == id)
            Dismiss();
        else if (_waiting.RemoveAll(w => w.Id == id) > 0)
            Changed?.Invoke();
    }

    public void Dismiss()
    {
        if (Current is null)
            return;
        NotificationItem? next = _waiting.Count > 0 ? _waiting[0] : null;
        if (next is not null)
            _waiting.RemoveAt(0);
        Show(next);
    }

    public void Clear()
    {
        _waiting.Clear();
        if (Current is not null)
            Show(null);
    }

    /// <summary>Keeps the current card while the user is on it; the full time restarts afterwards.</summary>
    public void Hold(bool held)
    {
        if (held == _held)
            return;
        _held = held;
        if (Current is not null)
            Time();
    }

    private void Show(NotificationItem? item)
    {
        Current = item;
        if (item is null)
            scheduler.Cancel();
        else
            Time();
        Changed?.Invoke();
    }

    private void Time()
    {
        if (_held)
            scheduler.Cancel();
        else
            scheduler.Start(Duration, Dismiss);
    }
}
