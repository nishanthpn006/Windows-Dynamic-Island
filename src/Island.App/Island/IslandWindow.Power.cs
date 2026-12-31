using Island.Core.Display;
using Island.Core.Notifications;
using Island.Core.Widgets;

namespace Island.App.Island;

public sealed partial class IslandWindow
{
    private BatteryReading? _power;

    /// <summary>
    /// The charger and low-battery pop-up. It has a queue of its own, so it never lands in the notification
    /// list, and it shows whether or not notifications are on.
    /// </summary>
    private void WatchPower()
    {
        var queue = new NotificationQueue(new DispatcherDelayScheduler(DispatcherQueue));
        queue.Changed += () =>
        {
            if (_powerPill is null && queue.Current is not null)
            {
                _powerPill = new NotificationWindow(queue, () => DisplayPlacement.Choose(_displays.Displays, _settings), PowerClearance);
                _powerPill.Apply(_settings with { NotificationPreviews = true });
                _powerPill.Suppress(_suppressed);
            }
            _powerPill?.Update();
        };

        void Check()
        {
            var now = _widgets.Battery;
            string? alert = Battery.Alert(_power, now);
            _power = now;
            if (alert is null)
                return;
            queue.Clear(); // only the newest state matters
            queue.Add(new NotificationItem(1, "Power", alert, "",
                Glyph: now!.OnExternalPower ? "\uE83E" : "\uE851"));
        }

        _widgets.Updated += Check;
        DispatcherQueue.TryEnqueue(Check); // after the settings are in place
    }

    private double PowerClearance()
    {
        double top = _callPill is { Showing: true } call ? call.Bottom : IslandClearance();
        return _notifications.Current is null ? top : Math.Max(16, top) + 92;
    }
}
