using Island.Core.State;

namespace Island.Core.Notifications;

/// <summary>A notification as the island shows it. Held in memory only; never written or logged.</summary>
public sealed record NotificationItem(
    uint Id, string AppName, string Title, string Body, byte[]? Icon = null, string? AppId = null,
    string? Glyph = null); // shown when there is no icon; a bell by default

/// <summary>Which notifications the Communication section lists, told by the sending app's name.</summary>
public static class MessagingApps
{
    public static IReadOnlyList<string> Names { get; } =
        ["whatsapp", "teams", "slack", "discord", "telegram", "signal", "messenger", "skype", "outlook", "mail",
         "phone link", "zoom", "google chat"];

    public static bool Includes(string app) => Names.Any(n => app.Contains(n, StringComparison.OrdinalIgnoreCase));
}

public static class NotificationRules
{
    /// <summary>False for an app the user excluded, or a messaging app while communication is off.</summary>
    public static bool Allows(string app, Settings.IslandSettings settings) =>
        settings.NotificationExcludedApps?.Any(e => e.Trim().Equals(app, StringComparison.OrdinalIgnoreCase)) != true
        && (settings.CommunicationEnabled || !MessagingApps.Includes(app));
}

/// <summary>
/// What a click on a notification does: starts the app that sent it. Windows gives a listener no launch
/// arguments of a toast, only who sent it, so the app is opened and not a place inside it.
/// </summary>
public sealed class NotificationActivation(Func<string, bool> start, TimeProvider? time = null)
{
    /// <summary>A double click, or a second click landing on the next card, opens nothing more.</summary>
    public static readonly TimeSpan RepeatGuard = TimeSpan.FromSeconds(1);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private DateTimeOffset _last = DateTimeOffset.MinValue;

    /// <summary>True when the app was started.</summary>
    public bool Open(NotificationItem item)
    {
        if (!Usable(item.AppId) || _time.GetUtcNow() - _last < RepeatGuard || !start(item.AppId!))
            return false;
        _last = _time.GetUtcNow();
        return true;
    }

    /// <summary>An application id, not a path climbing elsewhere or an address.</summary>
    private static bool Usable(string? id) =>
        !string.IsNullOrWhiteSpace(id) && !id.Contains("..") && !id.Contains("://") && !id.Contains('"')
        && !id.Any(char.IsControl);
}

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

/// <summary>One notification of this session, for the list. Held in memory only; never written or logged.</summary>
public sealed record RecentNotification(NotificationItem Item, DateTimeOffset At);

/// <summary>Shows one notification at a time, each for the same length of time, in order of arrival.</summary>
public sealed class NotificationQueue(IDelayScheduler scheduler, TimeProvider? time = null)
{
    /// <summary>A burst keeps only the newest of those still waiting.</summary>
    public const int MaxWaiting = 5;

    private readonly List<NotificationItem> _waiting = [];
    private bool _held;
    private readonly List<RecentNotification> _recent = [];
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    public const int MaxRecent = 20;

    /// <summary>Newest first. Kept after the card goes, until cleared here or removed in Windows.</summary>
    public IReadOnlyList<RecentNotification> Recent => _recent;

    public TimeSpan Duration { get; set; } = TimeSpan.FromSeconds(5);
    public NotificationItem? Current { get; private set; }
    public int Waiting => _waiting.Count;
    public event Action? Changed;

    public void Add(NotificationItem item)
    {
        Keep(item);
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
        bool listed = _recent.RemoveAll(r => r.Item.Id == id) > 0;
        if (Current?.Id == id)
            Dismiss();
        else if (_waiting.RemoveAll(w => w.Id == id) > 0 || listed)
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
        bool listed = _recent.Count > 0;
        _waiting.Clear();
        _recent.Clear();
        if (Current is not null)
            Show(null);
        else if (listed)
            Changed?.Invoke();
    }

    /// <summary>An update takes the place of what it updates, keeping its time.</summary>
    private void Keep(NotificationItem item)
    {
        int at = _recent.FindIndex(r => r.Item.Id == item.Id);
        if (at >= 0)
        {
            _recent[at] = _recent[at] with { Item = item };
            return;
        }
        _recent.Insert(0, new(item, _time.GetUtcNow()));
        if (_recent.Count > MaxRecent)
            _recent.RemoveAt(MaxRecent);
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
